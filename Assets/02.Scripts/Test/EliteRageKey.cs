using UnityEngine;
using UnityEngine.InputSystem;

// 엘리트 즉시 격노 키 (테스트 씬 전용). 키를 누르면 살아 있는 엘리트 모두가 체력과 상관없이 바로 격노한다.
public class EliteRageKey : MonoBehaviour
{
    // 키 안내 글자 영역 (px). EliteKillKey 안내 바로 아래에 둔다.
    private static readonly Rect HelpRect = new Rect(10f, 230f, 420f, 30f);

    [SerializeField] private Key _key = Key.J;

    [SerializeField] private bool _showHelp = true;

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || !keyboard[_key].wasPressedThisFrame)
            return;

        foreach (EliteMonsterAI elite in FindObjectsByType<EliteMonsterAI>(FindObjectsSortMode.None))
        {
            // 등장 연출 중처럼 AI 가 꺼져 있으면 건너뛴다.
            if (elite.isActiveAndEnabled)
            {
                elite.ForceRage();
            }
        }
    }

    private void OnGUI()
    {
        if (_showHelp)
        {
            GUI.Label(HelpRect, $"{_key}: 엘리트 즉시 격노");
        }
    }
}
