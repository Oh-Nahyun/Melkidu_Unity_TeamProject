using UnityEngine;

// 일반 몬스터의 체력과 크기 종류를 관리한다.
// 풀에서 나올 때마다 NormalMonsterStat의 크기 종류 표에서 하나를 골라 스케일을 바꾸고,
// 그 크기에 맞춘 체력·공격력·속도·공격 거리를 다른 컴포넌트에 돌려준다.
// 다른 컴포넌트가 OnEnable에서 이 값을 읽으므로 이 컴포넌트의 OnEnable이 먼저 실행되게 한다.
[DefaultExecutionOrder(ExecutionOrder)]
public class NormalMonster : MonoBehaviour
{
    // 같은 오브젝트의 이동·공격 컴포넌트보다 먼저 크기를 정하기 위한 실행 순서.
    private const int ExecutionOrder = -100;

    [SerializeField] private NormalMonsterStat _stat;

    private float _health;

    // 프리팹에 설정된 루트 스케일. 기본 능력치와 공격 거리는 이 스케일 기준 값이다.
    private Vector3 _baseScale;

    // 이번에 나온 크기의 배율. 크기 종류가 없으면 1이다.
    private float _healthMultiplier = 1f;
    private float _damageMultiplier = 1f;
    private float _speedMultiplier = 1f;

    // 기준 스케일 대비 이번 크기의 비율. 공격 거리에 곱한다.
    private float _sizeRatio = 1f;

    // 살아 있을 때의 레이어(프리팹 값, Enemy). 죽으면 Corpse로 바꿨다가 풀에서 다시 꺼낼 때 되돌린다.
    private int _aliveLayer;

    // 같은 몬스터의 이동·AI 컴포넌트가 기획 수치를 읽는 데 쓴다.
    // 크기에 따라 달라지는 값(체력·공격력·속도·공격 거리)은 Stat 대신 아래 프로퍼티로 읽는다.
    public NormalMonsterStat Stat => _stat;

    public float Health => _health;
    public bool IsDead => _health <= 0f;

    public float MaxHealth => _stat.MaxHealth * _healthMultiplier;
    public float AttackDamage => _stat.AttackDamage * _damageMultiplier;

    // 달려서 쫓을 때와 걸어서 다가갈 때의 속도(m/s).
    public float MoveSpeed => _stat.MoveSpeed * _speedMultiplier;
    public float WalkSpeed => _stat.WalkSpeed * _speedMultiplier;

    // 공격을 시작하는 거리와 판정 거리(m). 몸 크기에 비례한다.
    public float AttackRange => _stat.AttackRange * _sizeRatio;
    public float AttackHitRange => _stat.AttackHitRange * _sizeRatio;

    // 기준 스케일 대비 이번 크기의 비율. 몸 높이처럼 크기에 비례해야 하는 값에 곱한다.
    public float SizeRatio => _sizeRatio;

    private void Awake()
    {
        _baseScale = transform.localScale;
        _aliveLayer = gameObject.layer;
    }

    // 풀에서 다시 꺼낼 때마다 켜지므로, 처음 생성할 때뿐 아니라 재사용할 때도 크기를 다시 뽑고 체력을 채운다.
    // MonsterPool은 위치·회전과 활성화만 하고 몬스터 내부 상태는 건드리지 않는다.
    // 이전 생애에 죽어 Corpse 레이어가 된 채 돌아왔어도 다시 맞고 부딪히도록 원래 레이어로 되돌린다.
    private void OnEnable()
    {
        ApplyRandomSize();
        _health = MaxHealth;
        gameObject.layer = _aliveLayer;
    }

    // 피해량만큼 체력을 줄인다. 체력은 0 아래로 내려가지 않는다.
    // 체력이 0이 되는 순간 Corpse 레이어로 바꿔, 사망 모션·디졸브 동안 플레이어·다른 몬스터·공격 판정과 부딪히지 않게 한다.
    // Corpse 레이어는 바닥·지형하고만 부딪힌다(보스·엘리트와 같은 방식).
    public void DecreaseHealth(float amount)
    {
        if (IsDead)
            return;

        _health = Mathf.Max(0f, _health - amount);
        if (IsDead)
        {
            gameObject.layer = Layers.Corpse;
        }
    }

    // 크기 종류 표에서 하나를 골라 스케일과 배율을 정한다. 표가 비어 있으면 프리팹 스케일과 기본 능력치로 되돌린다.
    private void ApplyRandomSize()
    {
        if (!_stat.TryPickSizeVariant(out NormalMonsterSizeVariant variant) || _baseScale.x <= 0f)
        {
            transform.localScale = _baseScale;
            _healthMultiplier = 1f;
            _damageMultiplier = 1f;
            _speedMultiplier = 1f;
            _sizeRatio = 1f;
            return;
        }

        // 프리팹 스케일이 균일하다고 보고 x축으로 비율을 구한다.
        _sizeRatio = variant.Scale / _baseScale.x;
        transform.localScale = _baseScale * _sizeRatio;
        _healthMultiplier = variant.HealthMultiplier;
        _damageMultiplier = variant.DamageMultiplier;
        _speedMultiplier = variant.SpeedMultiplier;
    }
}
