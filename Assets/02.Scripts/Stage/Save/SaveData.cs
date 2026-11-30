using System;

// 이어하기 저장 내용
[Serializable]
public class SaveData
{
    // 저장 형식 판
    public int Version;

    // 튜토리얼을 마치고 훈련장을 나갔는지
    public bool IsTutorialDone;

    // 정화한 구역
    public int[] ClearedZones = Array.Empty<int>();

    // 엔딩 화면에 보여 줄 플레이 기록 (PlayRecord)
    public float PlaySeconds;
    public int ParryCount;
    public int GroggyCount;
    public int DeathCount;

    public bool HasCleared(StageZoneId zone)
    {
        return Array.IndexOf(ClearedZones, (int)zone) >= 0;
    }

    public void AddCleared(StageZoneId zone)
    {
        if (HasCleared(zone))
            return;

        int[] zones = new int[ClearedZones.Length + 1];
        ClearedZones.CopyTo(zones, 0);
        zones[ClearedZones.Length] = (int)zone;
        ClearedZones = zones;
    }

    // 이어서 할 지점이 있는지
    public bool HasProgress => IsTutorialDone || ClearedZones.Length > 0;
}
