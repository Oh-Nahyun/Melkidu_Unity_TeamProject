using UnityEngine;

// 엘리트 몬스터 테마색(녹색) 이펙트의 색 설정. 에셋은 Resources/EliteThemeSettings 하나만 둔다.
// 격노 오라·포효 링·공격 궤적·검기·응축·처치 충격파가 이 값을 함께 따른다. 계산은 EliteTheme 가 한다.
[CreateAssetMenu(fileName = "EliteThemeSettings", menuName = "Melkidu/Elite/Theme Settings")]
public class EliteThemeSettings : ScriptableObject
{
    [Tooltip("색조 이동(도). 0 = 원래 녹색, 양수는 청록·파랑 쪽, 음수는 노랑 쪽으로 돌린다")]
    [SerializeField, Range(-180f, 180f)] private float _hueShift;

    [Tooltip("채도 배율. 1 = 그대로, 낮으면 탁하고 회색빛이 돈다")]
    [SerializeField, Range(0f, 2f)] private float _saturation = 1f;

    [Tooltip("몸통 색 명도 배율. 일반 밝기의 색(본체·가장자리·빛)에 곱해진다. 낮을수록 어둡다")]
    [SerializeField, Range(0.05f, 1.5f)] private float _value = 0.55f;

    [Tooltip("발광 강도 배율. 1을 넘는 HDR 색(중심 심·림·불티)에 곱해져 블룸을 정한다. 몸통이 어두워도 이 값이 높으면 공격이 또렷하게 보인다")]
    [SerializeField, Range(0.1f, 3f)] private float _intensity = 1f;

    public float HueShift => _hueShift;
    public float Saturation => _saturation;
    public float Value => _value;
    public float Intensity => _intensity;
}
