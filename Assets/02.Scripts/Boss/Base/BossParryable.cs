using UnityEngine;

// 보스 근접 공격의 패링 처리. 근접 공격을 패링하면 패링 누적이 오르고, 다 차면 그로기에 들어간다.
// 패링으로 공격 모션을 끊지 않는다. 공격은 그로기에 들어갈 때만 끊긴다 (BossController 가 그로기 상태에서 패턴을 취소).
// 원거리 공격(검기·던진 검)은 투사체 쪽에서 따로 패링을 받고 누적은 오르지 않는다.
[RequireComponent(typeof(ParryStack))]
[RequireComponent(typeof(BossHealth))]
public class BossParryable : MonoBehaviour, IParryable
{
    /// <summary>
    /// 패링 누적 및 그로기 관리 컴포넌트
    /// </summary>
    private ParryStack _parryStack;

    /// <summary>
    /// 사망 여부 확인용 보스 체력 클래스
    /// </summary>
    private BossHealth _bossHealth;

    /// <summary>
    /// 지금 나가는 공격이 패링 가능한 구간인지 확인용 변수
    /// </summary>
    private bool _isParryableAttackActive;

    /// <summary>
    /// 지금 패링 창이 열린 공격이 대시 무적으로 피할 수 없는 강 공격인지
    /// </summary>
    private bool _isHeavyAttack;

    public bool IsParryableAttackActive => _isParryableAttackActive;

    public bool IsHeavyAttackActive => _isParryableAttackActive && _isHeavyAttack;

    private void Awake()
    {
        _parryStack = GetComponent<ParryStack>();
        _bossHealth = GetComponent<BossHealth>();
    }

    private void OnDisable()
    {
        CloseParryWindow();
    }

    public void OpenParryWindow(bool isHeavyAttack = false)
    {
        if (_bossHealth.IsDead) return;

        _isParryableAttackActive = true;
        _isHeavyAttack = isHeavyAttack;
    }

    public void CloseParryWindow()
    {
        _isParryableAttackActive = false;
        _isHeavyAttack = false;
    }

    public ParryResult OnParried(in ParryContext context)
    {
        if (_bossHealth.IsDead || !_isParryableAttackActive) return ParryResult.Blocked;

        CloseParryWindow();

        return _parryStack.Add();
    }
}
