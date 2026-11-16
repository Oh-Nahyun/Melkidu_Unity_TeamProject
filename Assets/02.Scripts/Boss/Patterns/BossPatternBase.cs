using System.Collections;
using UnityEngine;

public abstract class BossPatternBase : MonoBehaviour
{
    [Header("패턴 설정 데이터")]
    [SerializeField] private BossPatternDataSO _patternData;

    /// <summary>
    /// 보스 패턴 설정값
    /// </summary>
    public BossPatternDataSO PatternData => _patternData;

    /// <summary>
    /// 보스 패턴 실행 중 여부
    /// </summary>
    public bool IsRunning { get; private set; }

    /// <summary>
    /// 보스 이동 클래스
    /// </summary>
    protected BossMove BossMove { get; private set; }

    /// <summary>
    /// 보스 애니메이터
    /// </summary>
    protected Animator Animator { get; private set; }

    protected virtual void Awake()
    {
        BossMove = GetComponentInParent<BossMove>();
        Animator = GetComponentInParent<Animator>();
    }

    public virtual bool IsConditional => false;

    public virtual bool IsTriggerConditionMet()
    {
        return false;
    }

    public virtual void ResetTriggerCondition()
    {
    }

    public IEnumerator Execute()
    {
        IsRunning = true;

        yield return RunPattern();

        IsRunning = false;
        CleanUp();
    }

    public void Cancel()
    {
        if (!IsRunning) return;

        IsRunning = false;
        CleanUp();
    }

    protected abstract IEnumerator RunPattern();

    protected virtual void CleanUp()
    {
        // TODO : 패턴으로 인해 바뀐 부분 되돌리기
    }
}