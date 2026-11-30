using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// 이미 만든 확인 창 버튼(네모 테두리)을 일시정지 메뉴 칸 모양으로 바꾸는 에디터 전용 도구.
// 프리팹을 다시 만들지 않고 버튼만 고치므로, 나중에 연결한 사운드 등 다른 값은 그대로 남는다.
public static class ConfirmButtonRestyle
{
    private const string PausePrefabPath = "Assets/03.Prefabs/UI/Menu/HUD_PauseMenu.prefab";
    private const string TitlePrefabPath = "Assets/03.Prefabs/UI/Title/HUD_Title.prefab";
    private const string ButtonPrefix = "Button_";
    private const string MarkerName = "Marker";
    private const string FrameName = "Frame";
    private const string DiamondName = "Diamond";
    private const string DiamondLeftName = "DiamondLeft";
    private const string DiamondRightName = "DiamondRight";
    private const string LabelName = "Label";

    private static readonly Color Clear = new Color(0f, 0f, 0f, 0f);
    private static readonly Color ShadowColor = new Color(0f, 0f, 0f, 0.85f);
    private static readonly Vector2 ShadowDistance = new Vector2(2f, -2f);

    [MenuItem("Tools/HUD/확인 창 버튼 모양 맞추기")]
    private static void Run()
    {
        int pauseCount = RestylePrefab(PausePrefabPath);
        int titleCount = RestylePrefab(TitlePrefabPath);
        Debug.Log($"[ConfirmButtonRestyle] 확인 창 버튼을 일시정지 메뉴 모양으로 바꿨습니다. 일시정지 메뉴 {pauseCount}개, 타이틀 {titleCount}개.");
    }

    // 프리팹 안의 확인 창 버튼을 모두 바꾸고, 바꾼 개수를 돌려준다
    private static int RestylePrefab(string path)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
        {
            Debug.LogWarning($"[ConfirmButtonRestyle] {path}가 없어 건너뜁니다.");
            return 0;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(path);
        int count = 0;
        foreach (UI_MenuItem item in root.GetComponentsInChildren<UI_MenuItem>(true))
        {
            if (item.name.StartsWith(ButtonPrefix) && RestyleButton(item.transform))
                count++;
        }

        if (count > 0)
            PrefabUtility.SaveAsPrefabAsset(root, path);

        PrefabUtility.UnloadPrefabContents(root);
        return count;
    }

    // 테두리를 없애고 마름모를 글자 양옆에 둔다. 이미 바꾼 버튼이면 false
    private static bool RestyleButton(Transform button)
    {
        Transform marker = button.Find(MarkerName);
        Transform diamond = marker != null ? marker.Find(DiamondName) : null;
        if (diamond == null)
            return false;

        // 늘 보이던 흐린 테두리는 눌림 영역만 남긴다
        Image hitArea = button.GetComponent<Image>();
        if (hitArea != null)
        {
            hitArea.sprite = null;
            hitArea.type = Image.Type.Simple;
            hitArea.color = Clear;
            hitArea.raycastTarget = true;
        }

        // 고를 때 보이던 밝은 테두리
        Transform brightFrame = marker.Find(FrameName);
        if (brightFrame != null)
            Object.DestroyImmediate(brightFrame.gameObject);

        // 왼쪽 마름모를 오른쪽에 거울처럼 하나 더 둔다
        diamond.name = DiamondLeftName;
        var leftRect = (RectTransform)diamond;
        GameObject right = Object.Instantiate(diamond.gameObject, marker);
        right.name = DiamondRightName;
        var rightRect = (RectTransform)right.transform;
        rightRect.anchoredPosition = new Vector2(-leftRect.anchoredPosition.x, leftRect.anchoredPosition.y);

        // 일시정지 메뉴 글자처럼 그림자를 넣는다 (자간보다 뒤에 붙어야 그림자도 같이 벌어진다)
        Transform label = button.Find(LabelName);
        if (label != null && label.GetComponent<Shadow>() == null)
        {
            Shadow shadow = label.gameObject.AddComponent<Shadow>();
            shadow.effectColor = ShadowColor;
            shadow.effectDistance = ShadowDistance;
        }

        return true;
    }
}
