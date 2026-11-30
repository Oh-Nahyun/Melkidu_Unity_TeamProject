using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

// 빌드용 시작 로고 · 아이콘 · 기본 커서를 설정하고 Windows 빌드를 만드는 에디터 전용 도구.
public static class BuildSetup
{
    private const string LogoPath = "Assets/04.Images/UI/Build/Melkidu_Logo.png";
    private const string IconPath = "Assets/04.Images/UI/Build/Melkidu_Icon.png";
    private const string CursorPath = "Assets/Resources/Cursor/Cursor_Normal.png";
    private const string BuildFolder = "Builds/Windows";
    private const string ExeName = "Melkidu.exe";
    private const int LogoMaxSize = 2048;
    private const int IconMaxSize = 1024;
    private const float LogoDuration = 2.5f;

    // 인게임 커서(MenuCursor)와 같은 클릭 지점: 32×32 그림의 왼쪽 위 창끝
    private static readonly Vector2 CursorHotspot = new Vector2(2f, 2f);
    private static readonly Color SplashBackground = Color.black;

    [MenuItem("Tools/Build/빌드 이미지 설정")]
    private static void ApplyMenu()
    {
        Apply();
    }

    [MenuItem("Tools/Build/빌드 이미지 설정 + Windows 빌드")]
    private static void BuildMenu()
    {
        if (!Apply())
            return;

        string[] scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
        Directory.CreateDirectory(BuildFolder);
        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = Path.Combine(BuildFolder, ExeName),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary summary = report.summary;
        if (summary.result == BuildResult.Succeeded)
            Debug.Log($"[BuildSetup] 빌드 성공: {Path.GetFullPath(options.locationPathName)} ({summary.totalSize / (1024 * 1024)} MB, {summary.totalTime.TotalSeconds:F0}초, 씬 {scenes.Length}개)");
        else
            Debug.LogError($"[BuildSetup] 빌드 실패: {summary.result}, 오류 {summary.totalErrors}개");
    }

    // 시작 로고 · 아이콘 · 기본 커서를 Player Settings에 넣는다. 그림이 없으면 false
    private static bool Apply()
    {
        Sprite logo = ImportLogo();
        Texture2D icon = ImportIcon();
        Texture2D cursor = AssetDatabase.LoadAssetAtPath<Texture2D>(CursorPath);
        if (logo == null || icon == null)
        {
            Debug.LogError($"[BuildSetup] {LogoPath} 또는 {IconPath}가 없습니다.");
            return false;
        }

        PlayerSettings.SplashScreen.show = true;
        PlayerSettings.SplashScreen.backgroundColor = SplashBackground;
        PlayerSettings.SplashScreen.drawMode = PlayerSettings.SplashScreen.DrawMode.AllSequential;
        PlayerSettings.SplashScreen.logos = new[] { PlayerSettings.SplashScreenLogo.Create(LogoDuration, logo) };

        PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);

        if (cursor != null)
        {
            PlayerSettings.defaultCursor = cursor;
            PlayerSettings.cursorHotspot = CursorHotspot;
        }

        AssetDatabase.SaveAssets();
        Debug.Log("[BuildSetup] 시작 로고 · 아이콘 · 기본 커서를 설정했습니다.");
        return true;
    }

    private static Sprite ImportLogo()
    {
        var importer = AssetImporter.GetAtPath(LogoPath) as TextureImporter;
        if (importer == null)
            return null;

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.maxTextureSize = LogoMaxSize;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(LogoPath);
    }

    private static Texture2D ImportIcon()
    {
        var importer = AssetImporter.GetAtPath(IconPath) as TextureImporter;
        if (importer == null)
            return null;

        importer.textureType = TextureImporterType.Default;
        importer.mipmapEnabled = false;
        importer.maxTextureSize = IconMaxSize;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
    }
}
