using System;
using UnityEngine;

// 훈련장 더미. 잡몹의 모습과 공격 동작(NormalMonsterAnimation)만 빌려 쓰고, 움직이지 않으며 죽지 않는다.
// 튜토리얼(TrainingTutorial)이 단계마다 행동을 바꾼다.
// - Passive : 맞기만 한다 (이동 ~ 스킬 단계)
// - NormalAttack : 플레이어가 가까이 있으면 일정 간격으로 일반 공격(흰 예고)을 한다 (가드 · 패링 단계)
// - RedAttack : 빨간 공격(붉은 예고, DamageInfo.IsParryable)을 한다 (빨간 공격 단계)
// 공격 판정은 잡몹과 같다: Punch2 애니메이션 이벤트가 판정 구간을 열고(패링 가능), 구간이 끝날 때까지 패링되지 않으면 피해를 준다.
// 피해는 약하게 주고, 플레이어 체력이 낮으면 피해를 0으로 해 죽지 않게 한다.
// 잡몹과 같은 연출: 맞으면 피격음 · 피(NormalMonsterBloodEffect) · 몸 섬광(NormalMonsterBodyFlash),
// 공격하면 예고음 · 휘두르는 소리 · 할퀴기 궤적(NormalMonsterClawTrail). 값과 컴포넌트는 "훈련장 더미 최신화" 메뉴가 잡몹 프리팹에서 가져온다.
// TODO: 빨간 공격 연출은 지금 일반 예고 이펙트를 붉게 물들여 쓴다. 잡몹 쪽 빨간 공격이 정해지면 그에 맞춰 수정한다 (추후 수정 예정).
[RequireComponent(typeof(NormalMonsterAnimation))]
public class TrainingDummy : MonoBehaviour, IDamageable, IParryable
{
    public enum DummyBehaviour
    {
        [InspectorName("맞기만 함")]
        Passive,

        [InspectorName("일반 공격")]
        NormalAttack,

        [InspectorName("빨간 공격")]
        RedAttack
    }

    // 피격 모션을 이만큼 보여 준 뒤 대기 자세로 돌린다 (초). 잡몹 경직 시간과 비슷하게
    private const float HitRecoveryTime = 0.35f;

    // 애니메이션 이벤트가 오지 않아(피격으로 끊김 등) 공격이 끝나지 않을 때 강제로 끝내는 시간 (초)
    private const float AttackTimeout = 3f;

    [Tooltip("비워 두면 Player 태그로 찾는다")]
    [SerializeField] private Transform _player;

    [SerializeField] private DummyBehaviour _behaviour = DummyBehaviour.Passive;

    [Header("공격")]
    [Tooltip("플레이어가 이 거리 안에 있으면 공격을 시작한다 (m)")]
    [SerializeField, Min(0f)] private float _attackStartRange = 2.6f;

    [Tooltip("판정 구간이 끝날 때 플레이어가 이 거리 · 각도 안에 있으면 맞는다")]
    [SerializeField, Min(0f)] private float _hitRange = 3f;

    [SerializeField, Range(0f, 180f)] private float _hitAngle = 70f;

    [Tooltip("공격이 끝나고 다음 공격까지 기다리는 시간 (초)")]
    [SerializeField, Min(0f)] private float _attackInterval = 2.5f;

    [SerializeField, Min(0f)] private float _normalDamage = 8f;

    [SerializeField, Min(0f)] private float _redDamage = 12f;

    [Tooltip("플레이어 체력이 최대 체력의 이 비율 아래면 피해를 0으로 한다 (죽지 않게)")]
    [SerializeField, Range(0f, 1f)] private float _minPlayerHealthRatio = 0.3f;

    [Tooltip("플레이어 쪽으로 몸을 돌리는 속도 (도/초)")]
    [SerializeField, Min(0f)] private float _turnSpeed = 240f;

    [Header("예고")]
    [Tooltip("공격 예고 이펙트 (잡몹과 같은 것). 빨간 공격은 같은 이펙트를 붉게 물들여 쓴다")]
    [SerializeField] private GameObject _telegraphEffectPrefab;

    [Tooltip("예고 이펙트를 붙일 위치 (손 등)")]
    [SerializeField] private Transform _telegraphAnchor;

    [SerializeField] private Color _redTelegraphColor = new Color(0.9f, 0.08f, 0.05f, 1f);

    [Tooltip("예고 이펙트를 보여 주는 시간 (초). 잡몹 설정(NormalMonsterStat)과 같게 맞춘다")]
    [SerializeField, Min(0f)] private float _telegraphDuration = 0.4f;

    [Header("소리 · 피격 (잡몹과 같은 값)")]
    [SerializeField] private SoundCue _hitSoundCue;

    [SerializeField] private SoundCue _telegraphSoundCue;

    [SerializeField] private SoundCue _swingSoundCue;

    [Tooltip("맞았을 때 몸이 빛나는 색(HDR)")]
    [SerializeField, ColorUsage(false, true)] private Color _hitFlashColor = new Color(1.1f, 1f, 0.9f);

    [SerializeField, Range(0f, 1f)] private float _hitFlashFill = 0.1f;

    [SerializeField, Min(0.01f)] private float _hitFlashDuration = 0.18f;

    private NormalMonsterAnimation _animation;
    private PlayerHealth _playerHealth;

    // 잡몹과 같은 연출 컴포넌트. 없으면 그 연출 없이 동작한다
    private NormalMonsterBloodEffect _bloodEffect;
    private NormalMonsterBodyFlash _bodyFlash;
    private NormalMonsterClawTrail _clawTrail;
    private SoundHandle _telegraphSoundHandle;
    private SoundHandle _swingSoundHandle;

    private GameObject _normalTelegraph;
    private GameObject _redTelegraph;
    private GameObject _shownTelegraph;
    private float _telegraphEndTime;

    private bool _isAttacking;
    private bool _isRedAttack;
    private bool _isParryWindowOpen;
    private float _attackStartTime;
    private float _nextAttackTime;
    private float _stopHitTime = -1f;

    public DummyBehaviour Behaviour => _behaviour;

    public bool IsParryableAttackActive => _isParryWindowOpen;

    // 플레이어에게 맞았을 때
    public event Action<DamageInfo> Damaged;

    // 공격이 패링당했을 때 (true = 빨간 공격)
    public event Action<bool> AttackParried;

    private void Awake()
    {
        _animation = GetComponent<NormalMonsterAnimation>();
        _bloodEffect = GetComponent<NormalMonsterBloodEffect>();
        _bodyFlash = GetComponent<NormalMonsterBodyFlash>();
        _clawTrail = GetComponent<NormalMonsterClawTrail>();

        if (_player == null)
        {
            var player = GameObject.FindWithTag("Player");
            if (player != null)
                _player = player.transform;
        }

        if (_player != null)
            _playerHealth = _player.GetComponentInParent<PlayerHealth>();

        _normalTelegraph = CreateTelegraph(false);
        _redTelegraph = CreateTelegraph(true);
    }

    private void OnDisable()
    {
        StopAttackSounds();
        EndAttack();
    }

    public void SetBehaviour(DummyBehaviour behaviour)
    {
        if (_behaviour == behaviour)
            return;

        _behaviour = behaviour;
        _nextAttackTime = Time.time + _attackInterval * 0.5f;

        if (behaviour == DummyBehaviour.Passive)
        {
            _animation.CancelAttack();
            StopAttackSounds();
            EndClawTrail();
            EndAttack();
        }
    }

    private void Update()
    {
        UpdateTelegraph();
        UpdateHitRecovery();

        if (_player == null)
            return;

        FacePlayer();

        if (_isAttacking)
        {
            if (Time.time - _attackStartTime > AttackTimeout)
                EndAttack();

            return;
        }

        if (_behaviour != DummyBehaviour.Passive && Time.time >= _nextAttackTime && IsPlayerInRange(_attackStartRange))
            StartAttack();
    }

    // ---------------- 공격 ----------------

    private void StartAttack()
    {
        if (_playerHealth != null && _playerHealth.IsDead)
            return;

        if (!_animation.PlayAttack())
            return;

        _isAttacking = true;
        _isRedAttack = _behaviour == DummyBehaviour.RedAttack;
        _attackStartTime = Time.time;
        ShowTelegraph(_isRedAttack ? _redTelegraph : _normalTelegraph);
        _telegraphSoundHandle = PlaySound(_telegraphSoundCue, transform.position);
    }

    // Punch2 이벤트: 휘두르는 소리 (TrainingDummyAnimationRelay)
    public void PlaySwingSound()
    {
        if (!_isAttacking)
            return;

        _swingSoundHandle = PlaySound(_swingSoundCue, transform.position);
    }

    // Punch2 이벤트: 할퀴기 궤적 켜기 · 끄기 (TrainingDummyAnimationRelay)
    public void BeginClawTrail()
    {
        if (_isAttacking && _clawTrail != null)
            _clawTrail.Begin();
    }

    public void EndClawTrail()
    {
        if (_clawTrail != null)
            _clawTrail.End();
    }

    // Punch2 이벤트: 판정 구간 시작. 이때부터 패링할 수 있다 (TrainingDummyAnimationRelay)
    public void BeginHitWindow()
    {
        if (!_isAttacking)
            return;

        _isParryWindowOpen = true;
    }

    // Punch2 이벤트: 판정 구간 끝. 여기까지 패링되지 않았으면 피해를 준다
    public void EndHitWindow()
    {
        if (!_isParryWindowOpen)
            return;

        _isParryWindowOpen = false;
        DealDamage();
        EndAttack();
    }

    public ParryResult OnParried(in ParryContext context)
    {
        if (!_isParryWindowOpen)
            return ParryResult.Blocked;

        bool wasRed = _isRedAttack;
        _isParryWindowOpen = false;
        _animation.PlayParried();

        // 잡몹처럼 패링당하면 휘두르는 소리와 궤적을 끊는다 (예고음은 이미 끝나 있다)
        StopSound(ref _swingSoundHandle);
        EndClawTrail();
        EndAttack();
        AttackParried?.Invoke(wasRed);
        return ParryResult.Staggered;
    }

    private void DealDamage()
    {
        if (!IsPlayerInRange(_hitRange) || !IsPlayerInFront())
            return;

        IDamageable target = _player.GetComponentInParent<IDamageable>();
        if (target == null)
            return;

        Vector3 direction = _player.position - transform.position;
        direction.y = 0f;
        direction = direction.sqrMagnitude > Mathf.Epsilon ? direction.normalized : transform.forward;

        float damage = _isRedAttack ? _redDamage : _normalDamage;
        if (_playerHealth != null && _playerHealth.CurrentHealth - damage < _playerHealth.MaxHealth * _minPlayerHealthRatio)
            damage = 0f;

        Vector3 hitPoint = _player.position + Vector3.up;
        target.TakeDamage(new DamageInfo(damage, hitPoint, direction, false, isParryable: _isRedAttack));
    }

    private void EndAttack()
    {
        _isAttacking = false;
        _isParryWindowOpen = false;
        _nextAttackTime = Time.time + _attackInterval;
    }

    // ---------------- 피격 ----------------

    // 죽지 않는다. 피격 모션만 보여 주고 알린다
    public void TakeDamage(DamageInfo damageInfo)
    {
        // 예고 중에 맞으면 공격을 거둔다 (판정 구간이 열린 뒤에는 그대로 둬 패링 연습이 끊기지 않게 한다)
        if (_isAttacking && !_isParryWindowOpen)
        {
            HideTelegraph();
            StopAttackSounds();
            EndClawTrail();
            EndAttack();
        }

        if (!_isAttacking)
        {
            _animation.PlayHit();
            _stopHitTime = Time.time + HitRecoveryTime;
        }

        PlaySound(_hitSoundCue, damageInfo.HitPoint);
        if (_bloodEffect != null)
            _bloodEffect.Spray(damageInfo, false);

        if (_bodyFlash != null)
            _bodyFlash.Play(_hitFlashColor, _hitFlashFill, _hitFlashDuration);

        Damaged?.Invoke(damageInfo);
    }

    private void UpdateHitRecovery()
    {
        if (_stopHitTime < 0f || Time.time < _stopHitTime)
            return;

        _stopHitTime = -1f;
        _animation.StopHit();
    }

    // ---------------- 소리 ----------------

    private static SoundHandle PlaySound(SoundCue cue, Vector3 position)
    {
        if (cue == null || SoundManager.Instance == null)
            return SoundHandle.None;

        return SoundManager.Instance.Play(cue, position);
    }

    private static void StopSound(ref SoundHandle handle)
    {
        handle.Stop();
        handle = SoundHandle.None;
    }

    private void StopAttackSounds()
    {
        StopSound(ref _telegraphSoundHandle);
        StopSound(ref _swingSoundHandle);
    }

    // ---------------- 예고 ----------------

    private GameObject CreateTelegraph(bool isRed)
    {
        if (_telegraphEffectPrefab == null || _telegraphAnchor == null)
            return null;

        GameObject effect = Instantiate(_telegraphEffectPrefab, _telegraphAnchor.position, transform.rotation, transform);
        effect.SetActive(false);

        if (isRed)
            TintParticles(effect, _redTelegraphColor);

        return effect;
    }

    private static void TintParticles(GameObject effect, Color color)
    {
        foreach (ParticleSystem particle in effect.GetComponentsInChildren<ParticleSystem>(true))
        {
            ParticleSystem.MainModule main = particle.main;
            main.startColor = color;
        }
    }

    private void ShowTelegraph(GameObject telegraph)
    {
        HideTelegraph();
        if (telegraph == null)
            return;

        telegraph.transform.position = _telegraphAnchor.position;
        telegraph.SetActive(true);
        _shownTelegraph = telegraph;
        _telegraphEndTime = Time.time + _telegraphDuration;
    }

    private void HideTelegraph()
    {
        if (_shownTelegraph == null)
            return;

        _shownTelegraph.SetActive(false);
        _shownTelegraph = null;
    }

    private void UpdateTelegraph()
    {
        if (_shownTelegraph == null)
            return;

        if (Time.time >= _telegraphEndTime)
        {
            HideTelegraph();
            return;
        }

        _shownTelegraph.transform.position = _telegraphAnchor.position;
    }

    // ---------------- 위치 ----------------

    private void FacePlayer()
    {
        Vector3 direction = _player.position - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude <= Mathf.Epsilon)
            return;

        var target = Quaternion.LookRotation(direction);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, target, _turnSpeed * Time.deltaTime);
    }

    private bool IsPlayerInRange(float range)
    {
        Vector3 offset = _player.position - transform.position;
        offset.y = 0f;
        return offset.sqrMagnitude <= range * range;
    }

    private bool IsPlayerInFront()
    {
        Vector3 offset = _player.position - transform.position;
        offset.y = 0f;
        return offset.sqrMagnitude <= Mathf.Epsilon || Vector3.Angle(transform.forward, offset) <= _hitAngle;
    }
}
