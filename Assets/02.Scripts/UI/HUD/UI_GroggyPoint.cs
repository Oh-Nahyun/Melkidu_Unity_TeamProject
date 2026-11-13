using UnityEngine;
using UnityEngine.UI;

// 그로기 포인트(마름모) 한 칸. 찬 칸을 보이고, 새로 찰 때 번쩍임 클립을 재생한다.
public class UI_GroggyPoint : MonoBehaviour
{
    private static readonly int IsOnHash = Animator.StringToHash("IsOn");
    private static readonly int FlashHash = Animator.StringToHash("Flash");

    [Tooltip("찬 칸(금색) 이미지")]
    [SerializeField]
    private Image _filledImage;

    [Tooltip("빛·번쩍임 클립을 재생하는 Animator")]
    [SerializeField]
    private Animator _fxAnimator;

    // filled: 찬 칸인지, flash: 이번에 새로 찼는지
    public void SetFilled(bool filled, bool flash)
    {
        if (_filledImage != null)
            _filledImage.enabled = filled;

        if (_fxAnimator == null)
            return;

        _fxAnimator.SetBool(IsOnHash, filled);
        if (flash)
            _fxAnimator.SetTrigger(FlashHash);
    }
}
