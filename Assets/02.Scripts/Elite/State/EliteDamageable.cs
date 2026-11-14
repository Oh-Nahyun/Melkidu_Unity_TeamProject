using System;
using UnityEngine;

// 엘리트의 피격 / 체력 / 사망 처리.
// 기획상 맞아도 피격 모션으로 전환하지 않는다. 피격 연출은 Damaged 이벤트를 받는 EliteHitEffect 가 맡는다.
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

    // 데미지가 들어간 직후 알린다. 맞을 때마다 발생하고, 치명타도 사망 처리 전에 발생한다.
    // 피격 이펙트(EliteHitEffect)가 구독한다.
    public event Action<DamageInfo> Damaged;

    private void Awake()
    {
        _rig = GetComponent<EliteRig>();

        _health = _maxHealth;
    }

    public void TakeDamage(DamageInfo damageInfo)
    {
        // 무적(격노 표효 중)이면 데미지도 피격 연출도 없다.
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

        // 사망 연출/상태 전환은 EliteRig 가 한 번에 처리한다.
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

        // 시체는 더 이상 공격 대상이 아니도록 레이어를 바꾼다.
        gameObject.layer = _corpseLayer;
    }
}
