using System;
using UnityEngine;

// 웨이브에 속한 적(잡몹·엘리트 공통)의 사망을 BattleZone에 알린다.
// BattleZone이 스폰할 때 OnDied를 구독해 필드의 적 수를 줄이고, 사망하면 구독을 해제한다.
//
// 사용법 (적 쪽):
// - 사망이 확정되는 순간 NotifyDied()를 한 번 호출한다. 여러 번 불러도 이벤트는 한 번만 나간다.
// - 풀에서 다시 꺼내 쓰면 OnEnable에서 자동으로 ResetMember()가 불려 다시 알릴 수 있게 된다.
// - 잡몹: NormalMonsterDeadState가 Dead 상태에 들어갈 때 호출한다(NormalMonsterAI.ReportDeathToWave).
// - 엘리트: 엘리트 코드는 수정하지 않는다. BattleZone이 스폰한 엘리트의 EliteRig.Died를 구독해 대신 호출한다.
//   엘리트 쪽에서 직접 알리고 싶다면 사망 처리에서 GetComponent<WaveMember>()?.NotifyDied() 한 줄이면 된다.
public class WaveMember : MonoBehaviour
{
    // 이미 사망을 알렸으면 true. 같은 생애에서 두 번 알리지 않게 막는다.
    private bool _hasNotifiedDeath;

    // 사망했을 때 한 번 호출된다. 인자는 죽은 적 자신이다.
    public event Action<WaveMember> OnDied;

    private void OnEnable()
    {
        ResetMember();
    }

    // 사망을 알린다. 이번 생애에서 처음 호출될 때만 OnDied가 나간다.
    public void NotifyDied()
    {
        if (_hasNotifiedDeath)
            return;

        _hasNotifiedDeath = true;
        OnDied?.Invoke(this);
    }

    // 다시 사망을 알릴 수 있게 초기화한다. 풀에서 다시 꺼낼 때 OnEnable이 호출한다.
    public void ResetMember()
    {
        _hasNotifiedDeath = false;
    }
}
