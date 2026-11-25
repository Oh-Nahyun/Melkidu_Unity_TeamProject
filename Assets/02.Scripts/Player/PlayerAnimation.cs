using System;
using UnityEngine;

public class PlayerAnimation : MonoBehaviour
{
    [Header("쌍검 애니메이터 컨트롤러")]
    [SerializeField] private AnimatorOverrideController _dualBladeController;

    [Header("설정값")]
    [SerializeField] private float _walkBlendValue = 0.5f;

    [SerializeField] private float _runBlendValue = 1f;
    [SerializeField] private float _animationDampTime = 0.1f;
    [SerializeField] private float _modelReturnSpeed = 360f;

    [SerializeField] private float _maxChargePoseTime = 0.2f;
    [SerializeField] private float _oneHandAttackSpeed = 0.8f;
    [SerializeField] private float _dualBladeAttackSpeed = 1.0f;

    // 애니메이터 파라미터 값
    private static readonly int MoveXHash = Animator.StringToHash("MoveX");
    private static readonly int MoveYHash = Animator.StringToHash("MoveY");
    private static readonly int IsMovingHash = Animator.StringToHash("IsMoving");
    private static readonly int TurnTypeHash = Animator.StringToHash("TurnType");
    private static readonly int AttackHash = Animator.StringToHash("Attack");
    private static readonly int ComboIndexHash = Animator.StringToHash("ComboIndex");
    private static readonly int DashXHash = Animator.StringToHash("DashX");
    private static readonly int DashYHash = Animator.StringToHash("DashY");
    private static readonly int DashHash = Animator.StringToHash("Dash");
    private static readonly int IsChargingHash = Animator.StringToHash("IsCharging");
    private static readonly int HeavyAttackHash = Animator.StringToHash("HeavyAttack");
    private static readonly int ChargePoseTimeHash = Animator.StringToHash("ChargePoseTime");
    private static readonly int IsGuardingHash = Animator.StringToHash("IsGuarding");
    private static readonly int IsParryingHash = Animator.StringToHash("IsParrying");
    private static readonly int ParryHash = Animator.StringToHash("Parry");
    private static readonly int GuardHash = Animator.StringToHash("Guard");
    private static readonly int GuardStartHash = Animator.StringToHash("GuardStart");
    private static readonly int WeaponSwitchInHash = Animator.StringToHash("WeaponSwitchIn");
    private static readonly int WeaponSwitchOutHash = Animator.StringToHash("WeaponSwitchOut");
    private static readonly int HitXHash = Animator.StringToHash("HitX");
    private static readonly int HitYHash = Animator.StringToHash("HitY");
    private static readonly int HitHash = Animator.StringToHash("Hit");
    private static readonly int GuardBreakHash = Animator.StringToHash("GuardBreak");
    private static readonly int DeadHash = Animator.StringToHash("Dead");
    private static readonly int ReviveHash = Animator.StringToHash("Revive");
    private static readonly int SkillHash = Animator.StringToHash("Skill");
    private static readonly int DualSkillHash = Animator.StringToHash("DualSkill");
    private static readonly int DualSkillSpeedHash = Animator.StringToHash("DualSkillSpeed");
    private static readonly int ComboAttackSpeedHash = Animator.StringToHash("ComboAttackSpeed");

    // 컴포넌트
    private Animator _animator;
    private Transform _modelTransform;
    private RuntimeAnimatorController _oneHandController;

    // 필드값
    private Quaternion _modelBaseRotation;
    private bool _isReturningModel;
    private const int BaseLayerIndex = 0;
    private const string UpperBodyLayerName = "UpperBody";
    private int _upperBodyLayerIndex;
    private const float ForwardClipAngle = 0f;
    private const float BackwardClipAngle = 180f;

    private void Awake()
    {
        _animator = GetComponentInChildren<Animator>();
        _modelTransform = _animator.transform;
        _modelBaseRotation = _modelTransform.localRotation;
        _oneHandController = _animator.runtimeAnimatorController;
        _upperBodyLayerIndex = _animator.GetLayerIndex(UpperBodyLayerName);
        _animator.SetFloat(ComboAttackSpeedHash, _oneHandAttackSpeed);
    }

    private void Start()
    {
    }

    private void Update()
    {
        if (!_isReturningModel) return;

        _modelTransform.localRotation = Quaternion.RotateTowards(
            _modelTransform.localRotation,
            _modelBaseRotation,
            _modelReturnSpeed * Time.deltaTime
        );

        if (_modelTransform.localRotation == _modelBaseRotation) _isReturningModel = false;
    }

    public void SetLocomotionAnimation(Vector2 input, bool isRunning, bool isMoving)
    {
        float blendValue = isRunning ? _runBlendValue : _walkBlendValue;
        Vector2 target = input * blendValue;

        _animator.SetFloat(MoveXHash, target.x, _animationDampTime, Time.deltaTime);
        _animator.SetFloat(MoveYHash, target.y, _animationDampTime, Time.deltaTime);
        _animator.SetBool(IsMovingHash, isMoving);
    }

    public void PlayTurnAnimation(TurnType turnType)
    {
        _animator.SetInteger(TurnTypeHash, (int)turnType);
    }

    public void PlayAttackAnimation(int attackComboIndex)
    {
        _animator.SetInteger(ComboIndexHash, attackComboIndex);
        _animator.SetTrigger(AttackHash);
    }

    public void PlayDashAnimation(Vector2 direction)
    {
        _animator.SetFloat(DashXHash, direction.x);
        _animator.SetFloat(DashYHash, direction.y);
        _animator.SetTrigger(DashHash);

        _isReturningModel = false;
        _modelTransform.localRotation = _modelBaseRotation * Quaternion.Euler(0f, GetDashModelYaw(direction), 0f);
    }

    public void PlayChargePoseAnimation(bool isCharging)
    {
        _animator.SetBool(IsChargingHash, isCharging);
    }

    public void SetChargeProgress(float ratio)
    {
        _animator.SetFloat(ChargePoseTimeHash, _maxChargePoseTime * Mathf.Clamp01(ratio));
    }

    public void PlayHeavyAttackAnimation()
    {
        _animator.SetTrigger(HeavyAttackHash);
    }

    public void PlayGuardAnimation(bool isGuarding)
    {
        _animator.SetBool(IsGuardingHash, isGuarding);
    }

    public void SetParryWindow(bool isParryWindow)
    {
        _animator.SetBool(IsParryingHash, isParryWindow);
    }

    // 가드·패링 진입 신호. 어느 상태에서든 Any State 트랜지션으로 한 번만 진입한다
    public void PlayGuardStartAnimation()
    {
        _animator.SetTrigger(GuardStartHash);
    }

    // 가드 해제 시 소비되지 않은 진입 신호가 남지 않게 한다
    public void ResetGuardStartTrigger()
    {
        _animator.ResetTrigger(GuardStartHash);
    }

    public void PlayParrySuccessAnimation()
    {
        _animator.SetTrigger(ParryHash);
    }

    public void PlayGuardHitAnimation()
    {
        _animator.SetTrigger(GuardHash);
    }

    public void ResetParryTriggers()
    {
        _animator.ResetTrigger(ParryHash);
        _animator.ResetTrigger(GuardHash);
    }

    public void PlayWeaponSwitchAnimation(bool isStart)
    {
        int weaponSwitchHash = isStart ? WeaponSwitchInHash : WeaponSwitchOutHash;
        _animator.SetTrigger(weaponSwitchHash);
    }

    public void PlayHitAnimation(Vector2 direction)
    {
        _animator.SetFloat(HitXHash, direction.x);
        _animator.SetFloat(HitYHash, direction.y);
        _animator.SetTrigger(HitHash);
    }

    public void PlayGuardBreakAnimation()
    {
        _animator.SetTrigger(GuardBreakHash);
    }

    public void PlayDeadAnimation()
    {
        _animator.SetTrigger(DeadHash);
    }

    public void PlayReviveAnimation()
    {
        _animator.SetTrigger(ReviveHash);
    }

    public void PlaySkillAnimation()
    {
        _animator.SetTrigger(SkillHash);
    }

    public void PlayDualBladeSkillAnimation()
    {
        _animator.SetTrigger(DualSkillHash);
    }

    // 쌍검 스킬 재생 속도. 분신 소환 동안 0으로 멈춰 두었다가 1로 돌린다
    public void SetDualBladeSkillSpeed(float speed)
    {
        _animator.SetFloat(DualSkillSpeedHash, speed);
    }

    // 현재(전환 중이면 다음) 스테이트가 해당 태그일 때 정규화 시간을 돌려준다
    public bool TryGetTagNormalizedTime(int tagHash, out float normalizedTime)
    {
        AnimatorStateInfo stateInfo = _animator.IsInTransition(BaseLayerIndex)
            ? _animator.GetNextAnimatorStateInfo(BaseLayerIndex)
            : _animator.GetCurrentAnimatorStateInfo(BaseLayerIndex);

        normalizedTime = stateInfo.normalizedTime;
        return stateInfo.tagHash == tagHash;
    }

    public void ReturnModelRotation()
    {
        _isReturningModel = true;
    }

    // 대각선 대시는 재생 클립(앞/뒤) 축과 대시 방향의 차이만큼 모델을 돌린다
    private float GetDashModelYaw(Vector2 direction)
    {
        if (Mathf.Approximately(direction.y, 0f)) return 0f;

        float dashAngle = Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg;
        float clipAngle = direction.y > 0f ? ForwardClipAngle : BackwardClipAngle;

        return Mathf.DeltaAngle(clipAngle, dashAngle);
    }

    public bool IsPlayingTag(int tagHash)
    {
        return IsPlayingTag(tagHash, BaseLayerIndex);
    }

    public bool IsInTransition()
    {
        return _animator.IsInTransition(BaseLayerIndex);
    }

    // 상체 레이어(무기 복귀 등 이동 중에 상체만 재생하는 동작)에서 해당 태그 스테이트를 재생 중인지
    public bool IsPlayingUpperBodyTag(int tagHash)
    {
        if (_upperBodyLayerIndex < 0) return false;

        return IsPlayingTag(tagHash, _upperBodyLayerIndex);
    }

    // 현재(전환 중이면 다음) 스테이트가 해당 태그인지
    private bool IsPlayingTag(int tagHash, int layerIndex)
    {
        AnimatorStateInfo stateInfo = _animator.IsInTransition(layerIndex)
            ? _animator.GetNextAnimatorStateInfo(layerIndex)
            : _animator.GetCurrentAnimatorStateInfo(layerIndex);

        return stateInfo.tagHash == tagHash;
    }

    public void SetAnimatorControllerOfWeaponMode(bool isDualBladeMode)
    {
        RuntimeAnimatorController nextController = isDualBladeMode ? _dualBladeController : _oneHandController;

        if (nextController == null) return;
        if (_animator.runtimeAnimatorController == nextController) return;

        _animator.runtimeAnimatorController = nextController;

        _animator.SetFloat(ComboAttackSpeedHash, isDualBladeMode ? _dualBladeAttackSpeed : _oneHandAttackSpeed);
    }

    public void ResetToIdle()
    {
        _animator.Rebind();

        _animator.SetFloat(ComboAttackSpeedHash, _oneHandAttackSpeed);
        _animator.Update(0f);

        _isReturningModel = false;
        _modelTransform.localRotation = _modelBaseRotation;
    }
}