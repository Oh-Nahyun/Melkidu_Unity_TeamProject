// 일반 몬스터 AI 상태의 종류. 현재 상태 식별과 NormalMonsterAI.ChangeState 전환 요청에 쓴다.
public enum NormalMonsterStateType
{
    Idle,
    Chase,
    Surround,
    Attack,
    Hit,
    Groggy,
    Knockback,
    Dead,

    // 풀에서 나온 직후 소환 모션을 재생하는 상태. 기존 값의 번호가 바뀌지 않게 맨 뒤에 둔다.
    Spawn,
}
