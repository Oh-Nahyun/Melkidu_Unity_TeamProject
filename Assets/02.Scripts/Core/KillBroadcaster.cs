using System;
using UnityEngine;

// 이 적이 죽으면 전역 이벤트 EnemyKilled로 등급과 함께 알린다.
// 처치 수 집계·UI처럼 대상 적을 모르는 쪽이 처치를 받을 때 쓴다.
// 같은 오브젝트의 EliteRig·BossHealth·NormalMonsterAI 중 있는 것의 Died를 구독하므로, 그 컴포넌트와 같은 오브젝트에 붙인다.
// 적 코드는 그대로 두고 이 컴포넌트를 붙이느냐로 알릴지를 정한다.
[RequireComponent(typeof(EnemyTierTag))]
public class KillBroadcaster : MonoBehaviour
{
    // 적이 죽은 순간 한 번 발생한다. 풀에서 다시 꺼내 켜지면 다음 사망 때 다시 발생한다.
    // 전역 이벤트이므로 구독한 쪽은 OnDisable에서 반드시 해제한다.
    public static event Action<EnemyTier> EnemyKilled;

    private EnemyTierTag _tierTag;

    // 사망을 알리는 컴포넌트. 적 종류에 따라 하나만 있고 나머지는 null이다.
    private EliteRig _eliteRig;
    private BossHealth _bossHealth;
    private NormalMonsterAI _normalMonsterAI;

    // 이번 생애에 이미 알렸으면 true. 같은 사망을 두 번 알리지 않게 막는다.
    private bool _hasBroadcast;

    // Enter Play Mode 설정에서 도메인 리로드를 꺼도 이전 플레이의 구독이 남지 않게 한다.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        EnemyKilled = null;
    }

    private void Awake()
    {
        _tierTag = GetComponent<EnemyTierTag>();
        _eliteRig = GetComponent<EliteRig>();
        _bossHealth = GetComponent<BossHealth>();
        _normalMonsterAI = GetComponent<NormalMonsterAI>();

        if (_eliteRig == null && _bossHealth == null && _normalMonsterAI == null)
        {
            Debug.LogWarning($"{nameof(KillBroadcaster)}: 사망을 알리는 컴포넌트를 찾지 못해 처치를 알리지 않습니다.", this);
        }
    }

    // 풀에서 다시 꺼낼 때도 호출된다. 새 생애이므로 다시 알릴 수 있게 한다.
    private void OnEnable()
    {
        _hasBroadcast = false;

        if (_eliteRig != null)
        {
            _eliteRig.Died += OnDied;
        }

        if (_bossHealth != null)
        {
            _bossHealth.Died += OnDied;
        }

        if (_normalMonsterAI != null)
        {
            _normalMonsterAI.Died += OnDied;
        }
    }

    private void OnDisable()
    {
        if (_eliteRig != null)
        {
            _eliteRig.Died -= OnDied;
        }

        if (_bossHealth != null)
        {
            _bossHealth.Died -= OnDied;
        }

        if (_normalMonsterAI != null)
        {
            _normalMonsterAI.Died -= OnDied;
        }
    }

    private void OnDied()
    {
        if (_hasBroadcast)
            return;

        _hasBroadcast = true;
        EnemyKilled?.Invoke(_tierTag.Tier);
    }
}
