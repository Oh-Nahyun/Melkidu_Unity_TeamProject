using UnityEngine;

// 일반 몬스터의 애니메이터 제어를 한곳에서 담당한다.
// 체력·이동·공격 같은 기능 컴포넌트는 Animator를 직접 건드리지 않고 이 클래스의 메서드를 호출한다.
// 루트 회전·위치는 바꾸지 않는다. 회전은 NormalMonsterFacing, 위치는 NavMeshAgent가 담당한다.
public class NormalMonsterAnimation : MonoBehaviour
{
    // NormalMonsterAC의 파라미터 이름과 같아야 한다.
    private static readonly int HitHash = Animator.StringToHash("Hit");
    private static readonly int DeathHash = Animator.StringToHash("Death");
    private static readonly int KnockbackHash = Animator.StringToHash("Knockback");
    private static readonly int AttackHash = Animator.StringToHash("Attack");
    private static readonly int ParryHash = Animator.StringToHash("Parry");
    private static readonly int GroggyHash = Animator.StringToHash("Groggy");
    private static readonly int SurroundHash = Animator.StringToHash("Surround");
    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int TurnHash = Animator.StringToHash("Turn");

    // NormalMonsterAC Base Layer의 상태 이름과 같아야 한다.
    private const string LocomotionStateName = "Locomotion";
    private const string HitStateName = "NormalMonster_Hit";
    private const string KnockbackStateName = "NormalMonster_Knockback";
    private const string AttackStateName = "NormalMonster_Punch2";
    private const string ParriedStateName = "NormalMonster_Punch2_Reverse";
    private const string GroggyStateName = "NormalMonster_Idle3";
    private const string SurroundStateName = "NormalMonster_Walk2";

    // 소환 모션은 두 상태가 이어진다. 땅에서 올라오고(Come-out1) → 팔을 들었다 내린 뒤(Come-out2) → Locomotion.
    private const string SpawnRiseStateName = "NormalMonster_Come-out1";
    private const string SpawnSettleStateName = "NormalMonster_Come-out2";

    private static readonly int LocomotionStateHash = Animator.StringToHash(LocomotionStateName);
    private static readonly int HitStateHash = Animator.StringToHash(HitStateName);
    private static readonly int KnockbackStateHash = Animator.StringToHash(KnockbackStateName);
    private static readonly int AttackStateHash = Animator.StringToHash(AttackStateName);
    private static readonly int SpawnRiseStateHash = Animator.StringToHash(SpawnRiseStateName);
    private static readonly int SpawnSettleStateHash = Animator.StringToHash(SpawnSettleStateName);

    // Hit·Knockback 전환이 없는 상태. 이 상태에서 트리거를 걸면 남아 있다가 상태가 끝난 뒤 늦게 재생된다.
    // 공격(Punch2)은 Hit·Knockback 전환이 있어서 넣지 않는다.
    private static readonly int[] ReactionLockedStateHashes =
    {
        Animator.StringToHash(ParriedStateName),
        Animator.StringToHash(GroggyStateName),
        SpawnRiseStateHash,
        SpawnSettleStateHash,
    };

    // 디버그 표시용. NormalMonsterAC Base Layer의 상태 이름과 같아야 한다.
    private static readonly string[] DebugStateNames =
    {
        LocomotionStateName,
        HitStateName,
        "NormalMonster_Death",
        KnockbackStateName,
        AttackStateName,
        ParriedStateName,
        GroggyStateName,
        SurroundStateName,
        SpawnRiseStateName,
        SpawnSettleStateName,
    };

    private static readonly int[] DebugStateHashes = CreateStateHashes(DebugStateNames);

    private const string UnknownStateName = "Unknown";
    private const int BaseLayerIndex = 0;

    // Speed·Turn을 목표값까지 부드럽게 바꾸는 기본 시간(초).
    private const float DefaultDampTime = 0.15f;

    // 경직이 끝나 피격 모션에서 Locomotion으로 돌아갈 때 섞는 시간(초).
    private const float HitRecoveryBlendTime = 0.15f;

    // 모델 자식 오브젝트(Demon)에 있는 Animator. 비워 두면 자식에서 찾는다.
    [SerializeField] private Animator _animator;

    // 디버그·테스트 표시용 현재 파라미터 값.
    public float CurrentSpeed => _animator.GetFloat(SpeedHash);
    public float CurrentTurn => _animator.GetFloat(TurnHash);

    // 넉백 모션이 진행 중이면 true. 넉백을 요청했거나(트리거 대기 중), 넉백 상태이거나, 넉백 상태로 전환 중일 때다.
    // AI의 Knockback 상태가 넉백이 끝났는지 판단하는 데 쓴다. PlayKnockback이 무시된 경우에는 처음부터 false다.
    public bool IsKnockbackPlaying => _animator.GetBool(KnockbackHash) || IsInOrEnteringState(KnockbackStateHash);

    // 지금 공격 모션을 시작할 수 있으면 true. Locomotion에 완전히 들어와 있고, 처리되지 않은 행동 트리거가 없을 때다.
    // 다른 모션에서 Locomotion으로 돌아오는 전환 중에는 false다.
    public bool CanPlayAttack => IsOnlyInState(LocomotionStateHash) && !HasPendingActionTrigger();

    // 공격 모션이 진행 중이면 true. 공격을 요청했거나(트리거 대기 중), Punch2 상태이거나, Punch2로 전환 중일 때다.
    // Punch2에서 Locomotion으로 다 넘어가거나 다른 모션(피격·패링 반응·사망)에 끊기면 false가 된다.
    public bool IsAttackPlaying => _animator.GetBool(AttackHash) || IsInOrEnteringState(AttackStateHash);

    // 소환 모션이 진행 중이면 true. 두 소환 상태 중 하나에 있거나 그 상태로 전환 중일 때다.
    // 마지막 소환 상태에서 Locomotion으로 다 넘어가면 false가 된다. AI의 Spawn 상태가 소환이 끝났는지 판단하는 데 쓴다.
    public bool IsSpawnPlaying => IsInOrEnteringState(SpawnRiseStateHash) || IsInOrEnteringState(SpawnSettleStateHash);

    // 디버그·테스트 표시용 Base Layer 현재 상태 이름. 전환 중이면 다음 상태 이름을 돌려준다.
    // Animator가 아직 준비되지 않았으면(재생 첫 프레임, 몬스터가 꺼져 풀에 있을 때) 알 수 없음으로 돌려준다.
    // 그 상태에서 상태 정보를 읽으면 "Animator is not playing an AnimatorController" 경고가 매 프레임 쌓인다.
    public string CurrentStateName
    {
        get
        {
            if (_animator == null || !_animator.isInitialized)
                return UnknownStateName;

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

    // 소환 모션을 처음부터 재생한다. 끝나면 애니메이터가 스스로 Locomotion으로 돌아간다.
    // 트리거 대신 바로 재생하고 곧바로 한 번 평가한다. 그래야 켜진 첫 프레임부터 땅속 포즈로 보이고,
    // 서 있는 포즈가 한 프레임 보였다가 사라지는 일이 없다. IsSpawnPlaying도 호출 직후부터 true다.
    public void PlaySpawn()
    {
        _animator.Play(SpawnRiseStateHash, BaseLayerIndex, 0f);
        _animator.Update(0f);
    }

    // 피격 애니메이션을 재생한다. 공격(Punch2) 중이면 공격 모션을 끊고 재생한다.
    // 넉백·패링 반응·그로기·소환 중에는 걸지 않는다. 이 상태들에는 Hit 전환이 없어서
    // 트리거가 남아 있다가 상태가 끝난 직후 피격 모션이 재생되기 때문이다. 피해 처리는 호출하는 쪽에서 그대로 한다.
    public void PlayHit()
    {
        if (IsKnockbackPlaying || IsReactionLocked())
            return;

        // 아직 시작하지 못한 공격이 피격 모션 뒤에 뒤늦게 나가지 않게 지운다.
        _animator.ResetTrigger(AttackHash);
        _animator.SetTrigger(HitHash);
    }

    // 경직이 끝났을 때 피격 모션을 끊고 Locomotion으로 돌아간다.
    // 피격 클립은 기획 경직 시간(0.3초)보다 훨씬 길어서, 그대로 두면 다시 움직이는 동안에도 피격 모션이 이어진다.
    // 피격 모션 중이 아니면 아무것도 하지 않는다.
    public void StopHit()
    {
        _animator.ResetTrigger(HitHash);
        if (!IsInOrEnteringState(HitStateHash))
            return;

        _animator.CrossFadeInFixedTime(LocomotionStateHash, HitRecoveryBlendTime, BaseLayerIndex);
    }

    public void PlayDeath()
    {
        _animator.SetTrigger(DeathHash);
    }

    // 넉백 애니메이션을 재생한다. 제자리 모션이므로 뒤로 밀리는 이동은 호출하는 쪽이 처리한다.
    // 넉백 중에 다시 호출하면 처음부터 재생한다. 공격(Punch2) 중이면 공격 모션을 끊고 재생한다.
    // 패링 반응·그로기·소환 중에는 PlayHit과 같은 이유로 걸지 않는다.
    public void PlayKnockback()
    {
        if (IsReactionLocked())
            return;

        // 같은 프레임에 먼저 걸린 Hit·Attack 트리거가 넉백 뒤에 재생되지 않게 지운다.
        _animator.ResetTrigger(HitHash);
        _animator.ResetTrigger(AttackHash);
        _animator.SetTrigger(KnockbackHash);
    }

    // 공격(Punch2) 애니메이션을 재생한다. Locomotion에서만 시작하며, 시작하지 못하면 false를 돌려준다.
    // 판정 구간(패링 가능 구간)은 Punch2 애니메이션 이벤트가 NormalMonsterAttack에 알린다.
    public bool PlayAttack()
    {
        if (!CanPlayAttack)
            return false;

        _animator.SetTrigger(AttackHash);
        return true;
    }

    // 요청만 하고 아직 시작하지 못한 공격을 취소한다. 공격이 끊긴 뒤에 공격 모션이 뒤늦게 나가지 않게 한다.
    // 이미 재생 중인 공격 모션은 멈추지 않는다. 그 모션은 피격·패링 반응·사망 모션이 끊는다.
    public void CancelAttack()
    {
        _animator.ResetTrigger(AttackHash);
    }

    // 패링당한 애니메이션을 재생한다.
    // Base Layer는 Punch2를 이벤트 지점부터 역재생하고, 동시에 Parry Layer가 넉백으로 크로스페이드한다.
    // Punch2 중에만 Base Layer가 반응한다. 역재생 뒤 상태는 SetGroggy로 넣은 값에 따라 정해진다.
    public void PlayParried()
    {
        // 같은 프레임에 먼저 걸린 Hit 트리거가 패링 뒤에 재생되지 않게 지운다.
        _animator.ResetTrigger(HitHash);
        _animator.SetTrigger(ParryHash);
    }

    // 그로기 여부를 반영한다. true인 동안 역재생이 끝나면 Idle3을 반복하고, false가 되면 Locomotion으로 돌아간다.
    // ParryStack.GroggyChanged를 받는 쪽이 호출한다.
    // 역재생이 끝나는 순간의 값으로 Idle3·Locomotion이 갈리므로 PlayParried와 같은 프레임에 넣는다.
    public void SetGroggy(bool isGroggy)
    {
        _animator.SetBool(GroggyHash, isGroggy);
    }

    // 맴돌기 걷기 모션(Walk2)을 켜고 끈다. true인 동안 Locomotion 대신 Walk2를 반복하고, false면 Locomotion으로 돌아간다.
    // Walk2에서도 피격·넉백·사망 모션으로 바로 넘어간다. 공격은 Locomotion으로 돌아온 뒤에만 시작한다.
    // AI의 Surround 상태가 들어갈 때 true, 나갈 때 false로 넣는다.
    public void SetSurround(bool isSurrounding)
    {
        _animator.SetBool(SurroundHash, isSurrounding);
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

    // 패링 반응·그로기를 요청했거나, 그 상태(소환 포함)이거나, 그 상태로 전환 중이면 true.
    private bool IsReactionLocked()
    {
        if (_animator.GetBool(ParryHash) || _animator.GetBool(GroggyHash))
            return true;

        for (int i = 0; i < ReactionLockedStateHashes.Length; i++)
        {
            if (IsInOrEnteringState(ReactionLockedStateHashes[i]))
                return true;
        }

        return false;
    }

    // Base Layer에서 아직 처리되지 않은 행동 트리거가 있으면 true.
    private bool HasPendingActionTrigger()
    {
        return _animator.GetBool(AttackHash)
            || _animator.GetBool(HitHash)
            || _animator.GetBool(KnockbackHash)
            || _animator.GetBool(DeathHash);
    }

    // 현재 상태가 stateHash이거나 stateHash로 전환 중이면 true.
    private bool IsInOrEnteringState(int stateHash)
    {
        if (_animator.GetCurrentAnimatorStateInfo(BaseLayerIndex).shortNameHash == stateHash)
            return true;

        return _animator.IsInTransition(BaseLayerIndex)
            && _animator.GetNextAnimatorStateInfo(BaseLayerIndex).shortNameHash == stateHash;
    }

    // 전환 중이 아니고 현재 상태가 stateHash이면 true.
    private bool IsOnlyInState(int stateHash)
    {
        return !_animator.IsInTransition(BaseLayerIndex)
            && _animator.GetCurrentAnimatorStateInfo(BaseLayerIndex).shortNameHash == stateHash;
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
