using UnityEngine;
using UnityEngine.UI;

// 오른쪽 아래 쌍검 게이지.
// 충전량과 쌍검 남은 시간을 칼날 채움으로 보여 주고, 상태(충전 / 가득 / 쌍검 / 쌍검 끝무렵)는 Animator에 넘긴다.
// 빛남·번쩍임·깜빡임은 애니메이션 클립이 담당한다.
public class UI_DualBladeGauge : MonoBehaviour
{
    private static readonly int IsFullHash = Animator.StringToHash("IsFull");
    private static readonly int IsDualHash = Animator.StringToHash("IsDual");
    private static readonly int IsLowHash = Animator.StringToHash("IsLow");

    [Tooltip("한손검(왼쪽 칼) 충전 채움")]
    [SerializeField]
    private Image _chargeFill;

    [Tooltip("쌍검 중 두 칼의 채움(남은 시간)")]
    [SerializeField]
    private Image[] _dualFills;

    [SerializeField]
    private Animator _animator;

    [Tooltip("쌍검 남은 시간이 이 비율보다 적으면 깜빡인다")]
    [SerializeField]
    private float _lowThreshold = 0.15f;

    private bool _isDual;

    public bool IsDual => _isDual;

    // 한손검 충전량(0~1). 1이 되면 Tab 키캡이 빛난다.
    public void SetCharge(float normalized)
    {
        float value = Mathf.Clamp01(normalized);
        if (_chargeFill != null)
            _chargeFill.fillAmount = value;

        if (_animator != null && !_isDual)
            _animator.SetBool(IsFullHash, value >= 1f);
    }

    // 쌍검으로 전환한다.
    public void EnterDual()
    {
        _isDual = true;
        SetDualRemaining(1f);
        if (_animator != null)
            _animator.SetBool(IsDualHash, true);
    }

    // 쌍검 남은 시간(0~1).
    public void SetDualRemaining(float normalized)
    {
        float value = Mathf.Clamp01(normalized);
        if (_dualFills != null)
        {
            foreach (Image fill in _dualFills)
            {
                if (fill != null)
                    fill.fillAmount = value;
            }
        }

        if (_animator != null)
            _animator.SetBool(IsLowHash, _isDual && value < _lowThreshold);
    }

    // 쌍검이 끝나 한손검으로 돌아간다. 충전은 처음부터 다시 시작한다.
    public void ExitDual()
    {
        _isDual = false;
        if (_animator != null)
        {
            _animator.SetBool(IsDualHash, false);
            _animator.SetBool(IsLowHash, false);
            _animator.SetBool(IsFullHash, false);
        }

        SetCharge(0f);
    }
}
