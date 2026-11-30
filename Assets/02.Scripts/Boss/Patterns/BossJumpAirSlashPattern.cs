using System.Collections;
using UnityEngine;

public class BossJumpAirSlashPattern : BossPatternBase
{
    [Header("점프 전에 플레이어 쪽으로 몸을 돌리는 시간")]
    [SerializeField, Min(0f)] private float _turnDuration = 0.25f;

    [Header("1타 칼을 그어 올리는 시점")]
    [SerializeField, Range(0f, 1f)] private float _upSlashTiming = 0.22f;

    [Header("1타 피격 판정 중심의 보스 앞쪽 거리와 높이")]
    [SerializeField, Min(0f)] private float _upSlashForward = 1.2f;

    [SerializeField, Min(0f)] private float _upSlashHeight = 1f;

    [Header("1타 피격 판정 반지름")]
    [SerializeField, Min(0f)] private float _upSlashRadius = 1.4f;

    [Header("2타 정점에서 공중 가르기를 하는 시점")]
    [SerializeField, Range(0f, 1f)] private float _airSlashTiming = 0.68f;

    [Header("공중에서 떨어지기 시작하는 시점")]
    [SerializeField, Range(0f, 1f)] private float _fallStartTiming = 0.88f;

    [Header("떨어지는 데 걸리는 시간")]
    [SerializeField, Min(0.05f)] private float _fallDuration = 0.35f;

    [Header("한 단계를 기다리는 최대 시간")]
    [SerializeField] private float _maxStepWaitTime = 5f;

    [Header("1타 강 공격 여부 : 대시 무적으로 피할 수 없다")]
    [SerializeField] private bool _isHeavyAttack = true;

    [Header("2타 X자 검기를 패링할 수 있는지 (켜면 빨강 예고 + 빨간 연기, 끄면 보라 예고·패링 불가). 가드는 둘 다 된다")]
    [SerializeField] private bool _isSwordWaveParryable;

    [Header("2타 X자 검기가 대시 무적을 무시하는지 여부")]
    [SerializeField] private bool _swordWaveIgnoresDashInvincibility;

    [Header("공중 가르기 검기 머티리얼")]
    [SerializeField] private Material _swordWaveMaterial;

    [Header("검기 뒤에 남는 연기 꼬리")]
    [SerializeField] private ParticleSystem _swordWaveSmokePrefab;

    [Header("검기 속도 (m/s), 반지름·가운데 두께 (m), 호 각도 (도)")]
    [SerializeField, Min(0f)] private float _swordWaveSpeed = 18f;

    [SerializeField, Min(0.1f)] private float _swordWaveRadius = 1.4f;
    [SerializeField, Min(0.05f)] private float _swordWaveThickness = 0.7f;
    [SerializeField, Range(10f, 300f)] private float _swordWaveArcAngle = 200f;

    [Header("X자 검기의 두 날이 엇갈리는 각도")]
    [SerializeField, Range(0f, 90f)] private float _crossAngle = 90f;

    [Header("검기가 플레이어를 지나 더 날아가는 거리")]
    [SerializeField, Min(0f)] private float _swordWaveExtraRange = 6f;

    [Header("받아쳐진 X자 검기가 부서지며 사라지기 시작할 때까지의 시간 (초, 게임 시간). 느린 연출 중이라 실제로는 더 길게 보인다")]
    [SerializeField, Min(0.01f)] private float _deflectedSwordWaveLifetime = 0.15f;

    [Header("검기를 겨누는 플레이어 몸 높이")]
    [SerializeField, Min(0f)] private float _aimHeight = 1f;

    [Header("착지할 때 터지는 먼지 VFX")]
    [SerializeField] private GameObject _landingEffectPrefab;

    [Header("효과음 : 도약하며 그어 올리기, X자 검기, 날아가는 검기(반복), 착지 (비워두면 없음)")]
    [SerializeField] private SoundCue _jumpTakeoffCue;

    [Header("효과음 : 뛰어오르는 소리 (그어 올리기와 같은 순간, 비워두면 없음)")]
    [SerializeField] private SoundCue _jumpCue;

    [SerializeField] private SoundCue _xSlashCue;
    [SerializeField] private SoundCue _swordWaveFlyCue;
    [SerializeField] private SoundCue _heavyLandingCue;

    [Header("X자 검기를 패링해 받아쳤을 때의 연출 : 멈춤 → 느린 연출·카메라 다가감 → 뒤로 빼기 → 검기가 사라지면 원래대로")]
    [SerializeField] private BossDeflectSlowMotion _deflectSlowMotion = new BossDeflectSlowMotion();

    /// <summary>
    /// 검기 피격 반경과 날아가며 커지는 배율, 사라지는 시간
    /// </summary>
    private const float SwordWaveHitRadius = 0.6f;

    private const float SwordWaveGrowScale = 1.3f;
    private const float SwordWaveFadeOutDuration = 0.3f;

    /// <summary>
    /// 보스 애니메이터 파라미터 해쉬값
    /// </summary>
    private static readonly int UseJumpAirSlashHash = Animator.StringToHash("UseJumpAirSlash");

    private static readonly int JumpAirSlashStateHash = Animator.StringToHash("JumpAirSlash");
    private static readonly int JumpOutStateHash = Animator.StringToHash("JumpOut");

    /// <summary>
    /// 검기를 칼을 그은 방향으로 눕히고, 정점 높이를 재기 위한 보스 검 트레일·골반 뼈
    /// </summary>
    private BossSwordTrail _swordTrail;

    private Transform _hips;

    /// <summary>
    /// 패턴을 시작할 때 보스 몸에 두르는 붉은 기운 (보스 루트에 BossRageAura 가 없으면 없음)
    /// </summary>
    private BossRageAura _rageAura;

    // 떨어지는 중이나 패턴 도중 끊겼을 때 땅으로 되돌릴 원래 높이
    private float _groundY;

    protected override void Awake()
    {
        base.Awake();

        if (BossMove != null)
        {
            _swordTrail = BossSwordTrail.FindRightHand(BossMove.transform);
            BossMove.TryGetComponent(out _rageAura);
        }

        if (Animator != null && Animator.isHuman)
            _hips = Animator.GetBoneTransform(HumanBodyBones.Hips);
    }

    // 받아친 검기는 패턴이 끝난 뒤에도 날아갈 수 있으므로, 연출은 패턴 실행과 따로 매 프레임 진행한다
    private void Update()
    {
        _deflectSlowMotion.Tick();
    }

    private void OnDisable()
    {
        _deflectSlowMotion.Stop();
    }

    protected override IEnumerator RunPattern()
    {
        BossMove.Stop();
        _groundY = BossMove.transform.position.y;

        // 점프·낙하 높이는 이 패턴이 직접 맞추므로, 그동안 BossMove 의 바닥 따라가기를 멈춘다
        BossMove.SetGroundFollowSuspended(true);

        // X자 검기 패턴을 알리는 붉은 기운 : 몸 전체가 웅웅 맥동하며 불씨가 피어오른다 (정해진 시간 뒤 스스로 꺼진다)
        if (_rageAura != null)
            _rageAura.Play();

        // 1타는 빨강 예고 : 몸을 돌리는 동안 칼날에 검붉은 섬광을 흘리고, 그어 올리기 직전에 패링 창을 연다
        BeginParryableStrike(_isHeavyAttack);

        yield return TurnToPlayer();

        Animator.SetTrigger(UseJumpAirSlashHash);

        yield return WaitForProgress(_upSlashTiming, true);

        PlaySound(_jumpTakeoffCue, BossMove.transform.position);
        PlaySound(_jumpCue, BossMove.transform.position);
        bool wasParried = EndParryableStrike();
        DealMeleeDamage(GetUpSlashCenter(BossMove.transform), _upSlashRadius, _isHeavyAttack, wasParried);

        // 2타 X자 검기 : 패링할 수 없으면 보라 예고(검보라 연기), 패링할 수 있으면 빨강 예고(칼날 섬광 + 빨간 연기)
        FlashWeapon(_isSwordWaveParryable ? BossTelegraphType.Parryable : BossTelegraphType.Unparryable,
            withSmoke: true);

        yield return WaitForProgress(_airSlashTiming, false);
        LaunchSwordWave();

        yield return WaitForProgress(_fallStartTiming, false);
        yield return FallToGround();
        yield return WaitWhileLanding();
    }

    private IEnumerator WaitWhileLanding()
    {
        float timeoutTime = Time.time + _maxStepWaitTime;

        while (Time.time < timeoutTime)
        {
            SetHeight(_groundY);

            bool isLanding = Animator.GetCurrentAnimatorStateInfo(0).shortNameHash == JumpOutStateHash
                             || Animator.IsInTransition(0);

            if (!isLanding) yield break;

            yield return null;
        }
    }

    protected override void CleanUp()
    {
        Animator.ResetTrigger(UseJumpAirSlashHash);

        SetHeight(_groundY);

        Animator.speed = 1f;
        BossMove.Stop();
        BossMove.SetGroundFollowSuspended(false);

        // 패턴이 끊기면 남은 기운도 바로 걷는다
        if (_rageAura != null)
            _rageAura.Stop();
    }

    private IEnumerator TurnToPlayer()
    {
        float endTime = Time.time + _turnDuration;

        while (Time.time < endTime)
        {
            BossMove.LookAtPlayer();
            yield return null;
        }
    }

    // timing 까지 기다린다. isParryableStrike 면 그동안 타격까지 남은 시간에 맞춰 패링 창을 연다
    private IEnumerator WaitForProgress(float timing, bool isParryableStrike)
    {
        float timeoutTime = Time.time + _maxStepWaitTime;

        while (Time.time < timeoutTime)
        {
            if (isParryableStrike && TryGetSecondsToTiming(JumpAirSlashStateHash, timing, out float secondsToImpact))
                TickParryableStrike(secondsToImpact);

            AnimatorStateInfo stateInfo = Animator.GetCurrentAnimatorStateInfo(0);

            if (stateInfo.shortNameHash == JumpAirSlashStateHash && stateInfo.normalizedTime >= timing) yield break;

            yield return null;
        }
    }

    private IEnumerator FallToGround()
    {
        Transform bossTransform = BossMove.transform;
        float apexHipsOffset = (_hips != null) ? _hips.position.y - bossTransform.position.y : 0f;

        Animator.CrossFade(JumpOutStateHash, 0f, 0, 0f);
        Animator.Update(0f);

        float landingHipsOffset = (_hips != null) ? _hips.position.y - bossTransform.position.y : 0f;
        float startY = _groundY + Mathf.Max(0f, apexHipsOffset - landingHipsOffset);

        // 공중에서 앞으로 나아갔을 수 있으므로, 뛰어오른 자리가 아닌 지금 자리 아래 바닥으로 내려앉는다
        Vector3 landingPosition = bossTransform.position;
        landingPosition.y = _groundY;

        if (BossMove.TryGetGroundHeight(landingPosition, out float landingGroundY))
            _groundY = landingGroundY;

        Animator.speed = 0f;
        SetHeight(startY);

        float elapsed = 0f;

        while (elapsed < _fallDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / _fallDuration);

            SetHeight(Mathf.Lerp(startY, _groundY, t * t));
            yield return null;
        }

        SetHeight(_groundY);
        Animator.speed = 1f;

        PlayLandingEffect();
    }

    private void SetHeight(float y)
    {
        Transform bossTransform = BossMove.transform;
        Vector3 position = bossTransform.position;
        position.y = y;
        bossTransform.position = position;
    }

    // 1타 그어 올리기 피격 판정 중심
    private Vector3 GetUpSlashCenter(Transform bossTransform)
    {
        return bossTransform.position + Vector3.up * _upSlashHeight + bossTransform.forward * _upSlashForward;
    }

    private void LaunchSwordWave()
    {
        if (_swordWaveMaterial == null) return;

        Transform bossTransform = BossMove.transform;
        Vector3 origin = (_swordTrail != null) ? _swordTrail.TipPosition : bossTransform.position + Vector3.up * 3f;
        Vector3 target = origin + bossTransform.forward * 5f + Vector3.down * 2f;

        if (BossMove.TryGetPlayerPosition(out Vector3 playerPosition))
            target = playerPosition + Vector3.up * _aimHeight;

        Vector3 toTarget = target - origin;
        Vector3 direction = (toTarget.sqrMagnitude > Mathf.Epsilon) ? toTarget.normalized : bossTransform.forward;

        var settings = new BossSwordWaveSettings(
            GetDamage(),
            _swordWaveSpeed,
            toTarget.magnitude + _swordWaveExtraRange,
            _swordWaveRadius,
            _swordWaveThickness,
            _swordWaveArcAngle,
            SwordWaveHitRadius,
            SwordWaveGrowScale,
            SwordWaveFadeOutDuration,
            _swordWaveIgnoresDashInvincibility,
            false,
            _groundY,
            _isSwordWaveParryable,
            _deflectedSwordWaveLifetime
        );

        PlaySound(_xSlashCue, origin);

        if (_crossAngle <= 0f)
        {
            var singleWave = BossSwordWave.Spawn(_swordWaveMaterial, _swordWaveSmokePrefab, null, origin,
                direction, GetSwordWaveRotation(direction), settings);
            _deflectSlowMotion.Track(singleWave);
            PlaySoundFollow(_swordWaveFlyCue, singleWave.transform);
            return;
        }

        var upright = Quaternion.LookRotation(direction, Vector3.Cross(direction, Vector3.up));
        float half = _crossAngle * 0.5f;

        // 두 날은 함께 날아가므로 날아가는 소리는 한 번만 붙인다
        var wave = BossSwordWave.Spawn(_swordWaveMaterial, _swordWaveSmokePrefab, null, origin, direction,
            Quaternion.AngleAxis(half, direction) * upright, settings);
        var crossWave = BossSwordWave.Spawn(_swordWaveMaterial, null, null, origin, direction,
            Quaternion.AngleAxis(-half, direction) * upright, settings);
        _deflectSlowMotion.Track(wave);
        _deflectSlowMotion.Track(crossWave);
        PlaySoundFollow(_swordWaveFlyCue, wave.transform);
    }

    private Quaternion GetSwordWaveRotation(Vector3 direction)
    {
        if (_swordTrail != null && _swordTrail.TryGetSwingDirection(out Vector3 swingDirection))
        {
            var spread = Vector3.ProjectOnPlane(swingDirection, direction);

            if (spread.sqrMagnitude > Mathf.Epsilon)
                return Quaternion.LookRotation(direction, Vector3.Cross(direction, spread.normalized));
        }

        return Quaternion.LookRotation(direction, Vector3.Cross(direction, Vector3.up));
    }

    private void PlayLandingEffect()
    {
        Transform bossTransform = BossMove.transform;
        PlaySound(_heavyLandingCue, bossTransform.position);

        if (_landingEffectPrefab == null) return;

        Instantiate(_landingEffectPrefab, bossTransform.position, bossTransform.rotation);
    }

    private float GetDamage()
    {
        return (PatternData != null) ? PatternData.Damage : 0f;
    }

    private void OnDrawGizmosSelected()
    {
        Transform bossTransform = (BossMove != null) ? BossMove.transform : transform;

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(GetUpSlashCenter(bossTransform), _upSlashRadius);
    }
}