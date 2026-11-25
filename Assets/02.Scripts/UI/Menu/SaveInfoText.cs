// 메뉴에 보여 줄 저장 안내 문구 (일시정지 · 타이틀로 확인 · 게임 종료 확인 · 이어서 하기 창).
// 저장 지점 이름은 금빛으로 강조한다 (Text의 리치 텍스트).
public static class SaveInfoText
{
    private const string ValueColor = "#E8C77E";
    private const string MarkColor = "#C9A35E";
    private const int MarkSize = 13;
    private const string LostProgressLine = "지금 진행 중인 구역은 처음부터 다시 합니다.";
    private const string NoSaveLine = "아직 저장된 진행이 없어 다음에는 처음부터 시작합니다.";

    // 일시정지 메뉴 제목 아래 줄: "마지막 저장 ◆ 스테이지 1 정화"
    public static string LastSaveLine(SaveData data)
    {
        string name = SaveSystem.GetCheckpointName(data);
        if (string.IsNullOrEmpty(name))
            return "저장된 진행 없음";

        return $"마지막 저장  {Mark()}  {Highlight(name)}";
    }

    // 타이틀로 확인 창 설명
    public static string ReturnToTitleNote(SaveData data)
    {
        string name = SaveSystem.GetCheckpointName(data);
        if (string.IsNullOrEmpty(name))
            return NoSaveLine;

        return $"{Highlight(name)}부터 이어서 할 수 있습니다.\n{LostProgressLine}";
    }

    // 게임 종료 확인 창 설명
    public static string QuitNote(SaveData data)
    {
        string name = SaveSystem.GetCheckpointName(data);
        if (string.IsNullOrEmpty(name))
            return NoSaveLine;

        return $"다음에는 {Highlight(name)}부터 이어서 할 수 있습니다.\n{LostProgressLine}";
    }

    // 이어서 하기 창 요약: "마지막 저장 ◆ 스테이지 1 정화 ◆ 플레이 12:30"
    public static string ContinueSummary(SaveData data)
    {
        string name = SaveSystem.GetCheckpointName(data);
        string time = SaveSystem.FormatPlayTime(data != null ? data.PlaySeconds : 0f);
        return $"마지막 저장  {Mark()}  {Highlight(name)}  {Mark()}  플레이 {time}";
    }

    // 처음부터 확인 창 설명
    public static string NewGameNote(SaveData data)
    {
        return $"저장된 진행({Highlight(SaveSystem.GetCheckpointName(data))})이 지워집니다.";
    }

    private static string Highlight(string text)
    {
        return $"<color={ValueColor}>{text}</color>";
    }

    private static string Mark()
    {
        return $"<color={MarkColor}><size={MarkSize}>◆</size></color>";
    }
}
