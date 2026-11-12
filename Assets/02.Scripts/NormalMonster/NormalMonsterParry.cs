using UnityEngine;

// 일반 몬스터가 패링당했을 때의 결과를 정한다. 패링 성공 판정은 플레이어가 하고 OnParried를 호출한다.
// 패링 가능 구간은 공격 애니메이션 이벤트가 NormalMonsterAnimationEventRelay를 거쳐 열고 닫는다.
// 누적·그로기 시간은 ParryStack이 관리하고, 그로기 진입·해제는 NormalMonsterAnimation.SetGroggy로 넘긴다.
// TODO: 지금은 Punch2 전체를 패링 가능 공격(빨간 예고)으로 취급한다. 예고 색 구분이 생기면 공격마다 정한다.
[RequireComponent(typeof(NormalMonster))]
[RequireComponent(typeof(NormalMonsterAnimation))]
[RequireComponent(typeof(ParryStack))]
public class NormalMonsterParry : MonoBehaviour, IParryable
{
    private NormalMonster _monster;
    private NormalMonsterAnimation _animation;
    private ParryStack _parryStack;

    // 공격 애니메이션 이벤트로 열리고 닫히는 패링 가능 구간.
    private bool _isParryWindowOpen;

    public bool IsParryableAttackActive => _isParryWindowOpen && !_monster.IsDead;

    private void Awake()
    {
        _monster = GetComponent<NormalMonster>();
        _animation = GetComponent<NormalMonsterAnimation>();
        _parryStack = GetComponent<ParryStack>();
    }

    // 풀에서 다시 꺼낼 때도 구간이 닫힌 상태로 시작한다.
    private void OnEnable()
    {
        _isParryWindowOpen = false;
        _parryStack.GroggyChanged += OnGroggyChanged;
    }

    private void OnDisable()
    {
        _isParryWindowOpen = false;
        _parryStack.GroggyChanged -= OnGroggyChanged;
    }

    // 공격 애니메이션 이벤트에서 호출한다. 패링 가능 구간을 연다.
    public void OpenParryWindow()
    {
        _isParryWindowOpen = true;
    }

    // 공격 애니메이션 이벤트에서 호출한다. 패링 가능 구간을 닫는다.
    public void CloseParryWindow()
    {
        _isParryWindowOpen = false;
    }

    public ParryResult OnParried(in ParryContext context)
    {
        if (!IsParryableAttackActive)
            return ParryResult.Blocked;

        // 같은 공격이 두 번 패링되지 않게 구간을 먼저 닫는다.
        _isParryWindowOpen = false;

        // 그로기에 들어가면 Add 안에서 GroggyChanged가 먼저 호출되어, Groggy 파라미터가 같은 프레임에 켜진다.
        ParryResult result = _parryStack.Add();
        if (result != ParryResult.Blocked)
        {
            _animation.PlayParried();
        }

        return result;
    }

    private void OnGroggyChanged(bool isGroggy)
    {
        _animation.SetGroggy(isGroggy);
    }
}
