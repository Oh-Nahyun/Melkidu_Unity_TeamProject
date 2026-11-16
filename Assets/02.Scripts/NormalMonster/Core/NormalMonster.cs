using UnityEngine;

public class NormalMonster : MonoBehaviour
{
    [SerializeField] private NormalMonsterStat _stat;

    private float _health;

    // 같은 몬스터의 이동·AI 컴포넌트가 기획 수치를 읽는 데 쓴다.
    public NormalMonsterStat Stat => _stat;

    public float Health => _health;
    public bool IsDead => _health <= 0f;

    // 풀에서 다시 꺼낼 때마다 켜지므로, 처음 생성할 때뿐 아니라 재사용할 때도 체력을 채운다.
    // TODO: AI·공격·경직·ParryStack 같은 컴포넌트를 추가하면 각자 OnEnable에서 자기 상태를 초기화한다.
    //       MonsterPool은 위치·회전과 활성화만 하고 몬스터 내부 상태는 건드리지 않는다.
    private void OnEnable()
    {
        _health = _stat.MaxHealth;
    }

    // 피해량만큼 체력을 줄인다. 체력은 0 아래로 내려가지 않는다.
    public void DecreaseHealth(float amount)
    {
        _health = Mathf.Max(0f, _health - amount);
    }
}