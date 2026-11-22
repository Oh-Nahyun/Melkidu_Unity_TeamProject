using System.Collections;
using System.Collections.Generic;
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

    [Header("대시 무적 중인 플레이어도 맞힐지 여부")]
    [SerializeField] private bool _ignoresDashInvincibility;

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

    [Header("검기를 겨누는 플레이어 몸 높이")]
    [SerializeField, Min(0f)] private float _aimHeight = 1f;

    [Header("착지할 때 터지는 먼지 VFX")]
    [SerializeField] private GameObject _landingEffectPrefab;

    [Header("효과음 : 도약하며 그어 올리기, X자 검기, 날아가는 검기(반복), 착지")]
    [SerializeField] private SoundCue _jumpTakeoffCue;

    [SerializeField] private SoundCue _xSlashCue;
    [SerializeField] private SoundCue _swordWaveFlyCue;
    [SerializeField] private SoundCue _heavyLandingCue;

    /// <summary>
    /// 피격 판정 대상 레이어와 결과 버퍼
    /// </summary>
    private static readonly int TargetLayerMask = 1 << Layers.Player;

    private const int HitBufferSize = 8;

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

    private readonly Collider[] _hitColliders = new Collider[HitBufferSize];
    private readonly List<IDamageable> _damagedTargets = new List<IDamageable>();

    /// <summary>
    /// 검기를 칼을 그은 방향으로 눕히고, 정점 높이를 재기 위한 보스 검 트레일·골반 뼈
    /// </summary>
    private BossSwordTrail _swordTrail;

    private Transform _hips;

    // 떨어지는 중 땅으로 되돌릴 원래 높이와 패턴 도중 끊겼을 때 되돌리기 위한 여부
    private float _groundY;
    private bool _isAirborne;

    protected override void Awake()
    {
        base.Awake();

        if (BossMove != null)
            _swordTrail = BossSwordTrail.FindRightHand(BossMove.transform);

        if (Animator != null && Animator.isHuman)
            _hips = Animator.GetBoneTransform(HumanBodyBones.Hips);
    }

    protected override IEnumerator RunPattern()
    {
        BossMove.Stop();
        _groundY = BossMove.transform.position.y;

        // 1타는 빨강 예고 : 몸을 돌리는 동안 칼날에 검붉은 섬광을 흘리고, 그어 올리기 직전에 패링 창을 연다
        BeginParryableStrike();

        yield return TurnToPlayer();

        Animator.SetTrigger(UseJumpAirSlashHash);

        yield return WaitForProgress(_upSlashTiming, true);

        PlaySound(_jumpTakeoffCue, BossMove.transform.position);
        bool wasParried = EndParryableStrike();

        if (!wasParried)
            DealUpSlashDamage();

        // 2타 X자 검기는 보라 예고 : 정점으로 솟구치는 동안 검에 검보라 연기를 감는다
        FlashWeapon(BossTelegraphType.Unparryable);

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
        _isAirborne = false;

        Animator.speed = 1f;
        BossMove.Stop();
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

        _isAirborne = true;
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
        _isAirborne = false;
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

    private void DealUpSlashDamage()
    {
        Transform bossTransform = BossMove.transform;
        Vector3 center = bossTransform.position + Vector3.up * _upSlashHeight + bossTransform.forward * _upSlashForward;

        int hitCount = Physics.OverlapSphereNonAlloc(center, _upSlashRadius, _hitColliders, TargetLayerMask,
            QueryTriggerInteraction.Ignore);

        _damagedTargets.Clear();

        for (int i = 0; i < hitCount; i++)
        {
            Collider hit = _hitColliders[i];
            IDamageable damageable = hit.GetComponentInParent<IDamageable>();

            if (damageable == null || _damagedTargets.Contains(damageable)) continue;

            _damagedTargets.Add(damageable);
            damageable.TakeDamage(new DamageInfo(GetDamage(), hit.bounds.center, bossTransform.forward, false,
                _ignoresDashInvincibility, isParryable: true));
        }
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
            _ignoresDashInvincibility,
            false,
            _groundY
        );

        PlaySound(_xSlashCue, origin);

        if (_crossAngle <= 0f)
        {
            var singleWave = BossSwordWave.Spawn(_swordWaveMaterial, _swordWaveSmokePrefab, null, origin,
                direction, GetSwordWaveRotation(direction), settings);
            PlaySoundFollow(_swordWaveFlyCue, singleWave.transform);
            return;
        }

        var upright = Quaternion.LookRotation(direction, Vector3.Cross(direction, Vector3.up));
        float half = _crossAngle * 0.5f;

        // 두 날은 함께 날아가므로 날아가는 소리는 한 번만 붙인다
        var wave = BossSwordWave.Spawn(_swordWaveMaterial, _swordWaveSmokePrefab, null, origin, direction,
            Quaternion.AngleAxis(half, direction) * upright, settings);
        BossSwordWave.Spawn(_swordWaveMaterial, null, null, origin, direction,
            Quaternion.AngleAxis(-half, direction) * upright, settings);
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
        Gizmos.DrawWireSphere(
            bossTransform.position + Vector3.up * _upSlashHeight + bossTransform.forward * _upSlashForward,
            _upSlashRadius);
    }
}