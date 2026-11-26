using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

[DefaultExecutionOrder(-100)]
[RequireComponent(typeof(Animator))]
[RequireComponent(typeof(NavMeshAgent))]
public class EliteRig : MonoBehaviour
{
    private static readonly int LocomotionHash = Animator.StringToHash("Locomotion");

    [Header("공격 중단")]
    [Tooltip("패링으로 공격이 끊길 때 Idle(Locomotion)으로 돌아가는 크로스페이드 시간(초). 너무 짧으면 자세가 튄다.")]
    [SerializeField] private float _interruptBlendDuration = 0.1f;

    private readonly List<EliteSwordWave> _swordWaves = new List<EliteSwordWave>();

    // 씬을 내리는 중에는 검기를 끄지 않고 지우기만 한다.
    private bool _isDestroying;

    public Animator Animator { get; private set; }
    public NavMeshAgent Agent { get; private set; }
    public EliteMotor Motor { get; private set; }
    public EliteAttack Attack { get; private set; }
    public EliteDamageable Damageable { get; private set; }
    public EliteParryable Parryable { get; private set; }
    public ParryStack ParryStack { get; private set; }

    public EliteWeaponGlow WeaponGlow { get; private set; }
    public EliteMaterialSwapper MaterialSwapper { get; private set; }
    public EliteTurn Turn { get; private set; }
    public EliteSound Sound { get; private set; }
    public EliteRageAura RageAura { get; private set; }
    public EliteHeavyAura HeavyAura { get; private set; }
    public EliteRoarPulse RoarPulse { get; private set; }
    public EliteParryFeedback ParryFeedback { get; private set; }

    // 없으면 격노 컷신 없이 바로 표효한다.
    public EliteRageCinematic RageCinematic { get; private set; }

    public float SizeScale => transform.lossyScale.y;

    public bool IsDead { get; private set; }

    public bool IsInvulnerable { get; private set; }

    public event Action Died;

    public event Action AttackInterrupted;

    private void Awake()
    {
        Animator = GetComponent<Animator>();
        Agent = GetComponent<NavMeshAgent>();
        Motor = GetComponent<EliteMotor>();
        Attack = GetComponent<EliteAttack>();
        Damageable = GetComponent<EliteDamageable>();
        Parryable = GetComponent<EliteParryable>();
        ParryStack = GetComponent<ParryStack>();

        WeaponGlow = GetComponent<EliteWeaponGlow>();
        MaterialSwapper = GetComponent<EliteMaterialSwapper>();
        Turn = GetComponent<EliteTurn>();
        Sound = GetComponent<EliteSound>();
        RageAura = GetComponent<EliteRageAura>();
        HeavyAura = GetComponent<EliteHeavyAura>();
        RoarPulse = GetComponent<EliteRoarPulse>();
        ParryFeedback = GetComponent<EliteParryFeedback>();
        RageCinematic = GetComponent<EliteRageCinematic>();
    }

    private void OnDestroy()
    {
        _isDestroying = true;
        ClearSwordWaves();
    }

    public void NotifyDeath()
    {
        if (IsDead)
        {
            return;
        }

        IsDead = true;
        CancelEffects();
        ClearSwordWaves();
        StopAttackVfx();
        Died?.Invoke();
    }

    public void SetInvulnerable(bool invulnerable)
    {
        IsInvulnerable = invulnerable;
    }

    public void InterruptAttack(bool returnToIdle)
    {
        if (IsDead)
        {
            return;
        }

        CancelEffects();
        ClearSwordWaves();
        StopAttackVfx();
        Motor.StopMoving();

        if (Attack != null)
        {
            Attack.CancelAttack();
        }

        if (Sound != null)
        {
            Sound.StopAttackSounds();
        }

        if (returnToIdle && Animator != null)
        {
            Animator.CrossFadeInFixedTime(LocomotionHash, _interruptBlendDuration);
        }

        AttackInterrupted?.Invoke();
    }

    public void CancelEffects()
    {
        if (WeaponGlow != null)
        {
            WeaponGlow.Off();
        }

        if (Turn != null)
        {
            Turn.CancelTurn();
        }

        if (HeavyAura != null)
        {
            HeavyAura.Stop();
        }
    }

    public void EndEffects()
    {
        CancelEffects();
    }

    // 지금 재생 중인 공격 효과를 바로 끈다. 사망과 그로기 진입 때만 쓴다.
    public void StopAttackVfx()
    {
        if (Attack != null)
        {
            Attack.StopActiveVfx();
        }
    }

    public EliteSwordWave SpawnSwordWave(
        EliteAttackData attack,
        Vector3 position,
        Quaternion rotation,
        LayerMask targetMask,
        List<IDamageable> sharedDamaged = null
    )
    {
        ParticleSystem warningVfx = WeaponGlow != null ? WeaponGlow.GlintPrefab : null;
        var wave = EliteSwordWave.Spawn(
            attack, position, rotation, targetMask, SizeScale, Parryable, warningVfx, sharedDamaged);

        if (wave == null)
        {
            return null;
        }

        wave.Destroyed += OnSwordWaveDestroyed;
        _swordWaves.Add(wave);

        if (Sound != null)
        {
            Sound.PlaySwordWave(wave, attack);
        }

        return wave;
    }

    public void ClearSwordWaves()
    {
        for (int i = _swordWaves.Count - 1; i >= 0; i--)
        {
            EliteSwordWave wave = _swordWaves[i];
            _swordWaves.RemoveAt(i);

            if (wave == null)
            {
                continue;
            }

            wave.Destroyed -= OnSwordWaveDestroyed;

            // 씬을 내리는 중이 아니면 판정을 바로 끄고 외형은 터지며 사라지게 한다.
            if (_isDestroying)
            {
                Destroy(wave.gameObject);
            }
            else
            {
                wave.Dismiss();
            }
        }
    }

    private void OnSwordWaveDestroyed(EliteSwordWave wave)
    {
        wave.Destroyed -= OnSwordWaveDestroyed;
        _swordWaves.Remove(wave);
    }
}
