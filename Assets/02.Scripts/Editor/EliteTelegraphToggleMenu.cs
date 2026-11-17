using UnityEditor;

// Tools > Elite > 바닥 예고 표시 메뉴로 모든 엘리트의 바닥 예고를 한꺼번에 켜고 끈다.
// Play Mode 중에도 바로 적용되고, 설정은 이 PC의 EditorPrefs 에 남아 다음 실행에도 유지된다.
[InitializeOnLoad]
public static class EliteTelegraphToggleMenu
{
    private const string MenuPath = "Tools/Elite/바닥 예고 표시";
    private const string PrefsKey = "Melkidu.Elite.ShowGroundTelegraph";

    // 스크립트를 다시 불러오면 정적 값이 기본값(켜짐)으로 돌아가므로 저장한 설정을 다시 넣는다.
    static EliteTelegraphToggleMenu()
    {
        EliteTelegraph.SetGroundTelegraphEnabled(EditorPrefs.GetBool(PrefsKey, true));
    }

    [MenuItem(MenuPath)]
    private static void Toggle()
    {
        bool isEnabled = !EliteTelegraph.IsGroundTelegraphEnabled;
        EditorPrefs.SetBool(PrefsKey, isEnabled);
        EliteTelegraph.SetGroundTelegraphEnabled(isEnabled);
    }

    // 메뉴 앞의 체크 표시를 현재 설정에 맞춘다.
    [MenuItem(MenuPath, true)]
    private static bool ValidateToggle()
    {
        Menu.SetChecked(MenuPath, EliteTelegraph.IsGroundTelegraphEnabled);
        return true;
    }
}
