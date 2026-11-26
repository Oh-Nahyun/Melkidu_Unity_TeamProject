using UnityEngine;

// 엘리트 공격 하나의 설정. 11.ScriptableObjects/Elite/Attack 폴더에 두면 EliteAttack 목록에 자동으로 들어간다.
// 인스펙터는 EliteAttackDataEditor 가 공격 형태에 맞는 항목만 묶어서 보여 준다. 묶음 제목은 그쪽에서 그리므로 여기에는 [Header] 를 달지 않는다.
[CreateAssetMenu(fileName = "EliteAttack", menuName = "Scriptable Objects/EliteAttackData")]
public class EliteAttackData : ScriptableObject
{
    // 애니메이션
    [Tooltip("Animator 상태 이름이자 트리거 이름 (Attack1 ~ Attack10)")]
    [SerializeField] private string _stateName = "Attack1";

    // 판정
    [Tooltip("공격 형태. WeaponTrace(낫 궤적)는 낫보다 바깥으로 넓힌 궤적 띠가 지나간 자리로 판정하므로 아래 거리·반지름·높이를 쓰지 않고 바닥 예고도 그리지 않는다.")]
    [SerializeField] private EliteAttack.AttackShape _shape = EliteAttack.AttackShape.ForwardCircle;

    [Tooltip("한 번 맞았을 때 들어가는 데미지")]
    [SerializeField] private float _damage = 25f;

    [Tooltip("정면으로 띄우는 판정 중심 거리. 투사체·빔은 시작 위치, 부채꼴은 꼭짓점 위치.")]
    [SerializeField] private float _distance = 1.8f;

    [Tooltip("판정 구 반지름. 투사체·빔은 폭의 절반, 부채꼴은 꼭짓점에서 호까지의 길이.")]
    [SerializeField] private float _radius = 1.6f;

    [Tooltip("판정 중심 높이")]
    [SerializeField] private float _height = 1.1f;

    [Tooltip("부채꼴(Fan) 공격의 펼쳐지는 전체 각도 (도). 정면을 기준으로 좌우 절반씩 펼쳐진다.")]
    [SerializeField, Range(1f, 360f)] private float _fanAngle = 70f;

    [Tooltip("투사체 속도 (m/s)")]
    [SerializeField] private float _projectileSpeed = 13f;

    [Tooltip("투사체·빔이 닿는 거리 (m). 예고 표시 길이도 같다.")]
    [SerializeField] private float _projectileRange = 6f;

    [Tooltip("범위 배율. 반지름(Radius)과 사거리(ProjectileRange)에 곱해 판정 범위를 키우고, 효과 크기도 반지름을 따라 함께 커진다. 거리(Distance)·높이·각도는 그대로다.")]
    [SerializeField, Min(0.01f)] private float _areaScale = 1f;

    // 패링 / 강 공격 / 공격 풀
    [Tooltip("패링 가능한 공격인지. 기획상 모든 공격은 패링할 수 있다.")]
    [SerializeField] private bool _parryable = true;

    [Tooltip("강 공격(빨간 예고). 대시 무적으로 피할 수 없고, 플레이어의 패링 버퍼(미리 누른 패링)가 기본으로 적용되지 않는다.")]
    [SerializeField] private bool _isHeavy;

    [Tooltip("강 공격의 붉은 기운(EliteHeavyAura)을 첫 판정(AnimEvent_HitOn)보다 몇 초 먼저 두를지. 예고 시간이 이에 맞게 자동으로 정해지고, 격노 배율을 받지 않는다.")]
    [SerializeField, Min(0f)] private float _heavyAuraLeadTime = 1.5f;

    [Tooltip("공격 모션 시작부터 첫 판정(AnimEvent_HitOn)까지의 시간(초). 에디터가 애니메이터에서 자동으로 측정해 채우므로 직접 고치지 않는다. 음수면 아직 측정하지 못한 것이다.")]
    [SerializeField] private float _firstHitTime = -1f;

    [Tooltip("일반 상태 공격 풀에 넣을지. 체크한 공격 중에서 거리에 맞는 것을 무작위로 고른다.")]
    [SerializeField] private bool _useInNormal = true;

    [Tooltip("격노 상태 공격 풀에 넣을지. 체크한 공격 중에서 거리에 맞는 것을 무작위로 고른다.")]
    [SerializeField] private bool _useInRage = true;

    [Tooltip("AI 가 이 공격을 고를 수 있는 플레이어와의 최소 거리 (m)")]
    [SerializeField] private float _minUseDistance;

    [Tooltip("AI 가 이 공격을 고를 수 있는 플레이어와의 최대 거리 (m). 예고 중 플레이어가 이보다 멀어지면 취소 기준도 늘어난다.")]
    [SerializeField] private float _maxUseDistance = 3f;

    [Tooltip("맞은 쪽을 밀어내는 종류. 밀려나는 거리와 넉백 여부는 맞은 쪽이 정한다. 밀어내지 않으면 None.")]
    [SerializeField] private KnockbackType _knockback = KnockbackType.None;

    // 마무리 타격
    [Tooltip("콤보의 마지막 타격(AnimEvent_HitOn)에서 함께 발동할 공격. 그 공격의 바닥 예고·땅 속성 효과·충격음·범위 판정이 이 공격의 판정에 더해진다. 비우면 없다.")]
    [SerializeField] private EliteAttackData _finisher;

    [Tooltip("마무리 타격의 땅 속성 효과·충격음을 판정이 열린 뒤(AnimEvent_HitOn) 몇 초 늦게 재생할지. 무기가 땅에 닿는 순간에 맞출 때 쓴다. 판정과 범위 피해 시점은 바뀌지 않는다. 범위 피해는 판정이 끝날 때(AnimEvent_HitOff) 들어가므로 그보다 길게 잡지 않는다.")]
    [SerializeField, Min(0f)] private float _finisherDelay;

    // 소리
    [Tooltip("판정이 열릴 때(AnimEvent_HitOn) 엘리트 위치에서 내는 휘두르기 소리. 비우면 소리를 내지 않는다.")]
    [SerializeField] private SoundCue _swingCue;

    [Tooltip("판정이 열릴 때 판정 중심에서 내는 충격음 (내려찍기 등). 비우면 소리를 내지 않는다.")]
    [SerializeField] private SoundCue _impactCue;

    [Tooltip("투사체가 날아가는 동안 따라다니는 반복 소리 (돌 굴러가는 소리 등). 비우면 엘리트의 기본 검기 비행음을 쓴다.")]
    [SerializeField] private SoundCue _projectileFlyCue;

    [Tooltip("투사체가 대상·벽에 맞거나 사거리 끝에 닿거나 받아쳐져 사라질 때 그 자리에서 내는 소리 (돌 박살 등). 비우면 소리를 내지 않는다.")]
    [SerializeField] private SoundCue _projectileHitCue;

    // 카메라 흔들림
    [Tooltip("판정이 열릴 때(AnimEvent_HitOn) 판정 중심에서 일으킬 카메라 흔들림 (CS_Light / CS_Medium / CS_Heavy). 마무리 타격으로 쓰이면 마무리 효과 시점에 흔든다. 비우면 흔들지 않는다.")]
    [SerializeField] private CameraShakePreset _cameraShake;

    [Tooltip("카메라 흔들림 세기 배율. 프리셋 기본 세기에 곱한다.")]
    [SerializeField, Min(0f)] private float _cameraShakeStrength = 1f;

    // 땅 속성 효과
    [Tooltip("판정이 열릴 때(AnimEvent_HitOn) 재생할 효과 프리팹 (VFX_EliteEarthBlast 등 파티클 프리팹). 비우면 효과 없이 공격한다.")]
    [SerializeField] private GameObject _elementVfx;

    [Tooltip("효과가 시작되는 위치. 투사체 공격은 LeftHand / WeaponTip 이면 그 위치에서 던진다.")]
    [SerializeField] private EliteAttack.VfxAnchor _vfxSource = EliteAttack.VfxAnchor.HitCenter;

    [Tooltip("효과 재생 시간(초). 빔은 빔이 유지되는 시간이다.")]
    [SerializeField] private float _vfxDuration = 1f;

    [Tooltip("효과를 판정(AnimEvent_HitOn)보다 몇 초 먼저 재생할지. 돌이 모였다가 던져지는 시전 효과처럼 모이는 시간이 있는 효과에 쓴다. 투사체는 그대로 판정이 열릴 때 날아간다. 0이면 판정이 열릴 때 재생한다.")]
    [SerializeField, Min(0f)] private float _vfxLeadTime;

    [Tooltip("효과 색을 바꿀지. 켜면 색이 들어간 파티클(빔 몸통·시전·연기 등)의 시작 색을 아래 색으로 바꾼다. 섬광·돌 조각처럼 흰색인 파티클은 그대로 둔다.")]
    [SerializeField] private bool _overrideVfxColor;

    [Tooltip("효과 색 덮어쓰기를 켰을 때 쓸 색. 알파는 원래 파티클 값을 유지한다.")]
    [SerializeField] private Color _vfxColor = Color.white;

    [Tooltip("효과 크기. 판정 반지름(Radius)에 곱한다. 장판형 효과와 기준 반지름이 적힌 효과(EliteVfxRadiusScale)에 쓰인다.")]
    [SerializeField] private float _vfxRadiusMultiplier = 1f;

    [Tooltip("효과 프리팹 전체의 크기 배율. 효과 프리팹은 사람 크기 기준이라 엘리트 덩치와 바닥 예고 범위에 맞게 키울 때 쓴다. 장판형 효과는 반지름에, 빔은 굵기에, 시전·투사체·명중 효과는 전체 크기에 곱한다. 판정 범위는 바뀌지 않는다.")]
    [SerializeField] private float _vfxScale = 1f;

    [Tooltip("투사체 공격에서 기본 검기 대신 날아갈 외형 프리팹 (StonebulletProjectile 등). 비우면 검기를 그린다.")]
    [SerializeField] private GameObject _projectileVisual;

    [Tooltip("투사체가 대상·벽에 맞거나 사거리 끝에 닿았을 때 재생할 효과 (StonebulletHit 등)")]
    [SerializeField] private GameObject _projectileHitVfx;

    [Tooltip("투사체가 대상을 뚫고 계속 날아가는지. 해제하면 처음 맞힌 대상에서 멈춘다.")]
    [SerializeField] private bool _projectilePierce = true;

    [Tooltip("판정이 열린 뒤(AnimEvent_HitOn) 몇 초 뒤에 투사체(검기)를 날릴지. 무기가 정면을 지나는 순간에 맞출 때 쓴다. 그 사이 패링되거나 공격이 끊기면 날리지 않는다. 판정이 닫히기(AnimEvent_HitOff) 전으로 잡는다.")]
    [SerializeField, Min(0f)] private float _projectileDelay;

    [Tooltip("투사체가 사거리 끝에 닿을 때의 크기 배율. 날아간 거리에 따라 1에서 이 값까지 커지며, 외형·피격 범위·폭발 효과가 함께 커진다. 1이면 커지지 않는다.")]
    [SerializeField, Min(1f)] private float _projectileEndScale = 1f;

    [Tooltip("투사체가 플레이어 쪽으로 도는 속도 (도/초, 수평만). 0이면 유도하지 않는다. 플레이어를 지나치면 더 돌지 않는다.")]
    [SerializeField, Min(0f)] private float _projectileHomingSpeed;

    [Tooltip("투사체가 유도로 틀 수 있는 최대 각도 (도). 처음 방향에서 이보다 더 돌지 않아 크게 옆으로 돌면 피할 수 있다.")]
    [SerializeField, Range(0f, 180f)] private float _projectileHomingMaxAngle = 30f;

    // 패링 전조
    [Tooltip("낫 궤적 공격에서 타격마다 '맞는 순간'이 판정 시작(AnimEvent_HitOn)보다 몇 초 뒤인지 (클립 기준 초, 콤보는 타격 순서대로). 낫 끝이 정면을 지나는 순간으로 잡는다. 낫 끝 번쩍임이 이 순간 직전에 켜져 이 순간에 꺼진다. 비우면 판정 시작 순간이다. 범위 공격은 판정 끝(피해가 들어가는 순간)을, 투사체는 투사체가 닿는 순간을 쓰므로 비워 둔다.")]
    [NonReorderable]
    [SerializeField] private float[] _contactDelays = System.Array.Empty<float>();

    // 낫 궤적 + 검기
    [Tooltip("낫 궤적(WeaponTrace) 공격이 판정이 열릴 때 검기도 함께 날릴지. 검기는 투사체 설정(속도·사거리·발사 지연·외형·명중 효과)과 거리·반지름(폭의 절반)·높이를 쓴다. 낫에 이미 맞은 대상은 검기에 다시 맞지 않는다.")]
    [SerializeField] private bool _releasesSwordWave;

    // 공격 중 추적
    [Tooltip("공격 중 플레이어를 다시 조준하고 내딛는 설정. 콤보와 투사체 공격에 쓴다.")]
    [SerializeField] private EliteComboTrackingSettings _tracking = new EliteComboTrackingSettings();

    public string StateName => _stateName;
    public EliteAttack.AttackShape Shape => _shape;
    public float Damage => _damage;
    public float Distance => _distance;
    public float Radius => _radius * _areaScale;
    public float Height => _height;
    public float FanAngle => _fanAngle;
    public EliteAttackData Finisher => _finisher;
    public float FinisherDelay => _finisherDelay;
    public float ProjectileSpeed => _projectileSpeed;
    public float ProjectileRange => _projectileRange * _areaScale;
    public bool Parryable => _parryable;
    public bool IsHeavy => _isHeavy;
    public float HeavyAuraLeadTime => _heavyAuraLeadTime;
    public float FirstHitTime => _firstHitTime;

    // 강 공격은 예고 시간 + 모션의 첫 판정까지 시간이 붉은 기운 시간과 같아지도록 예고 시간을 정한다. 측정값이 없으면 false.
    public bool TryGetHeavyTelegraphDuration(out float duration)
    {
        duration = 0f;
        if (!_isHeavy || _firstHitTime < 0f)
        {
            return false;
        }

        duration = Mathf.Max(0f, _heavyAuraLeadTime - _firstHitTime);
        return true;
    }
    public KnockbackType Knockback => _knockback;

    // 강 공격이거나 패링할 수 없는 공격이면 빨간 예고다.
    public bool UsesDangerWarning => _isHeavy || !_parryable;

    public bool UsesGroundTelegraph => _shape != EliteAttack.AttackShape.WeaponTrace;

    // 기획: 낫으로 직접 베는 공격을 패링해야만 패링 누적이 오른다. 투사체·빔·범위 이펙트 공격은 막기만 한다.
    public bool AddsParryStack => _shape == EliteAttack.AttackShape.WeaponTrace;
    public bool UseInNormal => _useInNormal;
    public bool UseInRage => _useInRage;
    public float MinUseDistance => _minUseDistance;
    public float MaxUseDistance => _maxUseDistance;
    public SoundCue SwingCue => _swingCue;
    public SoundCue ImpactCue => _impactCue;
    public SoundCue ProjectileFlyCue => _projectileFlyCue;
    public SoundCue ProjectileHitCue => _projectileHitCue;
    public CameraShakePreset CameraShake => _cameraShake;
    public float CameraShakeStrength => _cameraShakeStrength;
    public GameObject ElementVfx => _elementVfx;
    public EliteAttack.VfxAnchor VfxSource => _vfxSource;
    public float VfxDuration => _vfxDuration;
    public float VfxLeadTime => _vfxLeadTime;
    public bool OverrideVfxColor => _overrideVfxColor;
    public Color VfxColor => _vfxColor;
    public float VfxRadiusMultiplier => _vfxRadiusMultiplier;
    public float VfxScale => _vfxScale;
    public GameObject ProjectileVisual => _projectileVisual;
    public GameObject ProjectileHitVfx => _projectileHitVfx;
    public bool ProjectilePierce => _projectilePierce;
    public bool ReleasesSwordWave => _shape == EliteAttack.AttackShape.WeaponTrace && _releasesSwordWave;
    public float ProjectileDelay => _projectileDelay;
    public EliteComboTrackingSettings Tracking => _tracking;
    public float ProjectileEndScale => _projectileEndScale;
    public float ProjectileHomingSpeed => _projectileHomingSpeed;
    public float ProjectileHomingMaxAngle => _projectileHomingMaxAngle;

    // 타격 하나가 플레이어에게 맞는 순간 (클립 기준 초). 낫 끝 패링 전조(번쩍임)를 이 순간에 맞춘다.
    // 범위 공격은 피해가 들어가는 판정 끝, 낫 궤적은 판정 시작 + ContactDelay. 투사체는 투사체가 직접 번쩍이므로 false.
    public bool TryGetContactTime(int hitIndex, float hitOnTime, float hitOffTime, out float contactTime)
    {
        contactTime = hitOnTime;

        if (EliteAttackHitbox.UsesArea(this))
        {
            contactTime = hitOffTime;
            return true;
        }

        if (_shape != EliteAttack.AttackShape.WeaponTrace)
        {
            return false;
        }

        if (_contactDelays.Length > 0)
        {
            contactTime += _contactDelays[Mathf.Clamp(hitIndex, 0, _contactDelays.Length - 1)];
        }

        return true;
    }
}
