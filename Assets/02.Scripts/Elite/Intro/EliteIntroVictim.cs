using UnityEngine;
using UnityEngine.AI;

// 등장 연출 동안 잡몹 한 마리를 붙잡아 연출이 직접 움직이게 하는 어댑터. (프로토타입)
// 잡몹 코드는 고치지 않고 AI·이동·회전·공격 컴포넌트를 잠시 꺼서 도망을 흉내 낸다.
// 잡몹 담당이 도망 상태(Flee)와 연출용 사망 API를 만들어 주면 이 클래스 안쪽만 그 API로 바꾼다.
public class EliteIntroVictim
{
    // NormalMonsterAC Base Layer의 상태·파라미터 이름. NormalMonsterAnimation의 상수와 같아야 한다.
    private static readonly int LocomotionStateHash = Animator.StringToHash("Locomotion");
    private static readonly int DeathStateHash = Animator.StringToHash("NormalMonster_Death");
    private static readonly int DeathTriggerHash = Animator.StringToHash("Death");
    private const int BaseLayerIndex = 0;

    // 사망 모션(NormalMonster_Death 상태 = NormalMonster_Death3 클립, 4.58초)에서 완전히 쓰러져 누운 시점(초). 약 2.1초부터 누워 있다.
    // 밟히면 넘어지는 과정을 건너뛰고 이 자세에서 시작한다. 사망 클립을 바꾸면 이 값도 다시 맞춘다.
    // 클립의 디졸브 이벤트(2.9초)보다 앞이라 이벤트가 한 번 더 와도 디졸브는 한 번만 돈다.
    private const float CrushedPoseTime = 2.3f;

    // 붙잡을 때 하던 동작(공격·피격 등)에서 이동 상태로 넘어가는 시간(초)
    private const float LocomotionBlendTime = 0.15f;

    // NormalMonsterAnimation.SetSpeed 값. 1이면 달리기, 0이면 멈춤
    private const float RunSpeed01 = 1f;
    private const float StopSpeed01 = 0f;

    private readonly NormalMonster _monster;
    private readonly NormalMonsterAI _ai;
    private readonly NormalMonsterMove _move;
    private readonly NormalMonsterFacing _facing;
    private readonly NormalMonsterAttack _attack;
    private readonly NormalMonsterAnimation _animation;
    private readonly NavMeshAgent _agent;
    private readonly Animator _animator;
    private readonly EnemyDissolve _dissolve;

    private bool _isRunning;

    // 붙잡은 뒤 아직 놓아주지 않았으면 true
    private bool _isCaptured;

    public EliteIntroVictim(NormalMonster monster)
    {
        _monster = monster;
        _ai = monster.GetComponent<NormalMonsterAI>();
        _move = monster.GetComponent<NormalMonsterMove>();
        _facing = monster.GetComponent<NormalMonsterFacing>();
        _attack = monster.GetComponent<NormalMonsterAttack>();
        _animation = monster.GetComponent<NormalMonsterAnimation>();
        _agent = monster.GetComponent<NavMeshAgent>();
        _animator = monster.GetComponentInChildren<Animator>();
        _dissolve = monster.GetComponentInChildren<EnemyDissolve>();
    }

    public Transform Body => _monster.transform;

    // 연출이 아직 움직여야 하는 잡몹이면 true. 이미 죽었거나 풀로 돌아갔으면 false다.
    public bool IsCaptured => _isCaptured && _monster != null && _monster.gameObject.activeInHierarchy;

    // AI를 멈추고 연출이 위치를 정하게 한다. 위치는 EliteIntroRig가 매 프레임 넣는다.
    public void Capture()
    {
        if (_isCaptured || _monster == null || _monster.IsDead)
            return;

        _isCaptured = true;

        // AI를 먼저 끈다. 상태 Exit에서 이동·공격 컴포넌트를 부를 수 있으므로 그 컴포넌트들은 아직 켜 둔다.
        _ai.enabled = false;
        _attack.enabled = false;
        _move.enabled = false;
        _facing.enabled = false;
        _agent.updatePosition = false;

        _animator.CrossFadeInFixedTime(LocomotionStateHash, LocomotionBlendTime);
        _animation.SetSpeed(StopSpeed01, 0f);
    }

    public void SetRunning(bool isRunning)
    {
        _isRunning = isRunning;
    }

    // 달리기 블렌드를 부드럽게 맞춘다. 이동 컴포넌트가 꺼져 있으니 대신 넣어 준다.
    public void Tick()
    {
        if (!IsCaptured)
            return;

        _animation.SetSpeed(_isRunning ? RunSpeed01 : StopSpeed01);
    }

    // 밟혀 죽는다. 컴포넌트를 되돌린 뒤 기존 사망 흐름(Dead 상태 → 디졸브 → 풀 반환)을 탄다.
    // 켜자마자 AI는 소환 상태를 예약하므로 피해(TakeDamage)는 무시된다. 그래서 체력을 직접 비우고 Dead로 보낸다.
    // 사망 모션은 처음부터 재생하지 않고 이미 쓰러진 자세로 건너뛰며, 디졸브도 이벤트를 기다리지 않고 바로 시작한다.
    // flattenScale(0~1)만큼 몸을 위아래로 눌러 납작하게 보이게 한다. 1이면 누르지 않는다.
    // 풀에서 다시 꺼내면 NormalMonster.OnEnable이 크기를 다시 정하므로 눌린 크기는 남지 않는다.
    // flipLift가 0 이상이면 모델을 뒤집어 엎드리게 하고 그만큼(m, 누르기 전 크기 기준) 올린다. 음수면 뒤집지 않는다.
    public void Crush(float flattenScale, float flipLift)
    {
        if (!IsCaptured)
            return;

        Release();
        _monster.DecreaseHealth(_monster.MaxHealth);
        _ai.ChangeState(NormalMonsterStateType.Dead);

        // Dead 상태가 건 Death 트리거가 남아 있으면 사망 모션이 처음부터 다시 시작되므로 지운다.
        _animator.ResetTrigger(DeathTriggerHash);
        _animator.PlayInFixedTime(DeathStateHash, BaseLayerIndex, CrushedPoseTime);

        Vector3 scale = Body.localScale;
        scale.y *= Mathf.Clamp01(flattenScale);
        Body.localScale = scale;

        if (flipLift >= 0f && _animator != null && _animator.transform != Body)
        {
            EliteIntroCrushedFlip.Apply(_animator.transform, flipLift);
        }

        if (_dissolve != null)
        {
            _dissolve.PlayDeathDissolve();
        }
    }

    // 밟혀 쓰러진 몸을 연출 구도에 맞는 자리로 옮긴다. 컷이 바뀌는 순간에만 부른다.
    // 놓아준 뒤에는 NavMeshAgent가 위치를 정하므로 Transform이 아니라 Warp로 옮긴다. 죽은 잡몹은 바라보기 회전을 하지 않는다.
    public void PlaceCrushed(Vector3 position, Quaternion rotation)
    {
        if (_isCaptured || _monster == null || !_monster.gameObject.activeInHierarchy || !_monster.IsDead)
            return;

        _agent.Warp(EliteIntroRig.GetNearestNavMeshPoint(position));
        Body.rotation = rotation;
    }

    private void Release()
    {
        _isCaptured = false;

        _agent.Warp(EliteIntroRig.GetNearestNavMeshPoint(Body.position));
        _agent.updatePosition = true;
        _facing.enabled = true;
        _move.enabled = true;
        _attack.enabled = true;
        _ai.enabled = true;
    }
}
