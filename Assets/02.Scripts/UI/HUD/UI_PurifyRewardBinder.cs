using UnityEngine;

// 구역 정화 보상(PurifyReward)을 정화 보상 화면에 연결한다.
// 보상을 주면 그 구역의 스토리 한 줄과 함께 화면을 띄운다. 체력 회복은 글로 띄우지 않는다(체력 바로 보인다).
public class UI_PurifyRewardBinder : MonoBehaviour
{
    // 보상을 주는 쪽
    [SerializeField]
    private PurifyReward _purifyReward;

    // 정화 보상 화면
    [SerializeField]
    private UI_PurifyRewardPanel _panel;

    private void OnEnable()
    {
        if (_purifyReward != null)
            _purifyReward.RewardGiven += HandleRewardGiven;
    }

    private void OnDisable()
    {
        if (_purifyReward != null)
            _purifyReward.RewardGiven -= HandleRewardGiven;
    }

    private void HandleRewardGiven(string storyLine)
    {
        if (_panel != null)
            _panel.Show(storyLine);
    }
}
