using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// 엘리트의 구성 루트.
// 같은 오브젝트의 컴포넌트를 한 곳에서 찾아 캐시하고, 공용 수명 처리(사망, 연출 정리, 검기 정리)만 맡는다.
// 이동/공격/피격 같은 개별 동작은 각 컴포넌트가 그대로 담당한다.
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

    public Animator Animator { get; private set; }
    public NavMeshAgent Agent { get; private set; }
    public EliteMotor Motor { get; private set; }
    public EliteAttack Attack { get; private set; }
    public EliteDamageable Damageable { get; private set; }
    public EliteParryable Parryable { get; private set; }
    public ParryStack ParryStack { get; private set; }
    public EliteTelegraph Telegraph { get; private set; }
    public EliteWeaponGlow WeaponGlow { get; private set; }
    public EliteMaterialSwapper MaterialSwapper { get; private set; }
    public EliteTurn Turn { get; private set; }
    public EliteSound Sound { get; private set; }
    public EliteRageAura RageAura { get; private set; }

    // 엘리트의 크기 배율. 루트 스케일이 1일 때 1이다.
    // 공격 데이터(판정 범위·사용 거리·효과 크기)는 크기 1 기준으로 적혀 있으므로, 쓰는 쪽이 이 값을 곱한다.
    // 루트 스케일만 바꾸면(크기 조정, 광폭화로 커지기 등) 판정·예고·효과가 함께 따라온다.
    public float SizeScale => transform.lossyScale.y;

    public bool IsDead { get; private set; }

    // 무적 상태. 격노 표효 중에 켜지며, 이때는 데미지를 받지 않는다.
    public bool IsInvulnerable { get; private set; }

    // 사망 시 한 번 호출된다. EliteMonsterAI 가 상태 전환에 쓴다.
    public event Action Died;

    // 패링으로 공격이 끊겼을 때 한 번 호출된다. EliteMonsterAI 가 상태 전환에 쓴다.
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
        Telegraph = GetComponent<EliteTelegraph>();
        WeaponGlow = GetComponent<EliteWeaponGlow>();
        MaterialSwapper = GetComponent<EliteMaterialSwapper>();
        Turn = GetComponent<EliteTurn>();
        Sound = GetComponent<EliteSound>();
        RageAura = GetComponent<EliteRageAura>();
    }

    private void OnDestroy()
    {
        ClearSwordWaves();
    }

    // EliteDamageable 이 사망 시 호출한다.
    // 연출과 검기를 먼저 정리한 뒤 구독자에게 알린다.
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

    // 무적 상태를 켜고 끈다. 격노 표효 시작/끝에서 EliteRageController 가 호출한다.
    public void SetInvulnerable(bool invulnerable)
    {
        IsInvulnerable = invulnerable;
    }

    // 패링으로 진행 중인 공격을 즉시 끊는다. 연출, 검기, 공격 소리를 멈추고 구독자에게 알린다.
    // returnToIdle 이 true 면 짧게 크로스페이드해서 Idle 로 돌아간다. 그로기로 넘어가는 패링은 false 로 부른다(그로기 모션이 이어받는다).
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

    // 예고/무기 번쩍임을 즉시 끈다. 피격, 그로기, 예고 취소에서 쓴다.
    public void CancelEffects()
    {
        if (Telegraph != null)
        {
            Telegraph.Cancel();
        }

        if (WeaponGlow != null)
        {
            WeaponGlow.Off();
        }

        if (Turn != null)
        {
            Turn.CancelTurn();
        }
    }

    // 공격이 정상 종료됐을 때. 예고는 서서히 사라지고 무기 번쩍임은 꺼진다.
    public void EndEffects()
    {
        if (Telegraph != null)
        {
            Telegraph.End();
        }

        if (WeaponGlow != null)
        {
            WeaponGlow.Off();
        }

        if (Turn != null)
        {
            Turn.CancelTurn();
        }
    }

    // 재생 중인 공격 효과(빔 등)를 끈다. 공격이 끊기거나 사망할 때 쓴다.
    private void StopAttackVfx()
    {
        if (Attack != null)
        {
            Attack.StopActiveVfx();
        }
    }

    // 검기를 띄우고, 사망/정리 때 함께 지울 수 있도록 추적한다.
    public EliteSwordWave SpawnSwordWave(
        EliteAttackData attack, Vector3 position, Quaternion rotation, LayerMask targetMask)
    {
        var wave = EliteSwordWave.Spawn(attack, position, rotation, targetMask, SizeScale);

        if (wave == null)
        {
            return null;
        }

        wave.Destroyed += OnSwordWaveDestroyed;
        _swordWaves.Add(wave);

        if (Sound != null)
        {
            Sound.PlaySwordWave(wave.transform);
        }

        return wave;
    }

    // 살아 있는 검기를 모두 지운다. 사망 연출에서 호출한다.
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
            Destroy(wave.gameObject);
        }
    }

    private void OnSwordWaveDestroyed(EliteSwordWave wave)
    {
        wave.Destroyed -= OnSwordWaveDestroyed;
        _swordWaves.Remove(wave);
    }
}
