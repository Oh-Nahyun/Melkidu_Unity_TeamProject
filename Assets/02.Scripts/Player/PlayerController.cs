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
[RequireComponent(typeof(PlayerDualBladeSkill))]
[RequireComponent(typeof(PlayerSound))]
public class PlayerController : MonoBehaviour
{
    // 컴포넌트
    private PlayerInputReader _playerInputReader;
    private PlayerMovement _playerMovement;
    private PlayerCombat _playerCombat;
    private PlayerDash _playerDash;
    private PlayerTurn _playerTurn;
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
    private PlayerDualBladeSkill _playerDualBladeSkill;
    private PlayerSound _playerSound;
    private PlayerAnimationEventReceiver _playerAnimationEventReceiver;

    // 한손검 스킬 슬래시 순서(PlayerSkillVfx): 0 회전 베기, 1 도약 휘두르기(아래 베기), 2 내려찍기
    private const int SkillDownSlashIndex = 1;

    // 상태머신
    private PlayerStateMachine _playerStateMachine;

    private Vector3 _lastHitDirection;

    public event Action RevivedEvent;

    private void Awake()
    {
        _playerInputReader = GetComponent<PlayerInputReader>();
        _playerMovement = GetComponent<PlayerMovement>();
        _playerCombat = GetComponent<PlayerCombat>();
        _playerDash = GetComponent<PlayerDash>();
        _playerTurn = GetComponent<PlayerTurn>();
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
        _playerDualBladeSkill = GetComponent<PlayerDualBladeSkill>();
        _playerSound = GetComponent<PlayerSound>();
        _playerAnimationEventReceiver = GetComponentInChildren<PlayerAnimationEventReceiver>();

        _playerStateMachine = new PlayerStateMachine();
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
        _playerAnimationEventReceiver.ParrySuccessEndEvent += OnParrySuccessEnded;
        _playerHealth.DamageReceivedEvent += OnDamageReceived;
        _playerHealth.DiedEvent += OnDied;
        _playerStateMachine.StateChangeEvent += OnStateChanged;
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
        _playerAnimationEventReceiver.ParrySuccessEndEvent -= OnParrySuccessEnded;
        _playerHealth.DamageReceivedEvent -= OnDamageReceived;
        _playerHealth.DiedEvent -= OnDied;
        _playerStateMachine.StateChangeEvent -= OnStateChanged;
        _playerCombat.AttackHeldEvent -= OnAttackHeld;
        _playerDualBladeSkill.ClonesSummonedEvent -= OnDualBladeSkillClonesSummoned;
        _playerDualBladeSkill.CloneReachedEvent -= OnDualBladeSkillCloneReached;
        _playerDualBladeSkill.DashStartedEvent -= OnDualBladeSkillDashStarted;
        _playerDualBladeSkill.DashHitEvent -= OnDualBladeSkillDashHit;
        _playerDualBladeSkill.FinishedEvent -= OnDualBladeSkillFinished;
    }

    private void OnAttackDown()
    {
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
        if (!_playerCombat.IsPressing) return;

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
        if (_playerStateMachine.CurrentState == PlayerState.Parry && _playerParry.IsParrySucceeded)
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
        if (!IsGuardingState()) return;

        _playerStateMachine.TryChangeState(PlayerState.Locomotion);
    }

    private void OnDashDown()
    {
        if (!_playerDash.CanDash || !_playerStamina.CanDash) return;

        _playerStateMachine.TryChangeState(PlayerState.Dash);
    }

    // 한손검 스킬. 쌍검 상태의 스킬은 따로 만든다
    private void OnSkillDown()
    {
        if (_playerDualBlade.IsDualBladeMode)
        {
            // 쌍검 스킬은 쌍검 모드에 들어갈 때마다 한 번만 쓸 수 있다
            if (_playerDualBladeSkill.CanUse) _playerStateMachine.TryChangeState(PlayerState.DualBladeSkill);
            return;
        }

        if (!_playerSkill.IsReady) return;

        _playerStateMachine.TryChangeState(PlayerState.Skill);
    }

    private void OnWeaponSwitchDown()
    {
        // 1. 게이지 확인
        // if (!_playerDualBlade.IsGaugeFull)
        // {
        //     Debug.Log($"[PlayerController.cs] - 쌍검 전환 게이지가 부족합니다.");
        //     return;
        // }

        _playerStateMachine.TryChangeState(PlayerState.WeaponSwitch);
    }

    // 타깃 고정은 행동 상태와 별개라 사망만 아니면 언제든 켜고 끈다
    private void OnCameraFocusDown()
    {
        if (_playerStateMachine.CurrentState == PlayerState.Dead) return;

        _playerTargeting.ToggleLockOn(_playerCamera.Forward);
    }

    private void OnAttackEnded()
    {
        _playerStateMachine.TryChangeState(PlayerState.Locomotion);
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

        int hitEnemyCount = _playerSkill.PerformSpinHit(hitIndex);
        _playerDualBlade.ApplyAttackHitReward(hitEnemyCount);
    }

    private void OnSkillImpact()
    {
        if (_playerStateMachine.CurrentState != PlayerState.Skill) return;

        int hitEnemyCount = _playerSkill.PerformSlamHit(out Vector3 impactPoint);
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
    }

    private void OnGuardHit(Vector3 toAttacker)
    {
        _playerGameFeel.PlayGuardHit(toAttacker);
    }

    private void OnParrySuccessEnded()
    {
        if (_playerStateMachine.CurrentState != PlayerState.Parry || !_playerParry.IsParrySucceeded) return;

        _playerStateMachine.TryChangeState(_playerInputReader.IsGuardHeld ? GetGuardOrLocomotion() : PlayerState.Locomotion);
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

            _lastHitDirection = damageInfo.HitDirection;
            _playerStateMachine.TryChangeState(PlayerState.GuardBreak);
            return;
        }

        _playerHealth.ApplyDamage(damageInfo);

        // 이 피해로 죽었으면 사망음(OnDied)만 낸다
        if (!_playerHealth.IsDead) _playerSound.PlayHit();
        _playerDualBlade.ApplyHitPenalty();
        _lastHitDirection = damageInfo.HitDirection;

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

    private void OnDied()
    {
        _playerStateMachine.TryChangeState(PlayerState.Dead);
        _playerTargeting.ReleaseLockOn();
        _playerGameFeel.ResetWeaponSwitch();
        _playerSound.StopWeaponSwitchSound();
        _playerSound.PlayDeath();
    }

    private bool IsAttackingState()
    {
        return _playerStateMachine.CurrentState is PlayerState.ComboAttack or PlayerState.ChargeAttack;
    }

    private bool IsGuardingState()
    {
        if (_playerParry.IsParrySucceeded) return false;

        return _playerStateMachine.CurrentState is PlayerState.Parry or PlayerState.Guard;
    }

    // 패링이 끝난 뒤 가드 키를 누르고 있을 때 갈 상태. 스태미나가 0이면 가드로 버틸 수 없어 이동 상태로 돌아간다
    private PlayerState GetGuardOrLocomotion()
    {
        return _playerStamina.IsEmpty ? PlayerState.Locomotion : PlayerState.Guard;
    }

    private void OnStateChanged(PlayerState currentState, PlayerState nextState)
    {
        ExitState(currentState);
        EnterState(nextState);
    }

    private void EnterState(PlayerState playerState)
    {
        switch (playerState)
        {
            case PlayerState.Charge:
                _playerCombat.StartCharge();
                _playerStamina.BeginHold();
                break;
            case PlayerState.ComboAttack:
                _playerCombat.StartComboAttack();
                _playerMovement.BeginAttackRotation();
                break;
            case PlayerState.ChargeAttack:
                _playerCombat.StartChargeAttack();
                _playerMovement.BeginAttackRotation();
                break;
            case PlayerState.Dash:
                _playerCombat.EndAttackPress();
                _playerMovement.BeginAttackRotation();
                _playerDash.StartDash(_playerInputReader.MoveInput);
                _playerHealth.ApplyDashInvincible();
                _playerStamina.ConsumeDash();
                _playerSound.PlayDash();
                break;
            case PlayerState.Parry:
                _playerCombat.EndAttackPress();
                _playerParry.BeginParry();
                _playerStamina.BeginHold();
                break;
            case PlayerState.Guard:
                _playerCombat.EndAttackPress();
                _playerParry.BeginGuard();
                _playerStamina.BeginHold();
                break;
            case PlayerState.Skill:
                _playerCombat.EndAttackPress();
                _playerMovement.BeginAttackRotation();
                _playerSkill.StartSkill();
                _playerGameFeel.StartSkill();
                _playerHealth.BeginSkillInvincible();
                _playerSound.StartSkillSound();
                break;
            case PlayerState.DualBladeSkill:
                _playerCombat.EndAttackPress();
                _playerDualBladeSkill.StartSkill(_playerCamera.Forward);
                _playerHealth.BeginSkillInvincible();
                break;
            case PlayerState.WeaponSwitch:
                _playerCombat.EndAttackPress();
                _playerDualBlade.StartWeaponSwitch();
                _playerGameFeel.StartWeaponSwitch(_playerDualBlade.IsDualBladeMode);
                if (_playerDualBlade.IsDualBladeMode) _playerSound.PlayWeaponSwitchEnergy();
                // Todo: 무기 돌아올 때 무적 어떻게 할 지 논의 필요
                _playerHealth.ApplyWeaponSwitchInvincible();
                break;
            case PlayerState.Hit:
                _playerCombat.EndAttackPress();
                _playerHit.StartHit(_lastHitDirection);
                break;
            case PlayerState.GuardBreak:
                _playerHit.StartGuardBreak(_lastHitDirection);
                break;
            case PlayerState.Dead:
                _playerCombat.EndAttackPress();
                _playerHit.StartDeath();
                break;
        }
    }

    private void ExitState(PlayerState playerState)
    {
        switch (playerState)
        {
            case PlayerState.Locomotion:
                _playerTurn.StopTurn();
                break;
            case PlayerState.Charge:
                _playerCombat.EndCharge();
                _playerStamina.EndHold();
                break;
            case PlayerState.ComboAttack:
            case PlayerState.ChargeAttack:
                _playerCombat.EndAttack();
                break;
            case PlayerState.Dash:
                _playerDash.EndDash();
                break;
            case PlayerState.Parry:
            case PlayerState.Guard:
                _playerParry.EndGuard();
                _playerStamina.EndHold();
                break;
            case PlayerState.Skill:
                _playerGameFeel.EndSkill();
                _playerHealth.EndSkillInvincible();
                _playerSound.EndSkillSound();
                break;
            case PlayerState.WeaponSwitch:
                _playerDualBlade.EndWeaponSwitch();
                _playerGameFeel.EndWeaponSwitch(_playerDualBlade.IsDualBladeMode);

                // 쌍검 모드에 들어가면 쌍검 스킬 사용권을 채우고, 한손검으로 돌아가면 없앤다
                if (_playerDualBlade.IsDualBladeMode) _playerDualBladeSkill.Recharge();
                else _playerDualBladeSkill.ResetCharge();
                break;
            case PlayerState.DualBladeSkill:
                _playerDualBladeSkill.EndSkill();
                _playerGameFeel.EndDualBladeSkill();
                _playerHealth.EndSkillInvincible();
                break;
        }
    }

    // ==========================
    // 2. 플레이어 상태 처리 로직
    // ==========================
    private void Update()
    {
        switch (_playerStateMachine.CurrentState)
        {
            case PlayerState.Locomotion:
                PerformLocomotion();
                break;
            case PlayerState.Dash:
                PerformDash();
                break;
            case PlayerState.ComboAttack:
                PerformComboAttack();
                break;
            case PlayerState.Charge:
                PerformCharge();
                break;
            case PlayerState.ChargeAttack:
                PerformChargeAttack();
                break;
            case PlayerState.Parry:
                PerformParry();
                break;
            case PlayerState.Skill:
                PerformSkill();
                break;
            case PlayerState.Guard:
                PerformGuard();
                break;
            case PlayerState.WeaponSwitch:
                PerformWeaponSwitch();
                break;
            case PlayerState.Hit:
                PerformHit();
                break;
            case PlayerState.GuardBreak:
                PerformGuardBreak();
                break;
            case PlayerState.Dead:
                PerformDead();
                break;
            case PlayerState.Revive:
                PerformRevive();
                break;
            case PlayerState.DualBladeSkill:
                PerformDualBladeSkill();
                break;
        }
    }

    private void PerformLocomotion()
    {
        if (_playerCombat.IsComboTime)
        {
            _playerMovement.HoldPosition();
        }
        else
        {
            _playerMovement.Move(_playerInputReader.MoveInput, _playerInputReader.IsRunHeld);
        }

        _playerTurn.UpdateTurn(_playerMovement.IsMoving);

        if (_playerDualBlade.IsDualBladeTimeOver) _playerStateMachine.TryChangeState(PlayerState.WeaponSwitch);

        if (_playerInputReader.IsGuardHeld && !_playerStamina.IsEmpty) OnGuardDown();
    }

    private void PerformDash()
    {
        _playerMovement.HoldPosition();

        if (_playerDash.CheckDashFinished()) _playerStateMachine.TryChangeState(PlayerState.Locomotion);
    }

    private void PerformComboAttack()
    {
        _playerMovement.HoldPosition();
    }

    private void PerformCharge()
    {
        _playerMovement.Move(_playerInputReader.MoveInput, false);
        _playerCombat.UpdateCharge();

        // 준비 중에는 회복만 멈추고, 준비가 끝난 뒤부터 스태미나를 쓴다
        if (!_playerCombat.IsChargeReady) return;

        _playerStamina.ConsumeCharge();

        if (!_playerStamina.IsEmpty) return;

        _playerCombat.EndAttackPress();
        _playerStateMachine.TryChangeState(PlayerState.Locomotion);
    }

    private void PerformChargeAttack()
    {
        _playerMovement.HoldPosition();
    }

    private void PerformParry()
    {
        _playerMovement.HoldPosition();

        int parriedCount = _playerParry.TryParry();
        if (parriedCount > 0)
        {
            if (!_playerParry.IsParrySucceeded) _playerParry.PlayParrySuccess();

            for (int i = 0; i < parriedCount; i++)
            {
                _playerHealth.ApplyParryReward();
                _playerDualBlade.ApplyParryReward();
            }
        }

        if (_playerParry.IsParrySucceeded) return;

        if (_playerParry.IsParryWindowOver) _playerStateMachine.TryChangeState(GetGuardOrLocomotion());
    }

    private void PerformGuard()
    {
        _playerMovement.HoldPosition();
    }

    private void PerformSkill()
    {
        _playerMovement.HoldPosition();

        if (_playerSkill.CheckSkillFinished()) _playerStateMachine.TryChangeState(PlayerState.Locomotion);
    }

    // 이동은 쌍검 스킬이 정한 경로를 따르고, 입력으로는 움직이지 않는다
    private void PerformDualBladeSkill()
    {
        _playerMovement.HoldPosition();
        _playerDualBladeSkill.UpdateSkill();

        if (_playerDualBladeSkill.CheckSkillFinished()) _playerStateMachine.TryChangeState(PlayerState.Locomotion);
    }

    private void PerformWeaponSwitch()
    {
        _playerMovement.HoldPosition();

        if (_playerDualBlade.CheckWeaponSwitchFinished())
        {
            _playerStateMachine.TryChangeState(PlayerState.Locomotion);
        }
    }

    private void PerformHit()
    {
        _playerMovement.HoldPosition();

        if (_playerHit.CheckHitFinished()) _playerStateMachine.TryChangeState(PlayerState.Locomotion);
    }

    private void PerformGuardBreak()
    {
        _playerMovement.HoldPosition();
        _playerMovement.ApplyKnockback(_playerHit.GetGuardBreakKnockback());

        if (_playerHit.CheckGuardBreakFinished()) _playerStateMachine.TryChangeState(PlayerState.Locomotion);
    }

    private void PerformDead()
    {
        _playerMovement.HoldPosition();
    }

    // 일어나는 동안은 이동·행동 입력을 받지 않고, 클립이 끝나면 이동 상태로 돌아간다
    private void PerformRevive()
    {
        _playerMovement.HoldPosition();

        if (_playerHit.CheckReviveFinished()) _playerStateMachine.TryChangeState(PlayerState.Locomotion);
    }
}