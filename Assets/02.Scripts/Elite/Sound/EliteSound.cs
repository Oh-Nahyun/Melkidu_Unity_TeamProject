using UnityEngine;

// 엘리트 효과음. 발소리는 SoundEmitter 와 애니메이션 이벤트가 담당한다.
[RequireComponent(typeof(EliteRig))]
public class EliteSound : MonoBehaviour
{
    [Header("공격 예고")]
    [Tooltip("강 공격(빨간 예고, 대시 무적 불가)의 예고음. 일반 예고음과 반드시 다른 큐여야 한다.")]
    [SerializeField] private SoundCue _redAttackWarningCue;

    [Tooltip("일반 공격의 예고음.")]
    [SerializeField] private SoundCue _attackWarningCue;

    [Header("검기")]
    [Tooltip("검기가 날아가는 동안 따라다니는 반복 소리. 공격 데이터에 비행음이 있으면 그쪽을 쓴다.")]
    [SerializeField] private SoundCue _swordWaveFlyCue;

    [Tooltip("투사체가 사라질 때 비행음을 줄이는 시간(초)")]
    [SerializeField, Min(0f)] private float _projectileFadeOutTime = 0.35f;

    [Header("피격·그로기")]
    [Tooltip("피격 모션이 재생될 때의 신음. 패링 경직에서도 재생된다.")]
    [SerializeField] private SoundCue _hitReactionCue;

    [SerializeField] private SoundCue _groggyEnterCue;

    [SerializeField] private SoundCue _groggyRecoverCue;

    [Tooltip("그로기 중 피격 때 맞은 자리에서 나는 금속음.")]
    [SerializeField] private SoundCue _groggyHitCue;

    [Tooltip("원거리 공격(범위 효과·투사체)을 플레이어가 받아쳤을 때 받아친 자리에서 나는 소리.")]
    [SerializeField] private SoundCue _parryDeflectCue;

    [Header("격노·사망")]
    [SerializeField] private SoundCue _rageRoarCue;

    [Tooltip("격노 이후 계속 따라다니는 반복 소리. 사망하거나 비활성화되면 멈춘다.")]
    [SerializeField] private SoundCue _rageAuraLoopCue;

    [SerializeField] private SoundCue _deathCue;

    private EliteRig _rig;
    private ParryStack _parryStack;
    private SoundHandle _rageAuraHandle;

    // 패링으로 공격을 끊을 때 바로 멈추기 위한 핸들.
    private SoundHandle _attackWarningHandle;
    private SoundHandle _attackSwingHandle;
    private SoundHandle _attackImpactHandle;

    private void Awake()
    {
        _rig = GetComponent<EliteRig>();
        _parryStack = GetComponent<ParryStack>();
    }

    private void OnEnable()
    {
        _rig.Died += OnDied;

        if (_parryStack != null)
        {
            _parryStack.GroggyChanged += OnGroggyChanged;
        }
    }

    private void OnDisable()
    {
        _rig.Died -= OnDied;

        if (_parryStack != null)
        {
            _parryStack.GroggyChanged -= OnGroggyChanged;
        }

        _rageAuraHandle.Stop();
    }

    public void PlayAttackWarning(EliteAttackData attack)
    {
        if (attack == null)
            return;

        _attackWarningHandle = Play(attack.UsesDangerWarning ? _redAttackWarningCue : _attackWarningCue, transform.position);
    }

    public void PlayAttackHit(EliteAttackData attack)
    {
        if (attack == null)
            return;

        _attackSwingHandle = Play(attack.SwingCue, transform.position);
        PlayAttackImpact(attack);
    }

    public void PlayAttackImpact(EliteAttackData attack)
    {
        if (attack == null)
            return;

        _attackImpactHandle = Play(attack.ImpactCue, transform.position + transform.forward * (attack.Distance * _rig.SizeScale));
    }

    public void StopAttackSounds()
    {
        _attackWarningHandle.Stop();
        _attackSwingHandle.Stop();
        _attackImpactHandle.Stop();
    }

    // 투사체가 날아가는 동안 비행음을 따라 붙이고, 사라지면 줄이며 멈춘다.
    public void PlaySwordWave(EliteSwordWave wave, EliteAttackData attack)
    {
        SoundCue cue = attack != null && attack.ProjectileFlyCue != null ? attack.ProjectileFlyCue : _swordWaveFlyCue;
        EliteProjectileLoopSound.Play(cue, wave, _projectileFadeOutTime);
    }

    public void PlayHitReaction()
    {
        Play(_hitReactionCue, transform.position);
    }

    public void PlayParryDeflect(Vector3 position)
    {
        Play(_parryDeflectCue, position);
    }

    public void PlayGroggyHit(Vector3 position)
    {
        Play(_groggyHitCue, position);
    }

    public void StartRage()
    {
        Play(_rageRoarCue, transform.position);

        if (_rageAuraLoopCue == null || SoundManager.Instance == null)
            return;

        _rageAuraHandle.Stop();
        _rageAuraHandle = SoundManager.Instance.Play(_rageAuraLoopCue, transform);
    }

    public void StopRage()
    {
        _rageAuraHandle.Stop();
    }

    private void OnGroggyChanged(bool isGroggy)
    {
        if (_rig.IsDead)
            return;

        Play(isGroggy ? _groggyEnterCue : _groggyRecoverCue, transform.position);
    }

    private void OnDied()
    {
        _rageAuraHandle.Stop();
        Play(_deathCue, transform.position);
    }

    // 비어 있는 큐는 조용히 건너뛴다. 공격마다 충격음이 없는 경우가 많아서 경고를 남기지 않는다.
    private static SoundHandle Play(SoundCue cue, Vector3 position)
    {
        if (cue == null || SoundManager.Instance == null)
            return SoundHandle.None;

        return SoundManager.Instance.Play(cue, position);
    }
}
