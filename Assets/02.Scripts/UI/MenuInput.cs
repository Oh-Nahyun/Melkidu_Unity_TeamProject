using UnityEngine.InputSystem;

// 메뉴 화면 공통 키 배치.
// 이전: W · A · ↑   다음: S · D · ↓   확인: Space · Enter
// 세로 메뉴(타이틀 등)에서는 이전 = 위, 다음 = 아래로 쓰고,
// 가로로 고르는 메뉴(설정 값 바꾸기 등)에서는 같은 키를 이전 = 왼쪽, 다음 = 오른쪽으로 쓴다.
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

    public static bool ConfirmPressed(Keyboard keyboard)
    {
        return keyboard.spaceKey.wasPressedThisFrame
            || keyboard.enterKey.wasPressedThisFrame
            || keyboard.numpadEnterKey.wasPressedThisFrame;
    }
}
