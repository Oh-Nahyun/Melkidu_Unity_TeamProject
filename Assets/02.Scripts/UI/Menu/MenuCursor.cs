using UnityEngine;

// 마우스 커서 모양(금빛 창촉). 평소에는 '기본', 메뉴 칸 위에서는 '메뉴 위' 모양을 쓴다.
// 그림은 Assets/Resources/Cursor 폴더에서 처음 쓸 때 한 번 읽는다. 그림이 없으면 운영체제 기본 커서를 쓴다.
// 게임 중에는 PlayerCamera가 커서를 숨기므로 타이틀 · 일시정지 · 설정 화면에서만 보인다.
public static class MenuCursor
{
    private const string NormalPath = "Cursor/Cursor_Normal";
    private const string HoverPath = "Cursor/Cursor_Hover";

    // 클릭 지점: 32×32 그림의 왼쪽 위 창끝
    private static readonly Vector2 Hotspot = new Vector2(2f, 2f);

    private static Texture2D _normal;
    private static Texture2D _hover;
    private static bool _isLoaded;

    // 지금 커서가 올라와 있는 메뉴 칸. 없으면 '기본' 모양
    private static Object _hoverOwner;

    // 게임을 켜자마자 '기본' 모양으로 바꾼다
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        _hoverOwner = null;
        Apply();
    }

    // 메뉴 칸에 마우스가 올라왔을 때
    public static void Enter(Object owner)
    {
        _hoverOwner = owner;
        Apply();
    }

    // 메뉴 칸에서 마우스가 나가거나 칸이 꺼졌을 때. 다른 칸이 이미 차지했으면 그대로 둔다
    public static void Exit(Object owner)
    {
        if (_hoverOwner != owner)
            return;

        _hoverOwner = null;
        Apply();
    }

    private static void Apply()
    {
        Load();

        Texture2D texture = _hoverOwner != null && _hover != null ? _hover : _normal;
        Vector2 hotspot = texture != null ? Hotspot : Vector2.zero;
        Cursor.SetCursor(texture, hotspot, CursorMode.Auto);
    }

    private static void Load()
    {
        if (_isLoaded)
            return;

        _isLoaded = true;
        _normal = Resources.Load<Texture2D>(NormalPath);
        _hover = Resources.Load<Texture2D>(HoverPath);

        if (_normal == null)
            Debug.LogWarning($"[MenuCursor] Resources/{NormalPath} 그림이 없어 기본 커서를 씁니다.");
    }
}
