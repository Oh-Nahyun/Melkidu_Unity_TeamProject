using UnityEngine;

// 엘리트 몬스터 테마색(녹색) 이펙트의 밝기 설정. 에셋은 Resources/EliteThemeSettings 하나만 둔다.
// 격노 오라·포효 링·공격 궤적·검기·무기 빛이 이 값 하나를 함께 따른다.
[CreateAssetMenu(fileName = "EliteThemeSettings", menuName = "Melkidu/Elite/Theme Settings")]
public class EliteThemeSettings : ScriptableObject
{
    [Tooltip("테마색 밝기 배율. 1 = 원래 색, 낮을수록 어둡고 탁해진다")]
    [SerializeField, Range(0.05f, 1f)] private float _brightness = 0.55f;

    public float Brightness => _brightness;
}
