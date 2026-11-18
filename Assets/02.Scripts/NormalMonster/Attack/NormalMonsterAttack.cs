using System.Collections.Generic;
using UnityEngine;

// 일반 몬스터의 공격(휘두르기 1종)을 담당한다. 예고 → 판정 → 후딜레이 순서로 진행한다.
// - 예고: 공격을 시작하는 순간 무기 끝에 예고 이펙트를 켠다. NormalMonsterStat.AttackTelegraphDuration 동안 보여 준다.
// - 판정: 공격 애니메이션(Punch2) 이벤트가 판정 구간을 열고 닫는다. 판정 시점을 타이머로 정하지 않는다.
//         구간이 열려 있는 동안 패링할 수 있고, 패링되지 않은 채 구간이 닫히면 그때 전방 부채꼴 안의 대상에게 피해를 준다.
// - 후딜레이: 판정이 끝난 뒤 AttackRecoveryDuration 동안은 계속 공격 중으로 본다. 그동안 AI는 다음 행동을 하지 않는다.
// 언제 공격할지는 AI 상태가 정한다. 이 클래스는 AI 상태를 모른다.
// 각도·예고·후딜레이·패링 가능 여부는 NormalMonsterStat에서 읽고,
// 크기에 따라 달라지는 피해·판정 거리·판정 높이는 NormalMonster에서 읽는다.
[RequireComponent(typeof(NormalMonster))]
[RequireComponent(typeof(NormalMonsterAnimation))]
[RequireComponent(typeof(NormalMonsterParry))]
public class NormalMonsterAttack : MonoBehaviour
{
    // 공격 진행 단계.
    private enum Phase
    {
        // 공격 중이 아니다.
        None,

        // 공격을 시작했고 아직 판정 구간이 열리지 않았다.
        Telegraph,

        // 판정 구간이 열려 있다. 패링할 수 있다.
        HitWindow,

        // 판정이 끝났고 후딜레이 중이다.
        Recovery,
    }

    // 피해를 줄 레이어. 플레이어만 맞는다.
    private const int TargetLayerMask = 1 << Layers.Player;

    // 한 번의 판정에서 받는 콜라이더 수. 플레이어는 한 명이지만 콜라이더가 여러 개일 수 있어 여유를 둔다.
    private const int HitBufferSize = 4;

    // 방향 벡터가 이보다 짧으면(대상이 거의 같은 위치) 각도를 잴 수 없으므로 정면에 있는 것으로 본다.
    private const float MinDirectionSqrMagnitude = 0.0001f;

    // 부채꼴 각도는 좌우를 합친 값이라, 정면에서 한쪽으로는 절반까지만 허용한다.
    private const float HalfAngleRatio = 0.5f;

    [Header("예고 이펙트")]

    [Tooltip("예고 때 무기 끝에 켜는 이펙트 프리팹(흰 번뜩임). 다른 프리팹을 넣으면 이펙트가 바뀐다. 비워 두면 이펙트 없이 공격한다")]
    [SerializeField]
    private GameObject _telegraphEffectPrefab;

    [Tooltip("예고 이펙트가 따라다닐 위치(무기 끝). 주먹 공격이므로 오른손 본을 넣는다. 비워 두면 이펙트를 만들지 않는다")]
    [SerializeField]
    private Transform _telegraphAnchor;

    [Header("예고 사운드")]

    [Tooltip("공격을 시작할 때 재생하는 예고음. 클립은 소리가 가장 커지는 구간이 Punch2 판정 구간(0.32~0.48초)에 오도록 잘라 둔다. 비워 두면 소리 없이 공격한다")]
    [SerializeField]
    private SoundCue _telegraphSoundCue;

    [Header("휘두르기 사운드")]

    [Tooltip("손톱으로 할퀼 때 재생하는 휘두르는 소리. Punch2의 OnAttackSwing 이벤트 시점에 재생한다. 비워 두면 소리 없이 휘두른다")]
    [SerializeField]
    private SoundCue _swingSoundCue;

    [Header("판정")]

    [Tooltip("판정 중심의 높이(m). 발밑이 아니라 몸통 높이에서 판정 거리를 잰다. 기준 크기(프리팹 스케일) 값이고 몸 크기에 비례해 바뀐다")]
    [SerializeField, Min(0f)]
    private float _hitCenterHeight = 1f;

    [Tooltip("공격을 시작할 수 있는 정면 오차(도). 타깃이 정면에서 좌우로 이 각도 안에 있어야 공격을 시작한다. 판정 부채꼴보다 좁게 잡아, 몸을 타깃 쪽으로 돌린 뒤에 공격하게 한다")]
    [SerializeField, Range(0f, 180f)]
    private float _aimTolerance = 10f;

    // 판정할 때마다 배열·리스트를 새로 만들지 않도록 재사용한다.
    private readonly Collider[] _hitBuffer = new Collider[HitBufferSize];
    private readonly List<IDamageable> _damagedTargets = new List<IDamageable>(HitBufferSize);

    private NormalMonster _monster;
    private NormalMonsterAnimation _animation;
    private NormalMonsterParry _parry;

    // 예고 이펙트 인스턴스. 처음 한 번만 만들고 켰다 껐다 하며 재사용한다. 프리팹이나 위치가 비어 있으면 null이다.
    private GameObject _telegraphEffect;

    private Phase _phase;

    // 예고 이펙트를 끄는 시각. 예고 이펙트가 켜져 있을 때만 의미가 있다.
    private float _telegraphEndTime;
    private bool _isTelegraphShown;

    // 피격·그로기·사망으로 공격이 끊기면 예고음을 바로 멈추기 위한 핸들.
    private SoundHandle _telegraphSoundHandle;

    // 판정 구간이 열리기 전에 공격이 끊기면 휘두르는 소리를 바로 멈추기 위한 핸들.
    private SoundHandle _swingSoundHandle;

    // 후딜레이가 끝나는 시각. Recovery 단계에서만 의미가 있다.
    private float _recoveryEndTime;

    // 공격 중이면 true. 예고부터 후딜레이가 끝날 때까지다.
    public bool IsAttacking => _phase != Phase.None;

    // 지금 공격을 시작할 수 있으면 true. 공격 중이 아니고, 살아 있고, 공격 모션을 재생할 수 있을 때(Locomotion)다.
    // AI 상태가 Attack 상태로 넘어가기 전에 확인한다.
    public bool CanBegin => !IsAttacking && !_monster.IsDead && _animation.CanPlayAttack;

    // 공격을 내지르는 중이면 true. 예고부터 판정 구간이 닫힐 때까지다. 후딜레이는 포함하지 않는다.
    // 이때 맞으면 공격을 취소할지 이어 갈지 AI가 정한다. 후딜레이 중에는 취소할 공격이 없다.
    public bool IsStriking => _phase == Phase.Telegraph || _phase == Phase.HitWindow;

    private void Awake()
    {
        _monster = GetComponent<NormalMonster>();
        _animation = GetComponent<NormalMonsterAnimation>();
        _parry = GetComponent<NormalMonsterParry>();

        CreateTelegraphEffect();
    }

    // 풀에서 다시 꺼낼 때도 공격 중이 아닌 상태로 시작한다.
    private void OnEnable()
    {
        _phase = Phase.None;
        _parry.Parried += OnParried;
    }

    // 공격 도중 풀로 돌아가도 다음에 꺼냈을 때 이전 공격이 남지 않게 한다.
    private void OnDisable()
    {
        _parry.Parried -= OnParried;
        _phase = Phase.None;
        HideTelegraph();
        StopTelegraphSound();
        StopSwingSound();
    }

    private void Update()
    {
        if (_phase == Phase.None)
            return;

        // 1. 예고 시간이 지나면 예고 이펙트를 끈다.
        if (_isTelegraphShown && Time.time >= _telegraphEndTime)
        {
            HideTelegraph();
        }

        // 2. 후딜레이가 끝나면 공격을 마친다.
        if (_phase == Phase.Recovery)
        {
            if (Time.time >= _recoveryEndTime)
            {
                _phase = Phase.None;
            }

            return;
        }

        // 3. 판정 이벤트를 받기 전에 공격 모션이 끝났으면(다른 모션에 끊김) 공격을 정리한다.
        //    정리하지 않으면 오지 않을 이벤트를 계속 기다리게 된다.
        if (!_animation.IsAttackPlaying)
        {
            Cancel();
        }
    }

    // 예고 이펙트는 스케일이 큰 손 본의 자식으로 두지 않고, 위치만 따라가게 한다.
    // 애니메이션이 본을 옮긴 뒤에 맞춰야 하므로 LateUpdate에서 한다.
    private void LateUpdate()
    {
        if (_isTelegraphShown)
        {
            _telegraphEffect.transform.position = _telegraphAnchor.position;
        }
    }

    // 공격을 시작한다. 시작하면 true를 돌려준다.
    // 이미 공격 중이거나, 죽었거나, 공격 모션을 시작할 수 없으면(Locomotion이 아님) 시작하지 않는다.
    public bool TryBegin()
    {
        if (!CanBegin || !_animation.PlayAttack())
            return false;

        _phase = Phase.Telegraph;
        ShowTelegraph();
        PlayTelegraphSound();
        return true;
    }

    // 진행 중인 공격을 그만둔다. 피격·그로기·사망으로 공격이 끊길 때 AI 상태가 호출한다.
    // 이후에 도착하는 판정 이벤트는 무시되므로 피해가 들어가지 않는다. 공격 중이 아니어도 호출할 수 있다.
    public void Cancel()
    {
        if (_phase == Phase.None)
            return;

        // 공격을 내지르던 중에 끊겼을 때만 예고음을 멈춘다.
        // 패링당하거나 판정이 끝난 뒤(후딜레이)에는 이미 소리의 절정이 지났으므로 남은 꼬리를 끝까지 들려준다.
        bool wasStriking = IsStriking;

        // 휘두르는 소리는 손이 아직 지나가기 전(판정 구간 전)에 끊겼을 때만 멈춘다.
        bool wasBeforeHitWindow = _phase == Phase.Telegraph;

        _phase = Phase.None;
        _parry.CloseParryWindow();
        _animation.CancelAttack();
        HideTelegraph();

        if (wasStriking)
        {
            StopTelegraphSound();
        }

        if (wasBeforeHitWindow)
        {
            StopSwingSound();
        }
    }

    // 공격 애니메이션 이벤트: 손을 휘두르기 시작할 때. NormalMonsterAnimationEventRelay가 호출한다.
    // 소리의 절정이 손이 가장 빠르게 지나가는 순간에 오도록 이벤트를 판정 구간보다 앞에 둔다.
    // 이미 끊긴 공격이면 재생하지 않는다.
    public void PlaySwingSound()
    {
        if (_phase != Phase.Telegraph || _swingSoundCue == null || SoundManager.Instance == null)
            return;

        _swingSoundHandle = SoundManager.Instance.Play(_swingSoundCue, transform.position);
    }

    // 공격 애니메이션 이벤트: 판정 구간 시작. NormalMonsterAnimationEventRelay가 호출한다.
    // 패링할 수 있는 몬스터면 이때부터 패링을 받는다.
    public void BeginHitWindow()
    {
        if (_phase != Phase.Telegraph)
            return;

        _phase = Phase.HitWindow;
        if (_monster.Stat.Parryable)
        {
            _parry.OpenParryWindow();
        }
    }

    // 공격 애니메이션 이벤트: 판정 구간 끝. NormalMonsterAnimationEventRelay가 호출한다.
    // 여기까지 패링되지 않았으면 피해를 주고 후딜레이로 넘어간다.
    public void EndHitWindow()
    {
        if (_phase != Phase.HitWindow)
            return;

        _parry.CloseParryWindow();
        DealDamage();
        BeginRecovery();
    }

    // 타깃을 충분히 정면으로 보고 있으면 true. AI 상태가 공격을 시작해도 되는지 판단하는 데 쓴다. 거리는 보지 않는다.
    // 판정 부채꼴보다 좁은 _aimTolerance로 본다. 부채꼴 끝에 걸린 채 시작하면 비스듬히 선 채로 공격하게 된다.
    public bool IsAimedAt(Vector3 targetPosition)
    {
        return GetHorizontalAngleTo(targetPosition) <= _aimTolerance;
    }

    // 판정 부채꼴(NormalMonsterStat.AttackArcAngle) 안에 있으면 true. 판정에서 대상을 거르는 데 쓴다.
    private bool IsInAttackArc(Vector3 targetPosition)
    {
        return GetHorizontalAngleTo(targetPosition) <= _monster.Stat.AttackArcAngle * HalfAngleRatio;
    }

    // 정면과 대상 방향 사이의 수평 각도(도). 대상이 거의 같은 위치면 정면에 있는 것으로 보고 0을 돌려준다.
    private float GetHorizontalAngleTo(Vector3 targetPosition)
    {
        Vector3 toTarget = targetPosition - transform.position;
        toTarget.y = 0f;
        if (toTarget.sqrMagnitude < MinDirectionSqrMagnitude)
            return 0f;

        Vector3 forward = transform.forward;
        forward.y = 0f;

        return Vector3.Angle(forward, toTarget);
    }

    // 패링당하면 피해 없이 바로 후딜레이로 넘어간다. 판정 구간은 NormalMonsterParry가 이미 닫았다.
    private void OnParried()
    {
        if (_phase != Phase.HitWindow)
            return;

        BeginRecovery();
    }

    private void BeginRecovery()
    {
        _phase = Phase.Recovery;
        _recoveryEndTime = Time.time + _monster.Stat.AttackRecoveryDuration;
        HideTelegraph();
    }

    // 전방 부채꼴 안의 대상에게 피해를 준다. 판정 거리 안의 콜라이더를 찾은 뒤 각도로 거른다.
    // 대상의 체력은 확인하지 않는다. 피해를 받을지, 막을지는 맞은 쪽이 정한다.
    private void DealDamage()
    {
        Vector3 center = GetHitCenter(_monster);
        int count = Physics.OverlapSphereNonAlloc(
            center,
            _monster.AttackHitRange,
            _hitBuffer,
            TargetLayerMask,
            QueryTriggerInteraction.Ignore
        );

        _damagedTargets.Clear();
        for (int i = 0; i < count; i++)
        {
            Collider hit = _hitBuffer[i];
            Vector3 hitPoint = hit.bounds.center;
            if (!IsInAttackArc(hitPoint))
                continue;

            // 콜라이더가 여러 개인 대상이 한 번의 공격에 두 번 맞지 않게 한다.
            IDamageable damageable = hit.GetComponentInParent<IDamageable>();
            if (damageable == null || _damagedTargets.Contains(damageable))
                continue;

            _damagedTargets.Add(damageable);
            damageable.TakeDamage(new DamageInfo(_monster.AttackDamage, hitPoint, transform.forward, false));
        }
    }

    // 판정 중심. 몸통 높이에서 재며, 높이는 몸 크기에 비례한다.
    private Vector3 GetHitCenter(NormalMonster monster)
    {
        return transform.position + Vector3.up * (_hitCenterHeight * monster.SizeRatio);
    }

    // 예고 이펙트를 한 번만 만들어 꺼 둔다. 공격할 때마다 새로 만들지 않는다.
    // 손 본은 스케일이 커서 자식으로 두면 이펙트 크기가 달라진다. 그래서 몬스터 루트 아래에 두고 위치만 맞춘다.
    private void CreateTelegraphEffect()
    {
        if (_telegraphEffectPrefab == null || _telegraphAnchor == null)
            return;

        _telegraphEffect = Instantiate(_telegraphEffectPrefab, _telegraphAnchor.position, transform.rotation, transform);
        _telegraphEffect.SetActive(false);
    }

    // 예고 이펙트를 켠다. 켤 때마다 이펙트가 처음부터 재생된다.
    private void ShowTelegraph()
    {
        if (_telegraphEffect == null)
            return;

        _telegraphEffect.transform.position = _telegraphAnchor.position;
        _telegraphEffect.SetActive(true);
        _isTelegraphShown = true;
        _telegraphEndTime = Time.time + _monster.Stat.AttackTelegraphDuration;
    }

    private void HideTelegraph()
    {
        if (!_isTelegraphShown)
            return;

        _isTelegraphShown = false;
        _telegraphEffect.SetActive(false);
    }

    // 예고음을 몬스터 위치에서 재생한다. 공격 중에는 방향을 바꾸지 않고 제자리에서 휘두르므로 위치를 따라가지 않는다.
    // 판정 뒤에 남는 꼬리는 짧아서 판정이 끝나거나 패링당해도 끊지 않고 자연스럽게 사라지게 둔다.
    private void PlayTelegraphSound()
    {
        if (_telegraphSoundCue == null || SoundManager.Instance == null)
            return;

        _telegraphSoundHandle = SoundManager.Instance.Play(_telegraphSoundCue, transform.position);
    }

    // 공격이 끊기거나 풀로 돌아갈 때 남은 예고음을 멈춘다. 이미 끝났으면 아무 일도 없다.
    private void StopTelegraphSound()
    {
        _telegraphSoundHandle.Stop();
        _telegraphSoundHandle = SoundHandle.None;
    }

    // 공격이 손을 휘두르기 전에 끊기거나 풀로 돌아갈 때 휘두르는 소리를 멈춘다. 이미 끝났으면 아무 일도 없다.
    private void StopSwingSound()
    {
        _swingSoundHandle.Stop();
        _swingSoundHandle = SoundHandle.None;
    }

    // 선택했을 때 판정 범위(전방 부채꼴의 양 끝과 정면)를 그린다. 수치를 맞출 때 쓴다.
    private void OnDrawGizmosSelected()
    {
        NormalMonster monster = _monster != null ? _monster : GetComponent<NormalMonster>();
        if (monster == null || monster.Stat == null)
            return;

        // 에디터에서 재생 전에는 크기가 정해지지 않아 기준 크기(배율 1)로 그린다.
        Vector3 center = GetHitCenter(monster);
        Vector3 forward = transform.forward * monster.AttackHitRange;
        float halfAngle = monster.Stat.AttackArcAngle * HalfAngleRatio;

        Gizmos.color = Color.red;
        Gizmos.DrawLine(center, center + forward);
        Gizmos.DrawLine(center, center + Quaternion.AngleAxis(-halfAngle, Vector3.up) * forward);
        Gizmos.DrawLine(center, center + Quaternion.AngleAxis(halfAngle, Vector3.up) * forward);
    }
}
