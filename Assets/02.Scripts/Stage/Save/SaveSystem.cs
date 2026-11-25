using System;
using System.IO;
using UnityEngine;

// 이어하기 저장 파일을 읽고 쓴다. 슬롯은 하나다.
// 파일: Application.persistentDataPath/melkidu_save.json (Windows는 %USERPROFILE%/AppData/LocalLow/회사 이름/제품 이름)
// - 저장 시점 · 내용은 StageProgress가 정한다 (훈련장을 나갈 때, 구역을 정화할 때, 보스를 처치하면 지운다)
// - 타이틀에서 "이어서 하기"를 고르면 ContinueRequested를 켜고 게임 씬을 불러온다. 게임 씬의 StageProgress가 읽고 끈다
// 쓰다가 끊겨도 원래 파일이 깨지지 않게 임시 파일에 먼저 쓰고 바꿔 넣는다.
public static class SaveSystem
{
    private const int CurrentVersion = 1;
    private const string FileName = "melkidu_save.json";
    private const string TempSuffix = ".tmp";
    private const int SecondsPerMinute = 60;
    private const int SecondsPerHour = 3600;

    // 다음에 불러올 게임 씬이 저장된 진행을 이어서 할지
    public static bool ContinueRequested { get; set; }

    private static string FilePath => Path.Combine(Application.persistentDataPath, FileName);

    // Domain Reload를 꺼도 이전 플레이의 값이 남지 않게 한다
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        ContinueRequested = false;
    }

    // 이어서 할 수 있는 저장이 있는지
    public static bool HasSave()
    {
        return TryLoad(out SaveData _);
    }

    // 파일이 없거나, 읽을 수 없거나, 형식 판이 다르거나, 이어서 할 지점이 없으면 false
    public static bool TryLoad(out SaveData data)
    {
        data = null;
        string path = FilePath;
        if (!File.Exists(path))
            return false;

        try
        {
            data = JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"[SaveSystem] 저장 파일을 읽지 못했습니다: {exception.Message}");
            data = null;
            return false;
        }

        if (data == null || data.Version != CurrentVersion || !data.HasProgress)
        {
            data = null;
            return false;
        }

        data.ClearedZones ??= Array.Empty<int>();
        return true;
    }

    public static void Save(SaveData data)
    {
        if (data == null)
            return;

        data.Version = CurrentVersion;
        string path = FilePath;
        string tempPath = path + TempSuffix;
        try
        {
            File.WriteAllText(tempPath, JsonUtility.ToJson(data));
            if (File.Exists(path))
                File.Delete(path);

            File.Move(tempPath, path);
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"[SaveSystem] 저장하지 못했습니다: {exception.Message}");
        }
    }

    public static void Delete()
    {
        try
        {
            if (File.Exists(FilePath))
                File.Delete(FilePath);
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"[SaveSystem] 저장 파일을 지우지 못했습니다: {exception.Message}");
        }
    }

    // 이어서 할 지점 이름 ("스테이지 2 정화", "스테이지 1 정화", "튜토리얼 완료")
    public static string GetCheckpointName(SaveData data)
    {
        if (data == null)
            return string.Empty;

        if (data.HasCleared(StageZoneId.Stage2))
            return "스테이지 2 정화";

        if (data.HasCleared(StageZoneId.Stage1))
            return "스테이지 1 정화";

        return data.IsTutorialDone ? "튜토리얼 완료" : string.Empty;
    }

    // 플레이 시간 (12:30, 한 시간이 넘으면 1:02:30)
    public static string FormatPlayTime(float seconds)
    {
        int total = Mathf.Max(0, Mathf.FloorToInt(seconds));
        int hours = total / SecondsPerHour;
        int minutes = total % SecondsPerHour / SecondsPerMinute;
        int rest = total % SecondsPerMinute;
        return hours > 0 ? $"{hours}:{minutes:00}:{rest:00}" : $"{minutes}:{rest:00}";
    }
}
