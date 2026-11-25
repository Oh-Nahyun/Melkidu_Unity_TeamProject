using System;

// 이어하기 저장 내용. JsonUtility로 파일에 쓴다(SaveSystem).
// 체력 · 쌍검 게이지는 저장하지 않는다. 이어서 하면 정화 보상처럼 가득 찬 체력으로 시작한다.
[Serializable]
public class SaveData
{
    // 저장 형식 판. 형식이 바뀌어 예전 파일을 읽을 수 없게 되면 올린다
    public int Version;

    // 튜토리얼을 마치고 훈련장을 나갔는지
    public bool IsTutorialDone;

    // 정화한 구역 (StageZoneId 값)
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

    // 이어서 할 지점이 있는지 (훈련장을 나갔거나 구역을 하나라도 정화함)
    public bool HasProgress => IsTutorialDone || ClearedZones.Length > 0;
}
