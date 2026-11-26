using UnityEngine;

// 이 적의 등급을 인스펙터에서 정해 둔다. KillBroadcaster가 처치를 알릴 때 이 값을 함께 보낸다.
// 적 프리팹의 루트(사망 이벤트를 가진 컴포넌트와 같은 오브젝트)에 붙인다.
public class EnemyTierTag : MonoBehaviour
{
    [Tooltip("이 적의 등급")]
    [SerializeField]
    private EnemyTier _tier;

    public EnemyTier Tier => _tier;
}
