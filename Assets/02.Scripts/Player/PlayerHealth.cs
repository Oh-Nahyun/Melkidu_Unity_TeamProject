using System;
using UnityEngine;

public class PlayerHealth : MonoBehaviour, IDamageable
{
    [SerializeField] private float _maxHealth = 200f;

    private float _currentHealth;

    public float CurrentHealth => _currentHealth;
    public float MaxHealth => _maxHealth;
    public bool IsDead => _currentHealth <= 0f;

    public event Action<DamageInfo> DamageReceivedEvent;

    private void Awake()
    {
        _currentHealth = _maxHealth;
    }

    public void TakeDamage(DamageInfo damageInfo)
    {
        if (IsDead) return;

        DamageReceivedEvent?.Invoke(damageInfo);
    }

    public void ApplyDamage(in DamageInfo damageInfo)
    {
        if (IsDead) return;

        _currentHealth = Mathf.Max(0f, _currentHealth - damageInfo.Damage);
        Debug.Log($"[PlayerHealth] 피격 -{damageInfo.Damage:0} → HP {_currentHealth:0}/{_maxHealth:0}");
    }
}
