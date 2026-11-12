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
}
