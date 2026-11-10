using UnityEngine;

public class NormalMonster : MonoBehaviour
{
    [SerializeField] private NormalMonsterStat _stat;

    private float _health;

    public float Health => _health;
    public bool IsDead => _health <= 0f;

    private void Awake()
    {
        _health = _stat.MaxHealth;
    }

    // 피해량만큼 체력을 줄인다. 체력은 0 아래로 내려가지 않는다.
    public void DecreaseHealth(float amount)
    {
        _health = Mathf.Max(0f, _health - amount);
    }
}