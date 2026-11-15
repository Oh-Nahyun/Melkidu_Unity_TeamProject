using UnityEngine;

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

    public bool IsParryableAttackActive => _isParryableAttackActive;

    private void Awake()
    {
        _parryStack = GetComponent<ParryStack>();
        _bossHealth = GetComponent<BossHealth>();
    }

    private void OnDisable()
    {
        CloseParryWindow();
    }
    public void OpenParryWindow()
    {
        if (_bossHealth.IsDead) return;

        _isParryableAttackActive = true;
    }
    public void CloseParryWindow()
    {
        _isParryableAttackActive = false;
    }

    public ParryResult OnParried(in ParryContext context)
    {
        if (_bossHealth.IsDead || !_isParryableAttackActive) return ParryResult.Blocked;

        CloseParryWindow();
        
        return _parryStack.Add();
    }
}
