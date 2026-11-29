using UnityEngine;

// 구역 정화 보상(PurifyReward)을 정화 보상 화면에 연결한다.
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
