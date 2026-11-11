using UnityEngine;

// 일반 몬스터의 애니메이터 제어를 한곳에서 담당한다.
// 체력·이동·공격 같은 기능 컴포넌트는 Animator를 직접 건드리지 않고 이 클래스의 메서드를 호출한다.
// 루트 회전·위치는 바꾸지 않는다. 회전은 NormalMonsterFacing, 위치는 NavMeshAgent가 담당한다.
public class NormalMonsterAnimation : MonoBehaviour
{
    // NormalMonsterAC의 파라미터 이름과 같아야 한다.
    private static readonly int HitHash = Animator.StringToHash("Hit");
    private static readonly int DeathHash = Animator.StringToHash("Death");
    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int TurnHash = Animator.StringToHash("Turn");

    // 디버그 표시용. NormalMonsterAC Base Layer의 상태 이름과 같아야 한다.
    private static readonly string[] DebugStateNames =
    {
        "Locomotion",
        "NormalMonster_Hit",
        "NormalMonster_Death",
    };

    private static readonly int[] DebugStateHashes = CreateStateHashes(DebugStateNames);

    private const string UnknownStateName = "Unknown";
    private const int BaseLayerIndex = 0;

    // Speed·Turn을 목표값까지 부드럽게 바꾸는 기본 시간(초).
    private const float DefaultDampTime = 0.15f;

    // 모델 자식 오브젝트(Demon)에 있는 Animator. 비워 두면 자식에서 찾는다.
    [SerializeField] private Animator _animator;

    // 디버그·테스트 표시용 현재 파라미터 값.
    public float CurrentSpeed => _animator.GetFloat(SpeedHash);
    public float CurrentTurn => _animator.GetFloat(TurnHash);

    // 디버그·테스트 표시용 Base Layer 현재 상태 이름. 전환 중이면 다음 상태 이름을 돌려준다.
    public string CurrentStateName
    {
        get
        {
            AnimatorStateInfo stateInfo = _animator.IsInTransition(BaseLayerIndex)
                ? _animator.GetNextAnimatorStateInfo(BaseLayerIndex)
                : _animator.GetCurrentAnimatorStateInfo(BaseLayerIndex);

            for (int i = 0; i < DebugStateHashes.Length; i++)
            {
                if (stateInfo.shortNameHash == DebugStateHashes[i])
                    return DebugStateNames[i];
            }

            return UnknownStateName;
        }
    }

    private void Awake()
    {
        if (_animator == null)
        {
            _animator = GetComponentInChildren<Animator>();
        }
    }

    // 피격 애니메이션을 재생한다.
    public void PlayHit()
    {
        _animator.SetTrigger(HitHash);
    }

    public void PlayDeath()
    {
        _animator.SetTrigger(DeathHash);
    }

    // 이동 속도를 Locomotion 블렌드에 반영한다. 0 = Idle, 0.5 = Walk, 1 = Run.
    // damp가 프레임마다 쌓이며 동작하므로 이동을 담당하는 쪽이 매 프레임 호출한다. dampTime이 0이면 바로 바꾼다.
    public void SetSpeed(float speed01, float dampTime = DefaultDampTime)
    {
        SetFloat(SpeedHash, Mathf.Clamp01(speed01), dampTime);
    }

    // 회전 정도를 Locomotion 블렌드에 반영한다. -1 = 왼쪽, 0 = 회전 없음, +1 = 오른쪽.
    // 실제 회전은 하지 않고 Turn 클립(제자리 발구름)만 섞는다. NormalMonsterFacing이 매 프레임 호출한다.
    public void SetTurn(float turn, float dampTime = DefaultDampTime)
    {
        SetFloat(TurnHash, Mathf.Clamp(turn, -1f, 1f), dampTime);
    }

    private void SetFloat(int parameterHash, float value, float dampTime)
    {
        if (dampTime <= 0f)
        {
            _animator.SetFloat(parameterHash, value);
            return;
        }

        _animator.SetFloat(parameterHash, value, dampTime, Time.deltaTime);
    }

    private static int[] CreateStateHashes(string[] stateNames)
    {
        int[] hashes = new int[stateNames.Length];
        for (int i = 0; i < stateNames.Length; i++)
        {
            hashes[i] = Animator.StringToHash(stateNames[i]);
        }

        return hashes;
    }
}
