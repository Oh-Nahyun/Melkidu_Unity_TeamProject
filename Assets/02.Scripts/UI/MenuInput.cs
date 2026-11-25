using UnityEngine.InputSystem;

// 메뉴 화면 공통 키 배치.
// 이전: W · A · ↑   다음: S · D · ↓   확인: Space · Enter   뒤로: ESC
// 세로 메뉴(타이틀 · 일시정지 등)에서는 이전 = 위, 다음 = 아래로 쓰고,
// 가로로 고르는 메뉴(종료 확인 창의 두 버튼 등)에서는 같은 키를 이전 = 왼쪽, 다음 = 오른쪽으로 쓴다.
// 줄을 고르면서 값도 바꾸는 화면(설정)은 W · S · ↑ · ↓로 줄을 고르고 A · D · ← · →로 값을 바꾼다.
// "아무 키나 누르세요" 화면(사망·엔딩)은 아무 키 또는 마우스 왼쪽·오른쪽 버튼을 받는다.
public static class MenuInput
{
    public static bool PreviousPressed(Keyboard keyboard)
    {
        return keyboard.wKey.wasPressedThisFrame
            || keyboard.aKey.wasPressedThisFrame
            || keyboard.upArrowKey.wasPressedThisFrame;
    }

    public static bool NextPressed(Keyboard keyboard)
    {
        return keyboard.sKey.wasPressedThisFrame
            || keyboard.dKey.wasPressedThisFrame
            || keyboard.downArrowKey.wasPressedThisFrame;
    }

    public static bool UpPressed(Keyboard keyboard)
    {
        return keyboard.wKey.wasPressedThisFrame || keyboard.upArrowKey.wasPressedThisFrame;
    }

    public static bool DownPressed(Keyboard keyboard)
    {
        return keyboard.sKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame;
    }

    public static bool LeftPressed(Keyboard keyboard)
    {
        return keyboard.aKey.wasPressedThisFrame || keyboard.leftArrowKey.wasPressedThisFrame;
    }

    public static bool RightPressed(Keyboard keyboard)
    {
        return keyboard.dKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame;
    }

    public static bool ConfirmPressed(Keyboard keyboard)
    {
        return keyboard.spaceKey.wasPressedThisFrame
            || keyboard.enterKey.wasPressedThisFrame
            || keyboard.numpadEnterKey.wasPressedThisFrame;
    }

    // 메뉴를 열고 닫거나 한 단계 뒤로 갈 때
    public static bool BackPressed(Keyboard keyboard)
    {
        return keyboard.escapeKey.wasPressedThisFrame;
    }

    // 이번 프레임에 키보드의 아무 키나 마우스 왼쪽·오른쪽 버튼을 눌렀는지
    public static bool AnyPressed()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.anyKey.wasPressedThisFrame)
            return true;

        Mouse mouse = Mouse.current;
        return mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame);
    }
}
