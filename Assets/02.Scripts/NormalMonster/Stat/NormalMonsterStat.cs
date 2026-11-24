using UnityEngine;

// 일반 몬스터의 전투 설정 데이터.
// 여러 몬스터가 같은 에셋을 공유하므로 설정값만 둔다.
// 현재 체력, 경직 누적시간, 면역 타이머 같은 런타임 상태는 몬스터 인스턴스가 따로 관리한다.
[CreateAssetMenu(fileName = "NormalMonsterStat", menuName = "Scriptable Objects/NormalMonsterStat")]
public class NormalMonsterStat : ScriptableObject
{
    [Header("기본 능력치")]

    [Tooltip("최대 체력")]
    [SerializeField, Min(1f)]
    private float _maxHealth = 30f;

    [Tooltip("이동 속도 (m/s). 탐지 거리 안에서 달려서 쫓을 때의 속도")]
    [SerializeField, Min(0f)]
    private float _moveSpeed = 3.5f;

    [Tooltip("탐지 거리 밖에서 걸어서 다가갈 때의 속도 비율. 이동 속도에 곱한다 (0.5 = 절반)")]
    [SerializeField, Range(0f, 1f)]
    private float _walkSpeedRatio = 0.5f;

    [Tooltip("플레이어 탐지 거리 (m). 이 거리 밖에서는 걸어서 다가가고, 안에서는 달려서 쫓는다")]
    [SerializeField, Min(0f)]
    private float _detectionRange = 15f;

    [Tooltip("공격을 시작하는 거리 (m)")]
    [SerializeField, Min(0f)]
    private float _attackRange = 1.5f;

    [Tooltip("일반 공격 피해량")]
    [SerializeField, Min(0f)]
    private float _attackDamage = 8f;

    // 판정 타이밍은 공격 애니메이션(Punch2) 이벤트가 기준이다. NormalMonsterAttack이 처리한다.
    // 예고는 공격을 시작하는 순간(무기 끝 흰색 번뜩임 VFX)이고,
    // 클립의 OnParryWindowBegin / OnParryWindowEnd 이벤트가 판정 구간을 열고 닫는다. 구간이 닫힐 때 피해가 들어간다.
    // 판정 시점은 이벤트로만 정하고 타이머로 정하지 않는다. 예고 시간은 예고 이펙트를 보여 주는 길이로 쓴다.
    // TODO: 동시 공격 몬스터 수(기본 2)는 개별 몬스터가 아니라 무리 전투 공통 설정에 둔다. 무리 행동 구현 시 추가.
    [Header("공격 설정")]

    [Tooltip("공격 예고 시간 (초). 공격 시작부터 이 시간 동안 예고 이펙트를 보여 준다. 클립의 판정 시점도 이 값에 맞춘다")]
    [SerializeField, Min(0f)]
    private float _attackTelegraphDuration = 0.4f;

    [Tooltip("공격 후딜레이 (초). 판정이 끝난 뒤 이 시간 동안 다음 행동을 하지 않는다")]
    [SerializeField, Min(0f)]
    private float _attackRecoveryDuration = 0.8f;

    [Tooltip("전방 부채꼴 공격 각도 (도). 임시값")]
    [SerializeField, Range(0f, 360f)]
    private float _attackArcAngle = 90f;

    [Tooltip("공격 판정 거리 (m)")]
    [SerializeField, Min(0f)]
    private float _attackHitRange = 1.5f;

    // 패링 가능 구간은 IParryable 규약대로 공격 판정 구간(애니메이션 이벤트)과 같다.
    // 그래서 패링 판정 시간 필드는 두지 않는다.
    [Header("패링 설정")]

    [Tooltip("패링 가능 여부")]
    [SerializeField] private bool _parryable = true;

    // NormalMonsterParry가 Awake에서 이 값으로 ParryStack의 그로기 시간을 덮어쓴다. ParryStack 인스펙터 값은 쓰지 않는다.
    [Tooltip("패링당한 몬스터의 그로기 지속시간 (초)")]
    [SerializeField, Min(0f)]
    private float _parryGroggyDuration = 2f;

    // AttackManager.PushAround가 이 반경 안의 다른 잡몹을 Knockback 상태로 민다. 0이면 밀쳐내기가 일어나지 않는다.
    [Tooltip("패링 성공 시 주변 몬스터 밀쳐내기 반경 (m)")]
    [SerializeField, Min(0f)]
    private float _parryPushRadius = 3f;

    // 0이면 밀쳐내기가 일어나지 않는다.
    [Tooltip("주변 몬스터를 밀쳐내는 거리 (m)")]
    [SerializeField, Min(0f)]
    private float _parryPushDistance = 1.5f;

    // AttackManager.PushAround가 거리에 비례해 넉백 시작을 늦춘다. 반경 끝의 몬스터는 이 시간 뒤에 밀린다.
    // 밀쳐내기 파형(VFX_NormalMonsterPushWave)의 링 크기 곡선을 바꾸면 이 값도 맞춘다. 0이면 모두 바로 밀린다.
    [Tooltip("밀쳐내기 파형이 반경 끝에 닿는 시간 (초). 파형이 닿는 순간 밀리도록 거리에 비례해 넉백을 늦춘다")]
    [SerializeField, Min(0f)]
    private float _parryPushWaveArrivalTime = 0.2f;

    [Tooltip("주변 몬스터에게도 패링 효과(밀쳐내기만, 그로기 없음)를 적용할지 여부")]
    [SerializeField]
    private bool _parryAffectsNearbyEnemies = true;

    // 경직 면역은 피해 면역이 아니다. 넉백과 그로기는 일반 경직과 별도 효과다.
    [Header("피격 반응")]

    [Tooltip("일반 피격 경직시간 (초)")]
    [SerializeField, Min(0f)]
    private float _hitStaggerDuration = 0.3f;

    [Tooltip("연속 경직 누적 허용시간 (초). 이 값에 도달하면 경직 면역")]
    [SerializeField, Min(0f)]
    private float _maxContinuousStaggerDuration = 1f;

    [Tooltip("연속 경직 한도 도달 후 경직 면역시간 (초)")]
    [SerializeField, Min(0f)]
    private float _staggerImmunityDuration = 0.5f;

    [Tooltip("경직 종료 후 이 시간 안에 다시 경직되면 연속 경직으로 계산 (초)")]
    [SerializeField, Min(0f)]
    private float _staggerChainGracePeriod = 0.1f;

    // 넉백 종류는 DamageInfo.Knockback으로 받는다. 플레이어 공격이 차지 공격·회전 베기일 때 값을 넣어 줘야 한다.
    [Tooltip("차지 공격 피격 시 넉백 거리 (m)")]
    [SerializeField, Min(0f)]
    private float _chargeKnockbackDistance = 0.5f;

    [Tooltip("회전 베기 피격 시 넉백 거리 (m)")]
    [SerializeField, Min(0f)]
    private float _spinKnockbackDistance = 0.5f;

    // 넉백(넉백 공격·패링 밀쳐내기)이 끝난 뒤 이 시간 동안 공격을 시작하지 않는다. 밀려나자마자 바로 반격하지 않게 한다.
    // 그동안 Chase·Surround 상태는 다가가거나 둘러싸기만 하고, 시간이 지나면 평소처럼 공격 차례를 받는다.
    [Tooltip("넉백이 끝난 뒤 공격을 다시 시작하기까지 기다리는 시간 (초). 0이면 바로 공격할 수 있다")]
    [SerializeField, Min(0f)]
    private float _knockbackAttackRecoveryTime = 0.5f;

    // 공격 예고 중 피격 시 공격 취소 여부. 피해는 항상 정상 적용한다.
    [Header("무기별 반응 설정")]

    [Tooltip("한손검에 맞으면 공격 예고를 취소할지 여부")]
    [SerializeField]
    private bool _interruptTelegraphByOneHandSword;

    [Tooltip("쌍검에 맞으면 공격 예고를 취소할지 여부")]
    [SerializeField]
    private bool _interruptTelegraphByDualBlade = true;

    [Header("집단 행동")]

    [Tooltip("공격 차례가 아닌 몬스터의 최소 맴돌기 거리 (m)")]
    [SerializeField, Min(0f)]
    private float _surroundMinDistance = 2f;

    [Tooltip("공격 차례가 아닌 몬스터의 최대 맴돌기 거리 (m)")]
    [SerializeField, Min(0f)]
    private float _surroundMaxDistance = 4f;

    [Tooltip("맴돌 때 이동 속도 (m/s). 기본값은 Walk2 모션 보폭(약 1m/s)에 맞춘 값이다. 크게 바꾸면 발이 미끄러져 보인다")]
    [SerializeField, Min(0f)]
    private float _surroundMoveSpeed = 1f;

    // 기본값은 기획 확정 전 예시 수치다. 0.6(프리팹 기본 스케일)이 절반, 0.5와 0.7이 4분의 1씩 나온다.
    // 체력·공격력·속도는 NormalMonster가 이 배율을 곱해서 돌려준다. 위의 기본 능력치는 0.6 기준 값이다.
    [Header("크기 종류")]

    [Tooltip("풀에서 나올 때마다 가중치에 따라 하나를 골라 스케일과 능력치 배율을 적용한다. 비워 두면 프리팹 스케일과 기본 능력치 그대로 나온다")]
    [SerializeField]
    private NormalMonsterSizeVariant[] _sizeVariants =
    {
        new NormalMonsterSizeVariant(0.5f, 1f, 0.7f, 0.7f, 1.2f),
        new NormalMonsterSizeVariant(0.6f, 2f, 1f, 1f, 1f),
        new NormalMonsterSizeVariant(0.7f, 1f, 1.4f, 1.3f, 0.85f),
    };

    public float MaxHealth => _maxHealth;
    public float MoveSpeed => _moveSpeed;

    // 탐지 거리 밖에서 걸어서 다가갈 때의 속도 (m/s).
    public float WalkSpeed => _moveSpeed * _walkSpeedRatio;
    public float DetectionRange => _detectionRange;
    public float AttackRange => _attackRange;
    public float AttackDamage => _attackDamage;

    public float AttackTelegraphDuration => _attackTelegraphDuration;
    public float AttackRecoveryDuration => _attackRecoveryDuration;
    public float AttackArcAngle => _attackArcAngle;
    public float AttackHitRange => _attackHitRange;

    public bool Parryable => _parryable;
    public float ParryGroggyDuration => _parryGroggyDuration;
    public float ParryPushRadius => _parryPushRadius;
    public float ParryPushDistance => _parryPushDistance;
    public float ParryPushWaveArrivalTime => _parryPushWaveArrivalTime;
    public bool ParryAffectsNearbyEnemies => _parryAffectsNearbyEnemies;

    public float HitStaggerDuration => _hitStaggerDuration;
    public float MaxContinuousStaggerDuration => _maxContinuousStaggerDuration;
    public float StaggerImmunityDuration => _staggerImmunityDuration;
    public float StaggerChainGracePeriod => _staggerChainGracePeriod;
    public float ChargeKnockbackDistance => _chargeKnockbackDistance;
    public float SpinKnockbackDistance => _spinKnockbackDistance;
    public float KnockbackAttackRecoveryTime => _knockbackAttackRecoveryTime;

    public bool InterruptTelegraphByOneHandSword => _interruptTelegraphByOneHandSword;
    public bool InterruptTelegraphByDualBlade => _interruptTelegraphByDualBlade;

    public float SurroundMinDistance => _surroundMinDistance;
    public float SurroundMaxDistance => _surroundMaxDistance;
    public float SurroundMoveSpeed => _surroundMoveSpeed;

    // 크기 종류 표에서 가중치에 따라 하나를 고른다. 표가 비었거나 가중치 합이 0이면 false를 돌려준다.
    public bool TryPickSizeVariant(out NormalMonsterSizeVariant variant)
    {
        variant = default;
        if (_sizeVariants == null)
            return false;

        float totalWeight = 0f;
        for (int i = 0; i < _sizeVariants.Length; i++)
        {
            totalWeight += _sizeVariants[i].Weight;
        }

        if (totalWeight <= 0f)
            return false;

        // 0 ~ 가중치 합 사이에서 뽑은 값이 어느 종류의 구간에 들어가는지 찾는다.
        float pick = Random.Range(0f, totalWeight);
        for (int i = 0; i < _sizeVariants.Length; i++)
        {
            pick -= _sizeVariants[i].Weight;
            if (pick < 0f || i == _sizeVariants.Length - 1)
            {
                variant = _sizeVariants[i];
                return true;
            }
        }

        return false;
    }

    // 넉백 종류에 맞는 넉백 거리(m)를 돌려준다. 밀어내지 않는 공격이면 0이다.
    public float GetKnockbackDistance(KnockbackType knockback)
    {
        switch (knockback)
        {
            case KnockbackType.Charge:
                return _chargeKnockbackDistance;
            case KnockbackType.Spin:
                return _spinKnockbackDistance;
            default:
                return 0f;
        }
    }

    // 공격 예고 중 맞았을 때 공격을 취소해야 하는지 무기 종류로 판단한다.
    public bool ShouldInterruptTelegraph(in DamageInfo damageInfo)
    {
        return damageInfo.IsDualBlade
            ? _interruptTelegraphByDualBlade
            : _interruptTelegraphByOneHandSword;
    }

    private void OnValidate()
    {
        if (_surroundMaxDistance < _surroundMinDistance)
            _surroundMaxDistance = _surroundMinDistance;
    }
}
