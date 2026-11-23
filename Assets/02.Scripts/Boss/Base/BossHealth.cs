using System;
using UnityEngine;

// 보스 체력. 1페이즈와 2페이즈 체력이 따로 있다.
// 1페이즈 체력이 0 이 되면 진짜 사망(Died)이 아니라 Phase1Defeated 를 알리고, 전환 연출이 끝나면 StartPhase2 로 2페이즈 체력을 채운다.
// 2페이즈 체력이 0 이 될 때만 Died 를 알린다.
public class BossHealth : MonoBehaviour, IDamageable
{
    [Header("1페이즈 최대 체력")]
    [SerializeField, Min(1f)] private float _maxHealth = 1000f;

    [Header("2페이즈 최대 체력")]
    [SerializeField, Min(1f)] private float _phase2MaxHealth = 1000f;

    /// <summary>
    /// 보스 현재 체력
    /// </summary>
    private float _currentHealth;

    /// <summary>
    /// 2페이즈 체력으로 싸우고 있는지 확인용 변수
    /// </summary>
    private bool _isPhase2;

    /// <summary>
    /// 지금 페이즈의 최대 체력
    /// </summary>
    public float MaxHealth => _isPhase2 ? _phase2MaxHealth : _maxHealth;

    public float CurrentHealth => _currentHealth;
    public bool IsDead => _currentHealth <= 0f;

    /// <summary>
    /// 1페이즈 체력을 모두 잃어 2페이즈 전환을 기다리는 중인지 확인용 변수
    /// </summary>
    public bool IsPhase1Defeated => !_isPhase2 && IsDead;

    /// <summary>
    /// 무적 여부 확인용 변수
    /// </summary>
    private bool _isInvulnerable;

    /// <summary>
    /// 체력이 바뀌었을 때 현재 체력과 최대 체력을 넘기는 액션
    /// </summary>
    public event Action<float, float> HealthChanged;

    /// <summary>
    /// 피해를 받았을 때 데미지 데이터를 넘기는 액션
    /// </summary>
    public event Action<DamageInfo> Damaged;

    /// <summary>
    /// 1페이즈 체력이 0 이 되었을 때 발생할 액션 (가짜 사망 → 2페이즈 전환)
    /// </summary>
    public event Action Phase1Defeated;

    /// <summary>
    /// 페이즈 전환 연출이 끝나 2페이즈 체력으로 다시 찼을 때 발생할 액션 (보스 바 다시 띄우기 등)
    /// </summary>
    public event Action Phase2Started;

    /// <summary>
    /// 2페이즈 체력이 0 이 되었을 때 발생할 액션 (진짜 사망)
    /// </summary>
    public event Action Died;

    private void Awake()
    {
        _currentHealth = _maxHealth;
    }

    public void TakeDamage(DamageInfo damageInfo)
    {
        if (IsDead || _isInvulnerable) return;
        if (damageInfo.Damage <= 0f) return;

        _currentHealth = Mathf.Max(0f, _currentHealth - damageInfo.Damage);

        Damaged?.Invoke(damageInfo);
        HealthChanged?.Invoke(_currentHealth, MaxHealth);

        if (!IsDead) return;

        if (_isPhase2)
        {
            Died?.Invoke();
            return;
        }

        Phase1Defeated?.Invoke();
    }

    // 전환 연출이 끝나 2페이즈를 시작할 때 2페이즈 체력을 가득 채운다
    public void StartPhase2()
    {
        if (_isPhase2) return;

        _isPhase2 = true;
        _currentHealth = _phase2MaxHealth;
        Phase2Started?.Invoke();
        HealthChanged?.Invoke(_currentHealth, MaxHealth);
    }

    public void SetInvulnerable(bool isInvulnerable)
    {
        _isInvulnerable = isInvulnerable;
    }
}
