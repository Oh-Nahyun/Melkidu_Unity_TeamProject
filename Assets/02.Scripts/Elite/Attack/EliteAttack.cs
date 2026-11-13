using System;
using System.Collections.Generic;
using PixPlays.ElementalVFX;
using UnityEngine;
using UnityEngine.Serialization;

// 엘리트의 공격 판정.
// attack_1~7 클립에 심은 애니메이션 이벤트(AnimEvent_HitOn / AnimEvent_HitOff)가 판정 창을 열고 닫는다.
// Animator 와 같은 오브젝트(엘리트 루트)에 있어야 이벤트를 받을 수 있다.
[RequireComponent(typeof(EliteRig))]
public class EliteAttack : MonoBehaviour
{
    // 지금 처리 중인 HitOn 이벤트 자신을 다음 타격으로 잡지 않기 위한 여유 시간(초).
    private const float NextHitEpsilon = 0.02f;

    public enum AttackShape
    {
        Unset = 0,
        ForwardCircle = 1,
        AroundSelf = 2,
        Projectile = 3,

        // 정면으로 뻗는 직선(빔). Distance 에서 시작해 ProjectileRange 길이, Radius 반폭의 캡슐로 판정한다.
        Line = 4,
    }

    // 땅 속성 효과와 손에서 던지는 투사체가 시작되는 위치.
    public enum VfxAnchor
    {
        // 판정 중심 바로 아래 지면. 범위 공격(AroundSelf 는 엘리트 발밑).
        HitCenter = 0,

        // 엘리트 발밑.
        Self = 1,

        // 왼손 무기 소켓. 무기를 쥔 오른손 대신 왼손으로 시전하는 공격에 쓴다.
        LeftHand = 2,

        // 무기(낫) 자루 끝.
        WeaponTip = 3,
    }

    [Serializable]
    public class AttackData
    {
        [Tooltip("Animator 상태 이름 (Attack1 ~ Attack7)")]
        public string StateName = "Attack1";

        [Tooltip("공격 형태. Unset 이면 실행 시 기획 기본값을 적용한다.")]
        public AttackShape Shape = AttackShape.Unset;

        [Tooltip("한 번 맞았을 때 들어가는 데미지")]
        public float Damage = 25f;

        [Tooltip("정면으로 띄우는 판정 중심 거리. Projectile 은 검기 생성 위치.")]
        public float Distance = 1.8f;

        [Tooltip("판정 구 반지름. Projectile 은 검기 폭의 절반.")]
        public float Radius = 1.6f;

        [Tooltip("판정 중심 높이")]
        public float Height = 1.1f;

        [Tooltip("검기 속도 (m/s)")]
        public float ProjectileSpeed = 13f;

        [Tooltip("검기가 날아가는 거리 (m). 예고 표시 길이도 같다.")]
        public float ProjectileRange = 6f;

        [Tooltip("패링 가능한 공격인지. 체크하면 빨간 예고(패링 가능), 해제하면 보라 예고(패링 불가, 회피해야 함)")]
        public bool Parryable = true;

        [Tooltip("일반 상태 공격 풀에 넣을지. 체크한 공격 중에서 거리에 맞는 것을 무작위로 고른다.")]
        public bool UseInNormal = true;

        [Tooltip("격노 상태 공격 풀에 넣을지. 체크한 공격 중에서 거리에 맞는 것을 무작위로 고른다.")]
        public bool UseInRage = true;

        [Tooltip("AI 가 이 공격을 고를 수 있는 플레이어와의 최소 거리 (m)")]
        public float MinUseDistance = 0f;

        [Tooltip("AI 가 이 공격을 고를 수 있는 플레이어와의 최대 거리 (m). 예고 중 플레이어가 이보다 멀어지면 취소 기준도 늘어난다.")]
        public float MaxUseDistance = 3f;

        [Tooltip("판정이 열릴 때(AnimEvent_HitOn) 엘리트 위치에서 내는 휘두르기 소리. 비우면 소리를 내지 않는다.")]
        public SoundCue SwingCue;

        [Tooltip("판정이 열릴 때 판정 중심에서 내는 충격음 (내려찍기 등). 비우면 소리를 내지 않는다.")]
        public SoundCue ImpactCue;

        [Header("땅 속성 효과")]
        [Tooltip("판정이 열릴 때(AnimEvent_HitOn) 재생할 효과 프리팹. PixPlays 효과(EarthBlast, EarthSlamSpikesAoeVFX, EarthBeam 등)나 일반 파티클 프리팹. 비우면 효과 없이 공격한다.")]
        public GameObject ElementVfx;

        [Tooltip("효과가 시작되는 위치. 투사체 공격은 LeftHand / WeaponTip 이면 그 위치에서 던진다.")]
        public VfxAnchor VfxSource = VfxAnchor.HitCenter;

        [Tooltip("효과 재생 시간(초). 빔은 빔이 유지되는 시간이다.")]
        public float VfxDuration = 1f;

        [Tooltip("효과 크기. 판정 반지름(Radius)에 곱한다.")]
        public float VfxRadiusMultiplier = 1f;

        [Tooltip("투사체 공격에서 기본 검기 대신 날아갈 외형 프리팹 (StonebulletProjectile 등). 비우면 검기를 그린다.")]
        public GameObject ProjectileVisual;

        [Tooltip("투사체가 대상·벽에 맞거나 사거리 끝에 닿았을 때 재생할 효과 (StonebulletHit 등)")]
        public GameObject ProjectileHitVfx;

        [Tooltip("투사체가 대상을 뚫고 계속 날아가는지. 해제하면 처음 맞힌 대상에서 멈춘다.")]
        public bool ProjectilePierce = true;
    }

    [Header("공격 데이터")]
    [Tooltip("공격 목록과 일반/격노 공격 풀, 패링 가능 여부를 담은 에셋 (EliteAttackSet)")]
    [SerializeField] private EliteAttackSet _attackSet;

    [Header("판정")]
    [Tooltip("맞는 대상 레이어. 기본값은 Player.")]
    [SerializeField] private LayerMask _targetMask = 1 << Layers.Player;

    [Header("효과 기준점")]
    [Tooltip("왼손 시전 위치 (hand_l/weapon_l). VfxSource 가 LeftHand 인 공격이 쓴다.")]
    [SerializeField] private Transform _leftHandAnchor;

    [Tooltip("무기 끝 위치 (weapon_r/Scythe/WeaponTip). VfxSource 가 WeaponTip 인 공격이 쓴다.")]
    [FormerlySerializedAs("_swordTipAnchor")]
    [SerializeField] private Transform _weaponTipAnchor;

    private readonly Dictionary<int, AttackData> _attackByState = new Dictionary<int, AttackData>();

    // 공격 인덱스별 애니메이터 상태(트리거) 해시. StateName 에서 한 번만 만든다.
    private int[] _stateHashes = Array.Empty<int>();

    private EliteRig _rig;
    private Animator _animator;
    private AttackData _current;
    private int _attackStateHash;
    private bool _hitWindowOpen;
    private bool _parriedThisWindow;

    // 지금 재생 중인 땅 속성 효과(빔 등). 공격이 끊기거나 사망하면 같이 끈다.
    private BaseVfx _activeVfx;

    // 패링으로 공격이 끊긴 뒤에는 다음 공격이 시작될 때까지 남은 애니메이션 이벤트를 무시한다.
    // 크로스페이드 중에는 끊긴 클립의 이벤트가 아직 발생할 수 있다.
    private bool _attackCancelled;

    public AttackData Current => _current;
    public int AttackCount => _attackSet != null ? _attackSet.Count : 0;
    public bool IsHitWindowOpen => _hitWindowOpen;
    public bool IsParryableAttack => _hitWindowOpen && _current != null && _current.Parryable && !_parriedThisWindow;

    public AttackData GetAttack(int index)
    {
        return _attackSet != null ? _attackSet.Get(index) : null;
    }

    // 공격을 시작할 때 넣는 애니메이터 트리거 해시. 트리거 이름은 상태 이름(StateName)과 같다.
    public int GetStateHash(int index)
    {
        return index >= 0 && index < _stateHashes.Length ? _stateHashes[index] : 0;
    }

    private void Awake()
    {
        _rig = GetComponent<EliteRig>();
        _animator = _rig.Animator;

        if (_attackSet == null)
        {
            Debug.LogError("[EliteAttack] 공격 데이터(EliteAttackSet)가 지정되지 않았습니다.", this);
        }

        _stateHashes = new int[AttackCount];
        for (int i = 0; i < _stateHashes.Length; i++)
        {
            AttackData attack = GetAttack(i);
            if (attack == null || string.IsNullOrEmpty(attack.StateName))
            {
                continue;
            }

            _stateHashes[i] = Animator.StringToHash(attack.StateName);
            _attackByState[_stateHashes[i]] = attack;
        }

        if (_animator == null)
        {
            Debug.LogError("[EliteAttack] 같은 오브젝트에 Animator 가 없습니다.", this);
        }
    }

    private void Update()
    {
        if (!_hitWindowOpen || _animator == null)
        {
            return;
        }

        if (_animator.IsInTransition(0))
        {
            return;
        }

        if (_animator.GetCurrentAnimatorStateInfo(0).shortNameHash != _attackStateHash)
        {
            _hitWindowOpen = false;
        }
    }

    // 새 공격 애니메이션을 시작할 때 호출한다. 이전 공격이 패링으로 끊겼던 기록을 지운다.
    public void BeginAttack()
    {
        _attackCancelled = false;
    }

    public void AnimEvent_HitOn()
    {
        if (_attackCancelled)
        {
            return;
        }

        AttackData attack = ResolveAttack(out int stateHash);
        if (attack == null)
        {
            Debug.LogWarning("[EliteAttack] 현재 애니메이터 상태에 해당하는 공격 데이터가 없습니다.", this);
            return;
        }

        _current = attack;
        _attackStateHash = stateHash;
        _hitWindowOpen = true;
        _parriedThisWindow = false;

        if (attack.Shape == AttackShape.Projectile)
        {
            SpawnProjectile(attack);
        }

        PlayElementVfx(attack);

        if (_rig.Telegraph != null)
        {
            _rig.Telegraph.Impact(GetNextHitDelay(stateHash));
        }

        if (_rig.WeaponGlow != null)
        {
            _rig.WeaponGlow.Flash();
        }

        if (_rig.Sound != null)
        {
            _rig.Sound.PlayAttackHit(attack);
        }
    }

    public void AnimEvent_HitOff()
    {
        if (!_hitWindowOpen)
        {
            return;
        }

        AttackData attack = _current;
        _hitWindowOpen = false;

        if (attack == null || _parriedThisWindow)
        {
            return;
        }

        EliteAttackHitbox.DealDamage(transform, attack, _targetMask);
    }

    // 공격이 끊기거나 사망했을 때 재생 중인 땅 속성 효과(빔 등)를 끈다. EliteRig 가 호출한다.
    public void StopActiveVfx()
    {
        if (_activeVfx != null)
        {
            _activeVfx.Stop();
        }

        _activeVfx = null;
    }

    // 투사체를 띄운다. 손·무기 끝에서 던지는 공격은 그 위치에서 예고 레인 끝을 향해 날린다.
    private void SpawnProjectile(AttackData attack)
    {
        Transform anchor = GetAnchor(attack.VfxSource);
        if (anchor == null)
        {
            Vector3 origin = EliteAttackHitbox.GetProjectileOrigin(transform, attack);
            _rig.SpawnSwordWave(attack, origin, transform.rotation, _targetMask);
            return;
        }

        Vector3 direction = EliteAttackHitbox.GetAttackEnd(transform, attack) - anchor.position;
        Quaternion rotation = direction.sqrMagnitude > 0.001f ? Quaternion.LookRotation(direction) : transform.rotation;
        _rig.SpawnSwordWave(attack, anchor.position, rotation, _targetMask);
    }

    // 공격 데이터에 지정한 땅 속성 효과를 시작 위치에서 판정 방향(빔은 레인 끝)으로 재생한다.
    // 손·무기 끝에서 시작하는 효과는 기준점을 따라가도록 Transform 을 넘긴다(빔이 무기를 따라 움직인다).
    private void PlayElementVfx(AttackData attack)
    {
        if (attack.ElementVfx == null)
        {
            return;
        }

        Transform anchor = GetAnchor(attack.VfxSource);
        Vector3 source = anchor != null ? anchor.position : GetGroundSource(attack);
        Vector3 target = EliteAttackHitbox.GetAttackEnd(transform, attack);
        float radius = attack.Radius * attack.VfxRadiusMultiplier;

        VfxData data = anchor != null
            ? new VfxData(anchor, target, attack.VfxDuration, radius)
            : new VfxData(source, target, attack.VfxDuration, radius);

        BaseVfx vfx = EliteVfx.Spawn(attack.ElementVfx, source, transform.rotation, data, attack.VfxDuration);
        if (vfx != null)
        {
            _activeVfx = vfx;
        }
    }

    // 손·무기 끝 기준점. 지면에서 시작하는 효과이거나 기준점이 비어 있으면 null.
    private Transform GetAnchor(VfxAnchor anchor)
    {
        switch (anchor)
        {
            case VfxAnchor.LeftHand:
                return _leftHandAnchor;
            case VfxAnchor.WeaponTip:
                return _weaponTipAnchor;
            default:
                return null;
        }
    }

    // 지면에서 시작하는 효과 위치. Self 는 발밑, 그 밖에는 판정 중심 바로 아래 지면.
    private Vector3 GetGroundSource(AttackData attack)
    {
        if (attack.VfxSource == VfxAnchor.Self)
        {
            return transform.position;
        }

        Vector3 center = EliteAttackHitbox.GetHitCenter(transform, attack);
        center.y = transform.position.y;
        return center;
    }

    // 패링당했다. 이번 공격은 데미지 없이 끝나고, 판정 창을 닫아 같은 공격이 다시 패링되지 않게 한다.
    public void NotifyParried()
    {
        _parriedThisWindow = true;
        _hitWindowOpen = false;
        _attackCancelled = true;
    }

    // 같은 공격 클립에서 다음 AnimEvent_HitOn 까지 남은 시간(초). 콤보의 마지막 타격이면 0을 돌려준다.
    // 콤보 타수와 간격은 클립의 애니메이션 이벤트에서 읽으므로 따로 설정할 필요가 없다.
    private float GetNextHitDelay(int stateHash)
    {
        bool isNextState = _animator.IsInTransition(0)
            && _animator.GetNextAnimatorStateInfo(0).shortNameHash == stateHash;
        AnimatorStateInfo state = isNextState
            ? _animator.GetNextAnimatorStateInfo(0)
            : _animator.GetCurrentAnimatorStateInfo(0);
        AnimatorClipInfo[] clips = isNextState
            ? _animator.GetNextAnimatorClipInfo(0)
            : _animator.GetCurrentAnimatorClipInfo(0);

        if (clips.Length == 0 || clips[0].clip == null)
            return 0f;

        AnimationClip clip = clips[0].clip;
        float playbackSpeed = state.speed * state.speedMultiplier * _animator.speed;
        if (playbackSpeed <= 0f)
            return 0f;

        float now = Mathf.Repeat(state.normalizedTime, 1f) * clip.length;
        float nextHitTime = float.MaxValue;

        foreach (AnimationEvent animationEvent in clip.events)
        {
            if (animationEvent.functionName == nameof(AnimEvent_HitOn)
                && animationEvent.time > now + NextHitEpsilon
                && animationEvent.time < nextHitTime)
            {
                nextHitTime = animationEvent.time;
            }
        }

        return nextHitTime == float.MaxValue ? 0f : (nextHitTime - now) / playbackSpeed;
    }

    private AttackData ResolveAttack(out int stateHash)
    {
        stateHash = 0;
        if (_animator == null)
        {
            return null;
        }

        AnimatorStateInfo current = _animator.GetCurrentAnimatorStateInfo(0);
        if (_attackByState.TryGetValue(current.shortNameHash, out AttackData attack))
        {
            stateHash = current.shortNameHash;
            return attack;
        }

        if (_animator.IsInTransition(0))
        {
            AnimatorStateInfo next = _animator.GetNextAnimatorStateInfo(0);
            if (_attackByState.TryGetValue(next.shortNameHash, out attack))
            {
                stateHash = next.shortNameHash;
                return attack;
            }
        }

        return null;
    }

    private void OnDrawGizmosSelected()
    {
        AttackData attack = _current ?? GetAttack(0);

        EliteAttackHitbox.DrawGizmos(transform, attack);
    }
}
