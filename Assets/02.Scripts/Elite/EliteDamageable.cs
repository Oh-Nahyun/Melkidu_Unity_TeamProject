using UnityEngine;
using UnityEngine.AI;

// 엘리트의 피격 / 체력 / 사망 처리.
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

    private EliteMotor _motor;
    private EliteMonsterAI _ai;
    private Animator _animator;
    private NavMeshAgent _agent;

    private float _health;
    private float _lastHitReactionTime = float.NegativeInfinity;
    private bool _alternateHit;
    private bool _dead;

    public bool IsDead => _dead;
    public float Health => _health;
    public float MaxHealth => _maxHealth;

    private void Awake()
    {
        _motor = GetComponent<EliteMotor>();
        _ai = GetComponent<EliteMonsterAI>();
        _animator = GetComponent<Animator>();
        _agent = GetComponent<NavMeshAgent>();

        _health = _maxHealth;
    }

    public void TakeDamage(DamageInfo damageInfo)
    {
        if (_dead)
        {
            return;
        }

        _health = Mathf.Max(0f, _health - damageInfo.Damage);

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
        if (_dead || _animator == null)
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
        _animator.ResetTrigger(Hit1Hash);
        _animator.ResetTrigger(Hit2Hash);
        _animator.SetTrigger(hash);

        _motor.StopMoving();
    }

    private void Die()
    {
        _dead = true;

        if (_ai != null)
        {
            _ai.OnDeath();
        }

        _motor.StopMoving();

        if (_animator != null)
        {
            _animator.ResetTrigger(Hit1Hash);
            _animator.ResetTrigger(Hit2Hash);
            _animator.ResetTrigger(DeathHash);
            _animator.SetTrigger(DeathHash);
        }

        if (_agent != null)
        {
            _agent.enabled = false;
        }

        _motor.enabled = false;

        // 시체는 더 이상 공격 대상이 아니도록 레이어를 바꾼다.
        gameObject.layer = _corpseLayer;
    }
}
