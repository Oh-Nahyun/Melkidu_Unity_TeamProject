using System;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(PlayerInputReader))]
[RequireComponent(typeof(PlayerMovement))]
[RequireComponent(typeof(PlayerCombat))]
[RequireComponent(typeof(PlayerDash))]
[RequireComponent(typeof(PlayerTurn))]
[RequireComponent(typeof(PlayerParry))]
[RequireComponent(typeof(PlayerHealth))]
[RequireComponent(typeof(PlayerDualBlade))]
[RequireComponent(typeof(PlayerHit))]
[RequireComponent(typeof(PlayerCamera))]
[RequireComponent(typeof(PlayerTargeting))]
[RequireComponent(typeof(PlayerStamina))]
[RequireComponent(typeof(PlayerBattleTracker))]
[RequireComponent(typeof(PlayerGameFeel))]
[RequireComponent(typeof(PlayerSkill))]
[RequireComponent(typeof(PlayerOneHandSkill))]
[RequireComponent(typeof(PlayerDualBladeSkill))]
[RequireComponent(typeof(PlayerSound))]
public class PlayerController : MonoBehaviour
{
    // 컴포넌트
    private PlayerInputReader _playerInputReader;
    private PlayerMovement _playerMovement;
    private PlayerCombat _playerCombat;
    private PlayerDash _playerDash;
    private PlayerParry _playerParry;
    private PlayerHealth _playerHealth;
    private PlayerDualBlade _playerDualBlade;
    private PlayerHit _playerHit;
    private PlayerCamera _playerCamera;
    private PlayerTargeting _playerTargeting;
    private PlayerStamina _playerStamina;
    private PlayerAnimation _playerAnimation;
    private PlayerGameFeel _playerGameFeel;
    private PlayerSkill _playerSkill;
    private PlayerOneHandSkill _playerOneHandSkill;
    private PlayerDualBladeSkill _playerDualBladeSkill;
    private PlayerSound _playerSound;
    private PlayerAnimationEventReceiver _playerAnimationEventReceiver;

    // 한손검 스킬 슬래시 순서(PlayerSkillVfx): 0 회전 베기, 1 도약 휘두르기(아래 베기), 2 내려찍기
    private const int SkillDownSlashIndex = 1;

    // 상태머신
    private PlayerStateMachine _playerStateMachine;
    private PlayerStateContext _playerStateContext;

    public event Action RevivedEvent;

    private void Awake()
    {
        _playerInputReader = GetComponent<PlayerInputReader>();
        _playerMovement = GetComponent<PlayerMovement>();
        _playerCombat = GetComponent<PlayerCombat>();
        _playerDash = GetComponent<PlayerDash>();
        _playerParry = GetComponent<PlayerParry>();
        _playerHealth = GetComponent<PlayerHealth>();
        _playerDualBlade = GetComponent<PlayerDualBlade>();
        _playerHit = GetComponent<PlayerHit>();
        _playerCamera = GetComponent<PlayerCamera>();
        _playerTargeting = GetComponent<PlayerTargeting>();
        _playerStamina = GetComponent<PlayerStamina>();
        _playerAnimation = GetComponent<PlayerAnimation>();
        _playerGameFeel = GetComponent<PlayerGameFeel>();
        _playerSkill = GetComponent<PlayerSkill>();
        _playerOneHandSkill = GetComponent<PlayerOneHandSkill>();
        _playerDualBladeSkill = GetComponent<PlayerDualBladeSkill>();
        _playerSound = GetComponent<PlayerSound>();
        _playerAnimationEventReceiver = GetComponentInChildren<PlayerAnimationEventReceiver>();

        _playerStateMachine = new PlayerStateMachine();
        _playerStateContext = new PlayerStateContext(gameObject, _playerStateMachine);
        AddStates();
    }

    // 상태마다 상태 객체를 만들어 상태머신에 등록한다
    private void AddStates()
    {
        _playerStateMachine.AddState(PlayerState.Locomotion, new PlayerLocomotionState(_playerStateContext));
        _playerStateMachine.AddState(PlayerState.Hit, new PlayerHitState(_playerStateContext));
        _playerStateMachine.AddState(PlayerState.GuardBreak, new PlayerGuardBreakState(_playerStateContext));
        _playerStateMachine.AddState(PlayerState.Dead, new PlayerDeadState(_playerStateContext));
        _playerStateMachine.AddState(PlayerState.Revive, new PlayerReviveState(_playerStateContext));
        _playerStateMachine.AddState(PlayerState.Dash, new PlayerDashState(_playerStateContext));
        _playerStateMachine.AddState(PlayerState.Skill, new PlayerSkillState(_playerStateContext));
        _playerStateMachine.AddState(PlayerState.DualBladeSkill, new PlayerDualBladeSkillState(_playerStateContext));
        _playerStateMachine.AddState(PlayerState.WeaponSwitch, new PlayerWeaponSwitchState(_playerStateContext));
        _playerStateMachine.AddState(PlayerState.ComboAttack, new PlayerComboAttackState(_playerStateContext));
        _playerStateMachine.AddState(PlayerState.Charge, new PlayerChargeState(_playerStateContext));
        _playerStateMachine.AddState(PlayerState.ChargeAttack, new PlayerChargeAttackState(_playerStateContext));
        _playerStateMachine.AddState(PlayerState.Parry, new PlayerParryState(_playerStateContext));
        _playerStateMachine.AddState(PlayerState.Guard, new PlayerGuardState(_playerStateContext));
    }

    // ==========================
    // 1. 플레이어 입력 처리 로직
    // ==========================
    private void OnEnable()
    {
        _playerInputReader.AttackDownEvent += OnAttackDown;
        _playerInputReader.AttackUpEvent += OnAttackUp;
        _playerInputReader.DashDownEvent += OnDashDown;
        _playerInputReader.GuardDownEvent += OnGuardDown;
        _playerInputReader.GuardUpEvent += OnGuardUp;
        _playerInputReader.SkillDownEvent += OnSkillDown;
        _playerInputReader.WeaponSwitchDownEvent += OnWeaponSwitchDown;
        _playerInputReader.CameraFocusDownEvent += OnCameraFocusDown;

        _playerAnimationEventReceiver.AttackEndEvent += OnAttackEnded;
        _playerAnimationEventReceiver.AttackHitEvent += OnAttackHit;
        _playerAnimationEventReceiver.SlashEvent += OnSlash;
        _playerAnimationEventReceiver.WeaponRevealEvent += OnWeaponReveal;
        _playerAnimationEventReceiver.WeaponDrawEvent += OnWeaponDraw;
        _playerAnimationEventReceiver.DeathKneeImpactEvent += OnDeathKneeImpact;
        _playerAnimationEventReceiver.DeathFullImpactEvent += OnDeathFullImpact;
        _playerAnimationEventReceiver.FootstepEvent += OnFootstep;
        _playerAnimationEventReceiver.SkillSlashEvent += OnSkillSlash;
        _playerAnimationEventReceiver.SkillHitEvent += OnSkillHit;
        _playerAnimationEventReceiver.SkillImpactEvent += OnSkillImpact;
        _playerAnimationEventReceiver.SkillCameraWideEvent += OnSkillCameraWide;
        _playerParry.ParriedEvent += OnParried;
        _playerParry.GuardHitEvent += OnGuardHit;
        _playerHealth.DamageReceivedEvent += OnDamageReceived;
        _playerHealth.DiedEvent += OnDied;
        _playerCombat.AttackHeldEvent += OnAttackHeld;
        _playerDualBladeSkill.ClonesSummonedEvent += OnDualBladeSkillClonesSummoned;
        _playerDualBladeSkill.CloneReachedEvent += OnDualBladeSkillCloneReached;
        _playerDualBladeSkill.DashStartedEvent += OnDualBladeSkillDashStarted;
        _playerDualBladeSkill.DashHitEvent += OnDualBladeSkillDashHit;
        _playerDualBladeSkill.FinishedEvent += OnDualBladeSkillFinished;
    }

    private void OnDisable()
    {
        _playerInputReader.AttackDownEvent -= OnAttackDown;
        _playerInputReader.AttackUpEvent -= OnAttackUp;
        _playerInputReader.DashDownEvent -= OnDashDown;
        _playerInputReader.GuardDownEvent -= OnGuardDown;
        _playerInputReader.GuardUpEvent -= OnGuardUp;
        _playerInputReader.SkillDownEvent -= OnSkillDown;
        _playerInputReader.WeaponSwitchDownEvent -= OnWeaponSwitchDown;
        _playerInputReader.CameraFocusDownEvent -= OnCameraFocusDown;

        _playerAnimationEventReceiver.AttackEndEvent -= OnAttackEnded;
        _playerAnimationEventReceiver.AttackHitEvent -= OnAttackHit;
        _playerAnimationEventReceiver.SlashEvent -= OnSlash;
        _playerAnimationEventReceiver.WeaponRevealEvent -= OnWeaponReveal;
        _playerAnimationEventReceiver.WeaponDrawEvent -= OnWeaponDraw;
        _playerAnimationEventReceiver.DeathKneeImpactEvent -= OnDeathKneeImpact;
        _playerAnimationEventReceiver.DeathFullImpactEvent -= OnDeathFullImpact;
        _playerAnimationEventReceiver.FootstepEvent -= OnFootstep;
        _playerAnimationEventReceiver.SkillSlashEvent -= OnSkillSlash;
        _playerAnimationEventReceiver.SkillHitEvent -= OnSkillHit;
        _playerAnimationEventReceiver.SkillImpactEvent -= OnSkillImpact;
        _playerAnimationEventReceiver.SkillCameraWideEvent -= OnSkillCameraWide;
        _playerParry.ParriedEvent -= OnParried;
        _playerParry.GuardHitEvent -= OnGuardHit;
        _playerHealth.DamageReceivedEvent -= OnDamageReceived;
        _playerHealth.DiedEvent -= OnDied;
        _playerCombat.AttackHeldEvent -= OnAttackHeld;
        _playerDualBladeSkill.ClonesSummonedEvent -= OnDualBladeSkillClonesSummoned;
        _playerDualBladeSkill.CloneReachedEvent -= OnDualBladeSkillCloneReached;
        _playerDualBladeSkill.DashStartedEvent -= OnDualBladeSkillDashStarted;
        _playerDualBladeSkill.DashHitEvent -= OnDualBladeSkillDashHit;
        _playerDualBladeSkill.FinishedEvent -= OnDualBladeSkillFinished;
    }

    private void OnAttackDown()
    {
        // 연격 중에 누른 공격은 버리지 않고 기억했다가 연격이 끝나는 순간 잇는다
        if (_playerStateMachine.CurrentState == PlayerState.ComboAttack)
        {
            _playerCombat.BufferAttackPress();
            return;
        }

        if (_playerStateMachine.CurrentState != PlayerState.Locomotion) return;

        _playerCombat.BeginAttackPress();
    }

    private void OnAttackHeld()
    {
        if (_playerStamina.IsEmpty)
        {
            _playerCombat.EndAttackPress();
            return;
        }

        _playerStateMachine.TryChangeState(PlayerState.Charge);
    }

    private void OnAttackUp()
    {
        if (!_playerCombat.IsPressing)
        {
            if (_playerStateMachine.CurrentState == PlayerState.ComboAttack) _playerCombat.BufferAttackRelease();
            return;
        }

        PlayerState nextPlayerState = _playerCombat.EndAttackPress() switch
        {
            PlayerAttackType.ComboAttack => PlayerState.ComboAttack,
            PlayerAttackType.ChargeCancel => PlayerState.Locomotion,
            PlayerAttackType.ChargeAttack => PlayerState.ChargeAttack,
            _ => PlayerState.Locomotion
        };

        _playerStateMachine.TryChangeState(nextPlayerState);
    }

    private void OnGuardDown()
    {
        if (_playerStateMachine.CurrentState == PlayerState.Parry && _playerParry.IsInParrySuccess)
        {
            _playerParry.BeginParry();
            return;
        }

        if (_playerParry.IsReparryLocked)
        {
            if (!_playerStamina.IsEmpty) _playerStateMachine.TryChangeState(PlayerState.Guard);
            return;
        }

        _playerStateMachine.TryChangeState(PlayerState.Parry);
    }

    private void OnGuardUp()
    {
        // 키를 뗐으므로 스태미나 소진으로 막아 둔 자동 진입을 다시 허용한다
        _playerStateContext.IsGuardHoldBlocked = false;

        if (!IsGuardingState()) return;

        _playerStateMachine.TryChangeState(PlayerState.Locomotion);
    }

    private void OnDashDown()
    {
        if (!_playerDash.CanDash || !_playerStamina.CanDash) return;

        _playerStateMachine.TryChangeState(PlayerState.Dash);
    }

    // 지금 무기의 스킬을 쓸 수 있는지(봉인·쿨타임·충전)는 PlayerSkill이 판단한다
    private void OnSkillDown()
    {
        if (!_playerSkill.CanUseCurrentSkill) return;

        PlayerState skillState = _playerSkill.CurrentSlot == PlayerSkillSlot.DualBlade
            ? PlayerState.DualBladeSkill
            : PlayerState.Skill;
        _playerStateMachine.TryChangeState(skillState);
    }

    private void OnWeaponSwitchDown()
    {
        // 1. 게이지 확인
        if (!_playerDualBlade.IsDualBladeMode && !_playerDualBlade.IsGaugeFull)
        {
            Debug.Log($"[PlayerController.cs] - 쌍검 전환 게이지가 부족합니다.");
            return;
        }

        _playerStateMachine.TryChangeState(PlayerState.WeaponSwitch);
    }

    // 타깃 고정은 행동 상태와 별개라 사망만 아니면 언제든 켜고 끈다
    private void OnCameraFocusDown()
    {
        if (_playerStateMachine.CurrentState == PlayerState.Dead) return;

        _playerTargeting.ToggleLockOn(_playerCamera.Forward);
    }

    // 공격 상태가 끝난 뒤 블렌드 중인 클립의 종료 이벤트는 무시한다
    private void OnAttackEnded()
    {
        if (!IsAttackingState()) return;

        _playerStateMachine.TryChangeState(PlayerState.Locomotion);

        // 연격 중에 미리 눌러 둔 공격이 있으면 바로 다음 연격으로 잇는다. 누르는 중이면 PlayerCombat이 누름을 이어서 시작한다
        if (_playerCombat.ConsumeBufferedPress() == BufferedAttackPress.ComboAttack)
        {
            _playerStateMachine.TryChangeState(PlayerState.ComboAttack);
        }
    }

    // 공격 상태가 끝난 뒤 블렌드 중인 클립의 이벤트는 무시한다
    private void OnAttackHit()
    {
        if (!IsAttackingState()) return;

        int hitEnemyCount = _playerCombat.PerformHit(_playerDualBlade.IsDualBladeMode);
        _playerDualBlade.ApplyAttackHitReward(hitEnemyCount);
    }

    private void OnSlash(int slashIndex)
    {
        if (!IsAttackingState()) return;

        _playerGameFeel.PlaySlash(slashIndex, _playerDualBlade.IsDualBladeMode);

        // 베기 소리는 연격·강공격마다 무기에 맞는 소리를 낸다. 한손검은 소리가 들리기 시작하는 지점(약 0.1초)이 타격 판정(OnSlash 0.08초 뒤)과 맞는다
        bool isDualBlade = _playerDualBlade.IsDualBladeMode;

        if (_playerStateMachine.CurrentState == PlayerState.ComboAttack)
        {
            if (isDualBlade) _playerSound.PlayDualBladeComboSlash(slashIndex);
            else _playerSound.PlayOneHandedComboSlash(slashIndex);
        }
        else if (_playerStateMachine.CurrentState == PlayerState.ChargeAttack)
        {
            if (isDualBlade) _playerSound.PlayDualBladeChargeSlash();
            else _playerSound.PlayOneHandedChargeSlash();
        }
    }

    private void OnWeaponReveal()
    {
        if (_playerStateMachine.CurrentState != PlayerState.WeaponSwitch || !_playerDualBlade.IsDualBladeMode) return;

        _playerGameFeel.PlayWeaponSwitchRelease();
    }

    private void OnDeathKneeImpact()
    {
        if (_playerStateMachine.CurrentState != PlayerState.Dead) return;

        _playerSound.PlayDeathKneeImpact();
    }

    private void OnDeathFullImpact()
    {
        if (_playerStateMachine.CurrentState != PlayerState.Dead) return;

        _playerSound.PlayDeathFullImpact();
    }

    private void OnFootstep(float clipWeight)
    {
        _playerSound.PlayFootstep(_playerMovement.IsRunning, clipWeight);
    }

    // 각성(쌍검으로 전환)은 칼 뽑는 소리, 해제(한손검으로 전환)는 약한 칼 소리를 낸다
    private void OnWeaponDraw(int drawIndex)
    {
        if (_playerStateMachine.CurrentState != PlayerState.WeaponSwitch) return;

        if (_playerDualBlade.IsDualBladeMode) _playerSound.PlayWeaponDraw(drawIndex);
        else _playerSound.PlayWeaponSheathe();
    }

    // 스킬 상태가 끝난 뒤 블렌드 중인 클립의 이벤트는 무시한다
    private void OnSkillSlash(int slashIndex)
    {
        if (_playerStateMachine.CurrentState != PlayerState.Skill) return;

        _playerGameFeel.PlaySkillSlash(slashIndex);

        if (slashIndex == SkillDownSlashIndex) _playerSound.PlaySkillDownSlash();
    }

    private void OnSkillHit(int hitIndex)
    {
        if (_playerStateMachine.CurrentState != PlayerState.Skill) return;

        int hitEnemyCount = _playerOneHandSkill.PerformSpinHit(hitIndex);
        _playerDualBlade.ApplyAttackHitReward(hitEnemyCount);
    }

    private void OnSkillImpact()
    {
        if (_playerStateMachine.CurrentState != PlayerState.Skill) return;

        int hitEnemyCount = _playerOneHandSkill.PerformSlamHit(out Vector3 impactPoint);
        _playerDualBlade.ApplyAttackHitReward(hitEnemyCount);
        _playerGameFeel.PlaySkillImpact(impactPoint);
        _playerSound.PlaySkillFinal();
    }

    private void OnSkillCameraWide()
    {
        if (_playerStateMachine.CurrentState != PlayerState.Skill) return;

        _playerGameFeel.PlaySkillWideShot();
        _playerSound.BlendSkillToUpper();
    }

    private void OnDualBladeSkillClonesSummoned(IReadOnlyList<Pose> clonePoses)
    {
        _playerGameFeel.PlayDualBladeSkillClones(clonePoses);
        _playerSound.PlayDualBladeSkillSummon();
    }

    private void OnDualBladeSkillCloneReached(int cloneIndex)
    {
        _playerGameFeel.PlayDualBladeSkillCloneReached(cloneIndex);
    }

    private void OnDualBladeSkillDashStarted(Vector3 from, Vector3 to, bool isNewDash)
    {
        _playerGameFeel.PlayDualBladeSkillDash(from, to, isNewDash);

        // 복귀 길이 꺾이는 지점은 새 돌진이 아니므로 소리를 내지 않는다
        if (isNewDash) _playerSound.PlayDualBladeSkillDash(_playerDualBladeSkill.IsReturning);
    }

    private void OnDualBladeSkillDashHit(Vector3 hitPoint, Vector3 dashDirection)
    {
        _playerGameFeel.PlayDualBladeSkillHit(hitPoint, dashDirection);
    }

    private void OnDualBladeSkillFinished(IReadOnlyList<Vector3> finishPoints)
    {
        _playerGameFeel.PlayDualBladeSkillFinish(finishPoints);
        _playerSound.PlayDualBladeSkillFinish();
    }

    private void OnParried(ParryResult result, Vector3 hitPoint)
    {
        _playerGameFeel.PlayParry(result, hitPoint);
        _playerSound.PlayParry(result);

        if (result == ParryResult.Blocked) return;

        _playerSkill.ReduceCooldown();
    }

    private void OnGuardHit(Vector3 toAttacker)
    {
        _playerGameFeel.PlayGuardHit(toAttacker);
    }

    private void OnDamageReceived(DamageInfo damageInfo)
    {
        if (IsGuardingState() && !_playerStamina.IsEmpty && _playerParry.TryBlock(damageInfo))
        {
            _playerHealth.ApplyGuardedDamage(damageInfo);
            _playerStamina.ConsumeGuard(damageInfo);

            // 이 피해로 죽었으면 사망음(OnDied)만 낸다
            if (!_playerHealth.IsDead)
            {
                if (_playerStamina.IsEmpty) _playerSound.PlayGuardBreak();
                else _playerSound.PlayGuard();
            }

            if (!_playerStamina.IsEmpty) return;

            _playerStateContext.LastHitDirection = damageInfo.HitDirection;
            _playerStateMachine.TryChangeState(PlayerState.GuardBreak);
            return;
        }

        _playerHealth.ApplyDamage(damageInfo);

        // 이 피해로 죽었으면 사망음(OnDied)만 낸다
        if (!_playerHealth.IsDead) _playerSound.PlayHit();
        _playerDualBlade.ApplyHitPenalty();
        _playerStateContext.LastHitDirection = damageInfo.HitDirection;

        _playerStateMachine.TryChangeState(PlayerState.Hit);
    }

    public void Revive(Vector3 position, Quaternion rotation)
    {
        if (!_playerStateMachine.TryRevive()) return;

        _playerCombat.ResetCombat();
        _playerTargeting.ReleaseLockOn();
        _playerDualBlade.ResetDualBlade();
        _playerDualBladeSkill.ResetCharge();
        _playerGameFeel.ResetWeaponSwitch();
        _playerSound.StopWeaponSwitchSound();
        _playerAnimation.ResetToIdle();
        // ResetToIdle의 Rebind가 트리거를 지우므로 일어나기 애니메이션은 그 뒤에 재생한다
        _playerHit.StartRevive();
        _playerMovement.Teleport(position, rotation);
        _playerStamina.ResetStamina();
        _playerHealth.Revive();

        RevivedEvent?.Invoke();
    }

    public void PlayReviveAnimation()
    {
        _playerCombat.ResetCombat();
        _playerStateMachine.EnterRevive();
        _playerHit.StartRevive();
    }

    private void OnDied()
    {
        _playerStateMachine.TryChangeState(PlayerState.Dead);
    }

    private bool IsAttackingState()
    {
        return _playerStateMachine.CurrentState is PlayerState.ComboAttack or PlayerState.ChargeAttack;
    }

    private bool IsGuardingState()
    {
        if (_playerParry.IsInParrySuccess) return false;

        return _playerStateMachine.CurrentState is PlayerState.Parry or PlayerState.Guard;
    }

    // ==========================
    // 2. 플레이어 상태 처리 로직
    // ==========================
    private void Update()
    {
        _playerStateMachine.Tick();
    }
}