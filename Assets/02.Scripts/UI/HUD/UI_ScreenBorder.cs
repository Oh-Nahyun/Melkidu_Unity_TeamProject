using UnityEngine;

// 화면 가장자리 연출(피격, 붉은 공격 피격, 저체력, 쌍검 중). 모두 애니메이션 클립이고, 여기서는 트리거와 상태만 넘긴다.
public class UI_ScreenBorder : MonoBehaviour
{
    private static readonly int HitHash = Animator.StringToHash("Hit");
    private static readonly int RedHitHash = Animator.StringToHash("RedHit");
    private static readonly int LowHpHash = Animator.StringToHash("LowHp");
    private static readonly int DualHash = Animator.StringToHash("Dual");

    [SerializeField]
    private Animator _animator;

    // 일반 피격
    public void PlayHit()
    {
        if (_animator != null)
            _animator.SetTrigger(HitHash);
    }

    // 붉은 예고 공격 피격
    public void PlayRedHit()
    {
        if (_animator != null)
            _animator.SetTrigger(RedHitHash);
    }

    // 저체력 박동
    public void SetLowHp(bool isLow)
    {
        if (_animator != null)
            _animator.SetBool(LowHpHash, isLow);
    }

    // 쌍검 중 가장자리 붉은 빛
    public void SetDual(bool isDual)
    {
        if (_animator != null)
            _animator.SetBool(DualHash, isDual);
    }
}
