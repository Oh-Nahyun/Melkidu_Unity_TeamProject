using System;
using UnityEngine;

// 엘리트의 피격 / 체력 / 사망 처리.
[RequireComponent(typeof(EliteRig))]
[RequireComponent(typeof(EliteMotor))]
public class EliteDamageable : MonoBehaviour, IDamageable
{
    [Header("체력")]
    [SerializeField] private float _maxHealth = 300f;

    [Header("피격 반응")]
    [Tooltip("이 시간 안에 연속으로 맞으면 피격 모션을 다시 재생하지 않는다.")]
    [SerializeField] private float _hitReactionCooldown = 0.35f;

    [Header("사망")]
    [Tooltip("사망 후 변경할 레이어. Layers.Corpse")]
    [SerializeField] private int _corpseLayer = Layers.Corpse;

    private static readonly int Hit1Hash = Animator.StringToHash("Hit1");
    private static readonly int Hit2Hash = Animator.StringToHash("Hit2");
    private static readonly int DeathHash = Animator.StringToHash("Death");

    private EliteRig _rig;

    private float _health;
    private float _lastHitReactionTime = float.NegativeInfinity;
    private bool _alternateHit;
    private bool _dead;

    public bool IsDead => _dead;
    public float Health => _health;
    public float MaxHealth => _maxHealth;

    // 데미지가 들어간 직후 알린다. 피격 모션 쿨타임과 상관없이 맞을 때마다 발생하고, 치명타도 사망 처리 전에 발생한다.
    // 피격 이펙트(EliteHitEffect)가 구독한다.
    public event Action<DamageInfo> Damaged;

    private void Awake()
    {
        _rig = GetComponent<EliteRig>();

        _health = _maxHealth;
    }

    public void TakeDamage(DamageInfo damageInfo)
    {
        if (_dead)
        {
            return;
        }

        _health = Mathf.Max(0f, _health - damageInfo.Damage);
        Damaged?.Invoke(damageInfo);

        if (_health <= 0f)
        {
            Die();
            return;
        }

        PlayHitReaction();
    }

    // 피격 모션 재생. 패링 경직에서도 호출한다.
    public void PlayHitReaction()
    {
        Animator animator = _rig.Animator;

        if (_dead || animator == null)
        {
            return;
        }

        if (Time.time - _lastHitReactionTime < _hitReactionCooldown)
        {
            return;
        }

        _lastHitReactionTime = Time.time;

        int hash = _alternateHit ? Hit2Hash : Hit1Hash;
        _alternateHit = !_alternateHit;

        // 대기 중인 트리거가 남아 있으면 엉뚱한 모션이 나가므로 초기화한다.
        animator.ResetTrigger(Hit1Hash);
        animator.ResetTrigger(Hit2Hash);
        animator.SetTrigger(hash);

        _rig.Motor.StopMoving();

        if (_rig.Sound != null)
        {
            _rig.Sound.PlayHitReaction();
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
            animator.ResetTrigger(Hit1Hash);
            animator.ResetTrigger(Hit2Hash);
            animator.ResetTrigger(DeathHash);
            animator.SetTrigger(DeathHash);
        }

        _rig.Agent.enabled = false;
        _rig.Motor.enabled = false;

        // 시체는 더 이상 공격 대상이 아니도록 레이어를 바꾼다.
        gameObject.layer = _corpseLayer;
    }
}
