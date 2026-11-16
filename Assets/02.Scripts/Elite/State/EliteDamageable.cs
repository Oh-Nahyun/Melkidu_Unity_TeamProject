using System;
using UnityEngine;

// 엘리트 피격·체력·사망. 기획상 피격 모션은 없고 피격 연출은 EliteHitEffect 가 맡는다.
[RequireComponent(typeof(EliteRig))]
[RequireComponent(typeof(EliteMotor))]
public class EliteDamageable : MonoBehaviour, IDamageable
{
    [Header("체력")]
    [SerializeField] private float _maxHealth = 300f;

    [Header("사망")]
    [Tooltip("사망 후 변경할 레이어. Layers.Corpse")]
    [SerializeField] private int _corpseLayer = Layers.Corpse;

    private static readonly int DeathHash = Animator.StringToHash("Death");

    private EliteRig _rig;

    private float _health;
    private bool _dead;

    public bool IsDead => _dead;
    public float Health => _health;
    public float MaxHealth => _maxHealth;

    // 치명타도 사망 처리 전에 발생한다.
    public event Action<DamageInfo> Damaged;

    private void Awake()
    {
        _rig = GetComponent<EliteRig>();

        _health = _maxHealth;
    }

    public void TakeDamage(DamageInfo damageInfo)
    {
        if (_dead || _rig.IsInvulnerable)
        {
            return;
        }

        _health = Mathf.Max(0f, _health - damageInfo.Damage);
        Damaged?.Invoke(damageInfo);

        if (_health <= 0f)
        {
            Die();
        }
    }

    private void Die()
    {
        _dead = true;

        _rig.NotifyDeath();
        _rig.Motor.StopMoving();

        Animator animator = _rig.Animator;

        if (animator != null)
        {
            animator.ResetTrigger(DeathHash);
            animator.SetTrigger(DeathHash);
        }

        _rig.Agent.enabled = false;
        _rig.Motor.enabled = false;

        gameObject.layer = _corpseLayer;
    }
}
