using UnityEngine;

// 1페이즈 전투를 시작한 순간 (등장 연출이 끝난 순간)의 보스 · 플레이어 자리와 방향.
// 페이즈 전환 · 사망 연출이 어디서 쓰러뜨렸든 이 자리에서 찍고, 2페이즈도 이 자리에서 시작한다 (BossController 가 기록한다)
public readonly struct BossBattleStart
{
    public readonly Vector3 BossPosition;
    public readonly Quaternion BossRotation;

    // 기록할 때 플레이어가 없었으면 false (플레이어 자리는 쓰지 않는다)
    public readonly bool HasPlayer;
    public readonly Vector3 PlayerPosition;
    public readonly Quaternion PlayerRotation;

    public BossBattleStart(
        Vector3 bossPosition,
        Quaternion bossRotation,
        bool hasPlayer,
        Vector3 playerPosition,
        Quaternion playerRotation
    )
    {
        BossPosition = bossPosition;
        BossRotation = bossRotation;
        HasPlayer = hasPlayer;
        PlayerPosition = playerPosition;
        PlayerRotation = playerRotation;
    }

    // 플레이어 → 보스 수평 방향. 플레이어가 없거나 겹쳐 있으면 보스 앞의 반대쪽 (보스를 마주 본다고 본다)
    public Vector3 PlayerToBoss
    {
        get
        {
            Vector3 direction = HasPlayer ? BossPosition - PlayerPosition : BossRotation * Vector3.back;
            direction.y = 0f;

            return (direction.sqrMagnitude > Mathf.Epsilon) ? direction.normalized : BossRotation * Vector3.back;
        }
    }
}
