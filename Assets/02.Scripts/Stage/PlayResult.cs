// 엔딩 화면에 보여 줄 플레이 기록 한 묶음
public readonly struct PlayResult
{
    public PlayResult(
        float clearSeconds,
        int parryCount,
        int groggyCount,
        int deathCount
    )
    {
        ClearSeconds = clearSeconds;
        ParryCount = parryCount;
        GroggyCount = groggyCount;
        DeathCount = deathCount;
    }

    // 게임을 시작해 마지막 보스를 처치할 때까지 걸린 실제 시간 (초)
    public float ClearSeconds { get; }

    // 패링에 성공한 횟수 (막기만 한 패링도 센다)
    public int ParryCount { get; }

    // 패링으로 적을 그로기에 빠뜨린 횟수
    public int GroggyCount { get; }

    // 죽은 횟수
    public int DeathCount { get; }
}
