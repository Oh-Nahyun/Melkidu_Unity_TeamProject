using UnityEngine;

// 엘리트가 내는 효과음을 재생한다.
// 공격 휘두르기·충격음은 EliteAttackData 에 넣은 큐를 쓰고, 나머지 상태 소리는 이 컴포넌트의 큐를 쓴다.
// 그로기와 사망은 이벤트를 구독해서 스스로 재생한다. 발소리는 SoundEmitter 와 애니메이션 이벤트가 담당한다.
[RequireComponent(typeof(EliteRig))]
public class EliteSound : MonoBehaviour
{
    [Header("공격 예고")]
    [Tooltip("강 공격(빨간 예고, 대시 무적 불가)의 예고음. 일반 예고음과 반드시 다른 큐여야 한다.")]
    [SerializeField] private SoundCue _redAttackWarningCue;

    [Tooltip("일반 공격의 예고음.")]
    [SerializeField] private SoundCue _attackWarningCue;

    [Header("검기")]
    [Tooltip("검기가 날아가는 동안 따라다니는 반복 소리. 검기가 사라지면 함께 멈춘다.")]
    [SerializeField] private SoundCue _swordWaveFlyCue;

    [Header("피격·그로기")]
    [Tooltip("피격 모션이 재생될 때의 신음. 패링 경직에서도 재생된다.")]
    [SerializeField] private SoundCue _hitReactionCue;

    [SerializeField] private SoundCue _groggyEnterCue;

    [SerializeField] private SoundCue _groggyRecoverCue;

    [Header("격노·사망")]
    [SerializeField] private SoundCue _rageRoarCue;

    [Tooltip("격노 이후 계속 따라다니는 반복 소리. 사망하거나 비활성화되면 멈춘다.")]
    [SerializeField] private SoundCue _rageAuraLoopCue;

    [SerializeField] private SoundCue _deathCue;

    private EliteRig _rig;
    private ParryStack _parryStack;
    private SoundHandle _rageAuraHandle;

    // 패링으로 공격을 끊을 때 바로 멈출 수 있도록 공격 소리의 핸들을 기억한다.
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

    // 공격 예고가 시작될 때. 강 공격(빨간 예고)이면 다른 소리를 낸다.
    public void PlayAttackWarning(EliteAttackData attack)
    {
        if (attack == null)
            return;

        _attackWarningHandle = Play(attack.UsesDangerWarning ? _redAttackWarningCue : _attackWarningCue, transform.position);
    }

    // 공격 판정이 열리는 순간(AnimEvent_HitOn). 휘두르기 소리는 몸에서, 충격음은 판정 중심에서 낸다.
    public void PlayAttackHit(EliteAttackData attack)
    {
        if (attack == null)
            return;

        _attackSwingHandle = Play(attack.SwingCue, transform.position);
        PlayAttackImpact(attack);
    }

    // 충격음만 판정 중심에서 낸다. 콤보의 마무리 타격처럼 휘두르기 소리는 이미 낸 공격에 덧붙일 때 쓴다.
    public void PlayAttackImpact(EliteAttackData attack)
    {
        if (attack == null)
            return;

        _attackImpactHandle = Play(attack.ImpactCue, transform.position + transform.forward * (attack.Distance * _rig.SizeScale));
    }

    // 공격 예고음·휘두르기·충격음을 바로 멈춘다. 패링으로 공격이 끊길 때 쓴다.
    public void StopAttackSounds()
    {
        _attackWarningHandle.Stop();
        _attackSwingHandle.Stop();
        _attackImpactHandle.Stop();
    }

    // 검기를 따라다니는 비행음을 낸다.
    public void PlaySwordWave(Transform wave)
    {
        if (wave == null || _swordWaveFlyCue == null || SoundManager.Instance == null)
            return;

        SoundManager.Instance.Play(_swordWaveFlyCue, wave);
    }

    public void PlayHitReaction()
    {
        Play(_hitReactionCue, transform.position);
    }

    // 격노 진입. 포효를 내고 반복 오라 소리를 시작한다.
    public void StartRage()
    {
        Play(_rageRoarCue, transform.position);

        if (_rageAuraLoopCue == null || SoundManager.Instance == null)
            return;

        _rageAuraHandle.Stop();
        _rageAuraHandle = SoundManager.Instance.Play(_rageAuraLoopCue, transform);
    }

    // 격노가 풀리면 격노 오라 루프 소리를 끈다.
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
