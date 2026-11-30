using System;
using UnityEngine;
using UnityEngine.UI;

// 엔딩 크레딧에서 불길이 번지기 시작할 때 효과음을 낸다.
// 크레딧 코드(UI_EndingCredits · UI_CreditsTitleCard)는 건드리지 않고, 지켜볼 그림이 보이기 시작하는 순간을 읽어 소리를 낸다.
// 드러나는 셰이더(HUD/Ending Reveal)를 쓰는 그림은 드러난 정도(_Reveal)를, 아니면 색의 투명도를 본다
public class UI_CreditsBurnSound : MonoBehaviour
{
    private static readonly int RevealId = Shader.PropertyToID("_Reveal");

    // 이보다 커지면 보이기 시작한 것으로 본다
    private const float StartThreshold = 0.001f;

    // 지켜볼 그림 하나와 그때 낼 소리
    [Serializable]
    public class UI_BurnTarget
    {
        [Tooltip("보이기 시작하는 순간을 지켜볼 그림")]
        public Graphic Graphic;

        [Tooltip("그림이 보이기 시작할 때 낼 소리")]
        public SoundCue Sound;
    }

    [Tooltip("불길이 번지기 시작할 때 소리를 낼 그림들 (로고 점화 · 팀원 소개 항목)")]
    [SerializeField] private UI_BurnTarget[] _targets = new UI_BurnTarget[0];

    private bool[] _isShown;

    private void OnEnable()
    {
        _isShown = new bool[_targets.Length];
    }

    private void Update()
    {
        for (int i = 0; i < _targets.Length; i++)
        {
            UI_BurnTarget target = _targets[i];
            if (target == null || target.Graphic == null)
                continue;

            bool isShown = GetAmount(target.Graphic) > StartThreshold;
            if (isShown && !_isShown[i])
                UiSound.Play(target.Sound);

            _isShown[i] = isShown;
        }
    }

    // 드러난 정도(셰이더) 또는 투명도 (0~1)
    private static float GetAmount(Graphic graphic)
    {
        Material material = graphic.material;
        if (material != null && material.HasProperty(RevealId))
            return material.GetFloat(RevealId);

        return graphic.color.a;
    }
}
