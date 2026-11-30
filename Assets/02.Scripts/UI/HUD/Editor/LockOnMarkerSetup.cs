using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// Tools → HUD → 타깃 고정 표식 생성 · 연결.
public static class LockOnMarkerSetup
{
    private const string SpriteFolder = "Assets/04.Images/UI/HUD/LockOn";
    private const string CoreSpritePath = SpriteFolder + "/HUD_LockOnCore.png";
    private const string PrefabPath = "Assets/03.Prefabs/UI/HUD/HUD_LockOnMarker.prefab";
    private const string CanvasPrefabPath = "Assets/03.Prefabs/UI/HUD/HUD_Canvas.prefab";
    private const string DefaultMaterialPath = "Assets/09.Materials/UI/HUD/HUD_Default.mat";
    private const string UiLayerName = "UI";
    private const string MarkerObjectName = "HUD_LockOnMarker";

    private const int CoreTextureSize = 64;

    // 점 크기
    private const float CoreSize = 15f;

    private static readonly Color CoreColor = new Color(1f, 0.98f, 0.94f, 1f);

    [MenuItem("Tools/HUD/타깃 고정 표식 생성 · 연결")]
    private static void Setup()
    {
        Sprite core = EnsureRadialSprite(CoreSpritePath, CoreTextureSize, 5f);
        if (core == null)
        {
            Debug.LogError("[LockOnMarkerSetup] 빛 알갱이 그림을 만들지 못했습니다.");
            return;
        }

        Material defaultMaterial = AssetDatabase.LoadAssetAtPath<Material>(DefaultMaterialPath);
        GameObject markerPrefab = BuildPrefab(core, defaultMaterial);
        if (!AttachToCanvas(markerPrefab))
            return;

        AssetDatabase.SaveAssets();
        Debug.Log($"[LockOnMarkerSetup] {PrefabPath} 를 만들고 HUD_Canvas에 연결했습니다.");
    }

    private static GameObject BuildPrefab(Sprite core, Material defaultMaterial)
    {
        // 루트: 캔버스 전체를 덮는다
        RectTransform root = CreateRect(MarkerObjectName, null);
        Stretch(root);
        CanvasGroup group = root.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        RectTransform marker = CreateRect("Marker", root);
        marker.anchorMin = new Vector2(0.5f, 0.5f);
        marker.anchorMax = new Vector2(0.5f, 0.5f);
        marker.pivot = new Vector2(0.5f, 0.5f);
        marker.sizeDelta = Vector2.zero;

        RectTransform pulse = CreateRect("Pulse", marker);
        pulse.sizeDelta = Vector2.zero;
        AddImage(pulse, "Core", core, defaultMaterial, CoreColor, CoreSize);

        UI_LockOnMarker component = root.gameObject.AddComponent<UI_LockOnMarker>();
        var serialized = new SerializedObject(component);
        serialized.FindProperty("_marker").objectReferenceValue = marker;
        serialized.FindProperty("_pulse").objectReferenceValue = pulse;
        serialized.FindProperty("_motes").arraySize = 0;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root.gameObject, PrefabPath);
        Object.DestroyImmediate(root.gameObject);
        return prefab;
    }

    // HUD_Canvas 맨 앞 자식으로 넣는다
    private static bool AttachToCanvas(GameObject markerPrefab)
    {
        if (markerPrefab == null || AssetDatabase.LoadAssetAtPath<GameObject>(CanvasPrefabPath) == null)
        {
            Debug.LogError($"[LockOnMarkerSetup] {CanvasPrefabPath} 를 찾지 못했습니다.");
            return false;
        }

        GameObject canvasRoot = PrefabUtility.LoadPrefabContents(CanvasPrefabPath);
        try
        {
            foreach (UI_LockOnMarker old in canvasRoot.GetComponentsInChildren<UI_LockOnMarker>(true))
                Object.DestroyImmediate(old.gameObject);

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(markerPrefab, canvasRoot.transform);
            instance.name = MarkerObjectName;
            instance.transform.SetAsFirstSibling();
            Stretch((RectTransform)instance.transform);
            PrefabUtility.SaveAsPrefabAsset(canvasRoot, CanvasPrefabPath);
            return true;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(canvasRoot);
        }
    }

    private static Image AddImage(Transform parent, string name, Sprite sprite, Material material, Color color, float size)
    {
        RectTransform rect = CreateRect(name, parent);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(size, size);

        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.material = material;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static RectTransform CreateRect(string name, Transform parent)
    {
        var gameObject = new GameObject(name, typeof(RectTransform));
        gameObject.layer = LayerMask.NameToLayer(UiLayerName);
        var rect = (RectTransform)gameObject.transform;
        if (parent != null)
            rect.SetParent(parent, false);

        return rect;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    // 가운데가 가장 밝고 가장자리로 갈수록 사라지는 흰 원
    private static Sprite EnsureRadialSprite(string path, int size, float sharpness)
    {
        Directory.CreateDirectory(SpriteFolder);
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var pixels = new Color[size * size];
        float center = (size - 1) / 2f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float distance = Mathf.Sqrt((x - center) * (x - center) + (y - center) * (y - center)) / center;
                float alpha = Mathf.Pow(Mathf.Clamp01(1f - distance), sharpness);
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        texture.SetPixels(pixels);
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path);

        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        if (importer != null && importer.textureType != TextureImporterType.Sprite)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}
