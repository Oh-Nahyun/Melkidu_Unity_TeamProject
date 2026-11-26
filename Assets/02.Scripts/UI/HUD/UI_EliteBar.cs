using UnityEngine;
using UnityEngine.UI;

// 화면 위 체력바(이름 + 체력 + 그로기 포인트 + 누적 데미지). 엘리트 바와 보스 바(1.5배, 칭호 + 그로기 5칸)가 함께 쓴다.
// 누적 데미지(UI_DamageCounter)는 체력바 오른쪽 아래에 마지막 타격 뒤 2초 동안 이어서 쌓인 데미지를 보여 준다.
// 등장(가운데에서 타들어가며 나타남)과 처치(불타서 사라짐)는 애니메이션 클립이 담당하고, 여기서는 트리거만 보낸다.
public class UI_EliteBar : MonoBehaviour
{
    private static readonly int ShowHash = Animator.StringToHash("Show");
    private static readonly int HideHash = Animator.StringToHash("Hide");
    private static readonly int GroggyHash = Animator.StringToHash("Groggy");

    [SerializeField]
    private UI_ResourceBar _hpBar;

    [SerializeField]
    private UI_GroggyPoints _groggyPoints;

    [Tooltip("체력바 오른쪽 아래 누적 데미지 숫자")]
    [SerializeField]
    private UI_DamageCounter _damageCounter;

    [Tooltip("이름. 폰트가 정해지면 TextMeshPro로 바꾼다")]
    [SerializeField]
    private Text _nameText;

    [Tooltip("보스 칭호(이름 위 작은 글자). 엘리트 바는 비워 둔다")]
    [SerializeField]
    private Text _titleText;

    [SerializeField]
    private Animator _animator;

    private bool _isShown;

    public bool IsShown => _isShown;

    // 체력 채움 색. 보스 2페이즈처럼 바 색을 바꿀 때 쓴다
    public Color HpColor
    {
        get => _hpBar != null ? _hpBar.FillColor : Color.white;
        set
        {
            if (_hpBar != null)
                _hpBar.FillColor = value;
        }
    }

    // 나타날 때. 체력을 가득 채우고 포인트를 비운 뒤 등장 클립을 재생한다. title은 칭호 칸이 있는 바(보스)만 쓴다.
    public void Show(string displayName, int groggyThreshold, string title = null)
    {
        _isShown = true;
        if (_nameText != null)
            _nameText.text = displayName;

        if (_titleText != null && title != null)
            _titleText.text = title;

        if (_hpBar != null)
            _hpBar.SetImmediate(1f);

        if (_groggyPoints != null)
        {
            _groggyPoints.SetGroggy(false);
            _groggyPoints.SetStack(0, groggyThreshold);
        }

        if (_damageCounter != null)
            _damageCounter.Clear();

        if (_animator == null)
            return;

        _animator.SetBool(GroggyHash, false);
        _animator.ResetTrigger(HideHash);
        _animator.SetTrigger(ShowHash);
    }

    // 죽었을 때. 바가 불타서 사라진다.
    public void Hide()
    {
        _isShown = false;
        if (_animator == null)
            return;

        _animator.SetBool(GroggyHash, false);
        _animator.ResetTrigger(ShowHash);
        _animator.SetTrigger(HideHash);
    }

    // 체력(0~1). playHit이면 바가 흔들린다.
    public void SetHp(float normalized, bool playHit)
    {
        if (_hpBar == null)
            return;

        _hpBar.SetValue(normalized);
        if (playHit)
            _hpBar.PlayHitShake();
    }

    // 실제로 깎인 체력만큼 누적 데미지에 더한다. isBoosted: 광폭화처럼 더 받는 상태에서 들어간 데미지인지
    public void AddDamage(float amount, bool isBoosted)
    {
        if (_damageCounter != null)
            _damageCounter.Add(amount, isBoosted);
    }

    // ParryStack.StackChanged에 연결한다.
    public void SetStack(int current, int threshold)
    {
        if (_groggyPoints != null)
            _groggyPoints.SetStack(current, threshold);
    }

    // ParryStack.GroggyChanged에 연결한다.
    public void SetGroggy(bool isGroggy)
    {
        if (_groggyPoints != null)
            _groggyPoints.SetGroggy(isGroggy);

        if (_animator != null)
            _animator.SetBool(GroggyHash, isGroggy);
    }
}
