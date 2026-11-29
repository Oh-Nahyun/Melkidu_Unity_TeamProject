using UnityEngine;

// 보스 공통 효과음. 여러 패턴이 함께 쓰는 소리(공격 예고, 피격, 그로기, 회피·은신, 발소리, 페이즈 전환, 사망)를 맡는다.
// 패턴에만 있는 소리(내려찍기 폭발, 검기 등)는 각 패턴이 자기 큐를 들고 Play / Follow 로 낸다.
// 보스 루트(BossController 가 있는 오브젝트)에 붙인다.
[RequireComponent(typeof(BossHealth))]
public class BossSound : MonoBehaviour
{
    [Header("공격 예고 : 빨강(패링 가능)과 보라(패링 불가)는 반드시 서로 다른 큐")]
    [SerializeField] private SoundCue _redAttackWarningCue;

    [SerializeField] private SoundCue _attackWarningCue;

    [Header("피격 : 맞은 자리의 타격음과 보스의 신음")]
    [SerializeField] private SoundCue _hitCue;

    [SerializeField] private SoundCue _hitGruntCue;

    [Header("그로기 진입·회복")]
    [SerializeField] private SoundCue _groggyEnterCue;

    [SerializeField] private SoundCue _groggyRecoverCue;

    [Header("이동 : 발소리(BossFootDust 가 걸음을 알려 준다), 회피, 은신으로 사라지기·나타나기")]
    [SerializeField] private SoundCue _footstepCue;

    [SerializeField] private SoundCue _dodgeCue;
    [SerializeField] private SoundCue _stealthVanishCue;
    [SerializeField] private SoundCue _stealthAppearCue;

    [Header("등장 포효")]
    [SerializeField] private SoundCue _roarCue;

    [Header("페이즈 전환 : 죽은 척 쓰러짐, 각성, 왼손 검 생성")]
    [SerializeField] private SoundCue _fakeDeathFallCue;

    [SerializeField] private SoundCue _phase2AwakenCue;
    [SerializeField] private SoundCue _dualSwordSummonCue;

    [Header("최종 사망")]
    [SerializeField] private SoundCue _deathCue;

    [Header("2페이즈 보스 효과음 피치 : 올릴 반음 수 (0이면 그대로). 공격음이 아닌 소리(이 컴포넌트의 큐)는 큐의 '카테고리 피치 배율 무시'로 뺀다")]
    [SerializeField, Range(0f, 4f)] private float _phase2PitchSemitones = 1f;

    // 반음을 피치 배율로 바꿀 때 쓰는 값 (한 옥타브 = 12반음 = 피치 2배)
    private const float SemitonesPerOctave = 12f;
    private const float OctavePitchRatio = 2f;
    private const float NormalPitch = 1f;

    private BossHealth _bossHealth;
    private BossMove _bossMove;
    private ParryStack _parryStack;
    private BossFootDust _footDust;

    private void Awake()
    {
        _bossHealth = GetComponent<BossHealth>();
        _bossMove = GetComponent<BossMove>();
        _parryStack = GetComponent<ParryStack>();
        _footDust = GetComponent<BossFootDust>();
    }

    private void OnEnable()
    {
        _bossHealth.Damaged += HandleDamaged;
        _bossHealth.Phase1Defeated += HandlePhase1Defeated;
        _bossHealth.Phase2Started += HandlePhase2Started;
        _bossHealth.Defeated += HandleDied;

        if (_parryStack != null)
            _parryStack.GroggyChanged += HandleGroggyChanged;

        if (_bossMove != null)
        {
            _bossMove.Dodged += HandleDodged;
            _bossMove.StealthEntered += HandleStealthEntered;
            _bossMove.StealthExited += HandleStealthExited;
        }

        if (_footDust != null)
            _footDust.Stepped += HandleStepped;
    }

    private void OnDisable()
    {
        _bossHealth.Damaged -= HandleDamaged;
        _bossHealth.Phase1Defeated -= HandlePhase1Defeated;
        _bossHealth.Phase2Started -= HandlePhase2Started;
        _bossHealth.Defeated -= HandleDied;
        SetBossPitch(NormalPitch);

        if (_parryStack != null)
            _parryStack.GroggyChanged -= HandleGroggyChanged;

        if (_bossMove != null)
        {
            _bossMove.Dodged -= HandleDodged;
            _bossMove.StealthEntered -= HandleStealthEntered;
            _bossMove.StealthExited -= HandleStealthExited;
        }

        if (_footDust != null)
            _footDust.Stepped -= HandleStepped;
    }

    // 무기 예고와 함께 예고음을 낸다. 돌진 중에도 위치가 맞도록 보스를 따라다니게 한다
    public void PlayAttackWarning(BossTelegraphType type)
    {
        SoundCue cue = (type == BossTelegraphType.Parryable) ? _redAttackWarningCue : _attackWarningCue;

        Follow(cue, transform);
    }

    public void PlayRoar()
    {
        Follow(_roarCue, transform);
    }

    public void PlayPhase2Awaken()
    {
        Follow(_phase2AwakenCue, transform);
    }

    public void PlayDualSwordSummon(Vector3 position)
    {
        Play(_dualSwordSummonCue, position);
    }

    // 2페이즈가 시작되면 보스 공격음 피치를 올린다 (재생 중인 소리에도 바로 적용된다)
    private void HandlePhase2Started()
    {
        SetBossPitch(Mathf.Pow(OctavePitchRatio, _phase2PitchSemitones / SemitonesPerOctave));
    }

    private static void SetBossPitch(float multiplier)
    {
        if (SoundManager.Instance == null) return;

        SoundManager.Instance.SetPitchMultiplier(SoundCategory.Boss, multiplier);
    }

    // 큐가 비어 있거나 SoundManager 가 없으면 조용히 건너뛴다
    public static SoundHandle Play(SoundCue cue, Vector3 position)
    {
        if (cue == null || SoundManager.Instance == null) return SoundHandle.None;

        return SoundManager.Instance.Play(cue, position);
    }

    // target 을 따라다니며 낸다. target 이 파괴되거나 꺼지면 반복 소리도 멈춘다
    public static SoundHandle Follow(SoundCue cue, Transform target)
    {
        if (cue == null || target == null || SoundManager.Instance == null) return SoundHandle.None;

        return SoundManager.Instance.Play(cue, target);
    }

    private void HandleDamaged(DamageInfo damageInfo)
    {
        Play(_hitCue, damageInfo.HitPoint);
        Play(_hitGruntCue, transform.position);
    }

    private void HandlePhase1Defeated()
    {
        Play(_fakeDeathFallCue, transform.position);
    }

    private void HandleDied()
    {
        Play(_deathCue, transform.position);
    }

    private void HandleGroggyChanged(bool isGroggy)
    {
        // 쓰러진 뒤 패링 누적이 초기화되며 그로기가 풀리는 경우에는 회복음을 내지 않는다
        if (_bossHealth.IsDead) return;

        Play(isGroggy ? _groggyEnterCue : _groggyRecoverCue, transform.position);
    }

    private void HandleDodged()
    {
        Follow(_dodgeCue, transform);
    }

    private void HandleStealthEntered(Vector3 position)
    {
        Play(_stealthVanishCue, position);
    }

    private void HandleStealthExited(Vector3 position)
    {
        Play(_stealthAppearCue, position);
    }

    private void HandleStepped(Vector3 footPosition)
    {
        Play(_footstepCue, footPosition);
    }
}
