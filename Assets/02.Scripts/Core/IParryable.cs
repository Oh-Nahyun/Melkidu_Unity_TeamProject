using UnityEngine;

// 패링 결과. 플레이어 쪽 연출(불꽃·금속음·히트스톱 세기)을 고르는 데 사용한다.
public enum ParryResult
{
    // 막기만 함 (그로기 중이거나 보스 저항 시간)
    Blocked,

    // 경직 + 패링 누적 증가
    Staggered,

    // 그로기 진입
    Groggy
}

// 패링한 쪽(플레이어) 정보.
public readonly struct ParryContext
{
    public readonly GameObject Parrier;
    public readonly Vector3 HitPoint;
    public readonly bool IsDualBlade;

    public ParryContext(
        GameObject parrier,
        Vector3 hitPoint,
        bool isDualBlade
    )
    {
        Parrier = parrier;
        HitPoint = hitPoint;
        IsDualBlade = isDualBlade;
    }
}

// 패링당할 수 있는 공격을 하는 대상(잡몹·엘리트·보스)이 구현한다.
// 패링 성공 판정은 플레이어가 하고, 패링당했을 때의 결과는 각 적이 정한다.
public interface IParryable
{
    // 지금 나가는 공격이 패링 가능한 공격인지 (빨간 예고 = true, 보라 예고·기본 공격 = false).
    // 애니메이션 이벤트로 공격 판정 시작에 켜고 끝에 끈다.
    bool IsParryableAttackActive { get; }

    // 지금 패링할 수 있는 공격이 강 공격(대시 무적 불가)인지. 플레이어는 강 공격에 패링 버퍼(미리 누른 패링)를 기본으로 적용하지 않는다.
    // 강 공격이 없는 적은 구현하지 않아도 된다(기본값 false).
    bool IsHeavyAttackActive => false;

    // 플레이어가 패링에 성공했을 때 호출된다.
    // 구현 쪽에서 IsParryableAttackActive를 false로 바꿔 한 공격이 두 번 패링되지 않게 한다.
    ParryResult OnParried(in ParryContext context);
}
