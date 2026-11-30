using System.Collections;
using UnityEngine;

public class BossDashComboPattern : BossPatternBase
{
    [Header("돌진을 멈추는 플레이어와의 거리")]
    [SerializeField, Min(0f)] private float _dashStopDistance = 3f;

    [Header("연속 공격 중 플레이어를 바라볼지 여부")]
    [SerializeField] private bool _lookAtPlayerWhileAttacking = true;

    [Header("한 단계(돌진·공격·착지)를 기다리는 최대 시간")]
    [SerializeField] private float _maxStepWaitTime = 5f;

    [Header("검기 머티리얼 (Boss/SwordWave 셰이더). 비워두면 검기를 날리지 않는다")]
    [SerializeField] private Material _swordWaveMaterial;

    [Header("검기 뒤에 남는 검은 연기 꼬리 (비워두면 없음. 반복, World 시뮬레이션, Stop Action = Destroy)")]
    [SerializeField] private ParticleSystem _swordWaveSmokePrefab;

    [Header("검기를 세워서 땅을 그으며 날릴지 여부 (끄면 검을 그은 방향으로 눕혀서 날린다)")]
    [SerializeField] private bool _swordWaveGroundSlash = true;

    [Header("땅을 긋는 검기가 바닥에 남기는 흙먼지 (비워두면 없음. 반복, World 시뮬레이션, Stop Action = Destroy)")]
    [SerializeField] private ParticleSystem _swordWaveGroundScrapePrefab;

    [Header("공중 연속 공격 중 검기를 날리는 시점 (AirAttackCombo 정규화 시간, 오름차순)")]
    [SerializeField] private float[] _swordWaveTimings = { 0.08f, 0.25f, 0.41f, 0.57f };

    [Header("검을 그은 방향을 알 수 없을 때 검기를 진행 축으로 기울이는 각도 (도). 시점 순서대로 쓰고 모자라면 0")]
    [SerializeField] private float[] _swordWaveRolls = { -18f, 22f, -12f, 8f };

    [Header("검기가 나오는 높이 (m)")]
    [SerializeField] private float _swordWaveHeight = 1.1f;

    [Header("검기가 나오는 보스 앞 거리 (m)")]
    [SerializeField] private float _swordWaveForwardOffset = 1f;

    [Header("검기 속도 (m/s)")]
    [SerializeField, Min(0f)] private float _swordWaveSpeed = 16f;

    [Header("검기 사거리 (m)")]
    [SerializeField, Min(0f)] private float _swordWaveRange = 16f;

    [Header("검기 호의 반지름 (m)")]
    [SerializeField, Min(0.1f)] private float _swordWaveRadius = 1.5f;

    [Header("검기 가운데 두께 (m). 양 끝으로 갈수록 가늘어진다")]
    [SerializeField, Min(0.05f)] private float _swordWaveThickness = 0.75f;

    [Header("검기 호의 각도 (도). 클수록 양 끝이 뒤로 오므라든다")]
    [SerializeField, Range(10f, 300f)] private float _swordWaveArcAngle = 190f;

    [Header("검기 앞쪽 가장자리의 피격 반경 (m)")]
    [SerializeField, Min(0f)] private float _swordWaveHitRadius = 0.5f;

    [Header("사거리 끝에서의 검기 크기 배율")]
    [SerializeField, Min(0.1f)] private float _swordWaveGrowScale = 1.5f;

    [Header("검기가 사라지는 시간 (초)")]
    [SerializeField, Min(0f)] private float _swordWaveFadeOutDuration = 0.15f;

    [Header("패링으로 튕겨 낸 검기가 되날아가다 부서지며 사라지기 시작할 때까지의 시간 (초)")]
    [SerializeField, Min(0.01f)] private float _deflectedSwordWaveLifetime = 0.25f;

    [Header("검기가 대시 무적을 무시하는지 여부")]
    [SerializeField] private bool _swordWaveIgnoresDashInvincibility;

    [Header("효과음 : 돌진 (패턴을 시작할 때 보스를 따라다니며 낸다, 비워두면 없음)")]
    [SerializeField] private SoundCue _dashRushCue;

    [Header("효과음 : 검기 발사. 시점 순서대로 검기마다 다른 소리를 쓰고, 모자라면 마지막 소리를 쓴다")]
    [SerializeField] private SoundCue[] _swordWaveLaunchCues;

    [Header("효과음 : 날아가는 검기(반복), 땅을 긋는 검기 (비워두면 없음)")]
    [SerializeField] private SoundCue _swordWaveFlyCue;

    [SerializeField] private SoundCue _groundCrackCue;

    [Header("효과음 : 공중으로 뛰어오를 때와 그 시점 (AirAttackCombo 정규화 시간)")]
    [SerializeField] private SoundCue _risingCue;

    [SerializeField, Range(0f, 1f)] private float _risingSoundTiming = 0.08f;

    [Header("효과음 : 검기를 다 날린 뒤 공중에서 내리꽂듯 돌진할 때와 그 시점 (AirAttackCombo 정규화 시간)")]
    [SerializeField] private SoundCue _airChargeCue;

    [SerializeField, Range(0f, 1f)] private float _airChargeSoundTiming = 0.71f;

    [Header("효과음 : 착지 (착지 동작 JumpOut 으로 넘어갈 때)")]
    [SerializeField] private SoundCue _landingCue;

    /// <summary>
    /// 보스 애니메이터 파라미터 해쉬값
    /// </summary>
    private static readonly int UseDashComboHash = Animator.StringToHash("UseDashCombo");

    private static readonly int UseAirAttackComboHash = Animator.StringToHash("UseAirAttackCombo");
    private static readonly int AirAttackComboStateHash = Animator.StringToHash("AirAttackCombo");
    private static readonly int JumpOutStateHash = Animator.StringToHash("JumpOut");

    /// <summary>
    /// 땅을 긋는 검기의 바닥 높이를 찾는 레이 대상 레이어. 테스트 씬 바닥처럼 Default 레이어인 바닥도 포함한다
    /// </summary>
    private static readonly int GroundLayerMask = (1 << Layers.Ground) | (1 << Layers.Environment) | 1;

    /// <summary>
    /// 바닥 확인 레이를 쏘기 시작하는 보스 발밑 위 높이와 최대 거리 (m)
    /// </summary>
    private const float GroundCheckStartHeight = 0.5f;

    private const float GroundCheckDistance = 20f;

    /// <summary>
    /// 검기를 검을 그은 방향으로 눕히기 위해 휘두른 방향을 알려 주는 보스 검 트레일
    /// </summary>
    private BossSwordTrail _swordTrail;

    protected override void Awake()
    {
        base.Awake();

        if (BossMove != null)
            _swordTrail = BossSwordTrail.FindRightHand(BossMove.transform);
    }

    protected override IEnumerator RunPattern()
    {
        BossMove.Stop();

        Animator.SetTrigger(UseDashComboHash);
        PlaySoundFollow(_dashRushCue, BossMove.transform);

        yield return DashUntilArrived();
        Animator.SetTrigger(UseAirAttackComboHash);

        // 빨강 예고 : 검기는 패링할 수 있다. 닿는 순간 패링하면 보스 쪽으로 튕겨 나가고, 원거리 공격이라 패링 누적은 오르지 않는다
        FlashWeapon(BossTelegraphType.Parryable);

        yield return WaitUntilState(AirAttackComboStateHash, false);

        yield return WaitAirComboWithSwordWaves();

        PlaySound(_landingCue, BossMove.transform.position);

        yield return WaitUntilCurrentState(JumpOutStateHash);
        yield return WaitWhileState(JumpOutStateHash);
    }

    protected override void CleanUp()
    {
        Animator.ResetTrigger(UseDashComboHash);
        Animator.ResetTrigger(UseAirAttackComboHash);
        BossMove.Stop();
    }

    private IEnumerator DashUntilArrived()
    {
        float timeoutTime = Time.time + _maxStepWaitTime;

        while (!BossMove.Dash(_dashStopDistance) && Time.time < timeoutTime)
        {
            yield return null;
        }
    }

    // 공중 연속 공격이 끝나 착지(JumpOut)로 넘어갈 때까지 기다리며, 뛰어오를 때와 공중 돌진할 때 소리를 내고 정해진 시점마다 플레이어 쪽으로 검기를 날린다
    private IEnumerator WaitAirComboWithSwordWaves()
    {
        float timeoutTime = Time.time + _maxStepWaitTime;
        int nextWaveIndex = 0;
        bool hasPlayedRising = false;
        bool hasPlayedAirCharge = false;

        while (!IsInState(JumpOutStateHash) && Time.time < timeoutTime)
        {
            if (_lookAtPlayerWhileAttacking)
            {
                BossMove.LookAtPlayer();
            }

            AnimatorStateInfo stateInfo = Animator.GetCurrentAnimatorStateInfo(0);

            if (stateInfo.shortNameHash == AirAttackComboStateHash)
            {
                if (!hasPlayedRising && stateInfo.normalizedTime >= _risingSoundTiming)
                {
                    PlaySound(_risingCue, BossMove.transform.position);
                    hasPlayedRising = true;
                }

                if (!hasPlayedAirCharge && stateInfo.normalizedTime >= _airChargeSoundTiming)
                {
                    PlaySoundFollow(_airChargeCue, BossMove.transform);
                    hasPlayedAirCharge = true;
                }

                while (nextWaveIndex < _swordWaveTimings.Length && stateInfo.normalizedTime >= _swordWaveTimings[nextWaveIndex])
                {
                    LaunchSwordWave(nextWaveIndex);
                    nextWaveIndex++;
                }
            }

            yield return null;
        }
    }

    private void LaunchSwordWave(int waveIndex)
    {
        if (_swordWaveMaterial == null) return;

        Transform bossTransform = BossMove.transform;
        Vector3 direction = bossTransform.forward;

        if (BossMove.TryGetPlayerPosition(out Vector3 playerPosition))
        {
            var toPlayer = Vector3.ProjectOnPlane(playerPosition - bossTransform.position, Vector3.up);

            if (toPlayer.sqrMagnitude > Mathf.Epsilon)
                direction = toPlayer.normalized;
        }

        Vector3 position = bossTransform.position + Vector3.up * _swordWaveHeight + direction * _swordWaveForwardOffset;
        Quaternion rotation = GetSwordWaveRotation(waveIndex, direction);

        var settings = new BossSwordWaveSettings(
            GetDamage(),
            _swordWaveSpeed,
            _swordWaveRange,
            _swordWaveRadius,
            _swordWaveThickness,
            _swordWaveArcAngle,
            _swordWaveHitRadius,
            _swordWaveGrowScale,
            _swordWaveFadeOutDuration,
            _swordWaveIgnoresDashInvincibility,
            _swordWaveGroundSlash,
            FindGroundY(bossTransform.position),
            deflectedLifetime: _deflectedSwordWaveLifetime
        );

        var wave = BossSwordWave.Spawn(
            _swordWaveMaterial,
            _swordWaveSmokePrefab,
            _swordWaveGroundScrapePrefab,
            position,
            direction,
            rotation,
            settings
        );

        PlaySound(GetSwordWaveLaunchCue(waveIndex), position);
        PlaySoundFollow(_swordWaveFlyCue, wave.transform);

        if (_swordWaveGroundSlash)
            PlaySoundFollow(_groundCrackCue, wave.transform);
    }

    // waveIndex 번째 검기의 발사 소리. 목록보다 검기가 많으면 마지막 소리를 쓴다
    private SoundCue GetSwordWaveLaunchCue(int waveIndex)
    {
        if (_swordWaveLaunchCues == null || _swordWaveLaunchCues.Length == 0) return null;

        return _swordWaveLaunchCues[Mathf.Min(waveIndex, _swordWaveLaunchCues.Length - 1)];
    }

    // 공중에서 휘둘러도 검기가 땅을 긋도록, 보스 아래 바닥 높이를 찾는다. 바닥을 못 찾으면 보스 발밑 높이를 쓴다
    private static float FindGroundY(Vector3 bossPosition)
    {
        Vector3 origin = bossPosition + Vector3.up * GroundCheckStartHeight;

        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, GroundCheckDistance, GroundLayerMask,
                QueryTriggerInteraction.Ignore))
        {
            return hit.point.y;
        }

        return bossPosition.y;
    }

    // 검기의 호가 방금 검을 그은 선을 따라 펼쳐지도록 진행 축으로 돌린다.
    // 그은 방향을 알 수 없으면 정해 둔 기울기를 쓴다
    private Quaternion GetSwordWaveRotation(int waveIndex, Vector3 direction)
    {
        if (_swordTrail != null && _swordTrail.TryGetSwingDirection(out Vector3 swingDirection))
        {
            // 진행 방향 성분을 빼고 남은 방향이 호가 펼쳐지는 방향(오른쪽)이 된다
            var spread = Vector3.ProjectOnPlane(swingDirection, direction);

            if (spread.sqrMagnitude > Mathf.Epsilon)
            {
                var up = Vector3.Cross(direction, spread.normalized);

                // 호는 좌우 대칭이라 위아래를 뒤집어도 같은 선이므로, 위쪽이 하늘을 향하게 맞춘다
                if (up.y < 0f)
                    up = -up;

                return Quaternion.LookRotation(direction, up);
            }
        }

        float roll = (waveIndex < _swordWaveRolls.Length) ? _swordWaveRolls[waveIndex] : 0f;

        return Quaternion.LookRotation(direction, Vector3.up) * Quaternion.Euler(0f, 0f, roll);
    }

    private float GetDamage()
    {
        return (PatternData != null) ? PatternData.Damage : 0f;
    }

    private IEnumerator WaitUntilCurrentState(int stateHash)
    {
        float timeoutTime = Time.time + _maxStepWaitTime;

        while (Animator.GetCurrentAnimatorStateInfo(0).shortNameHash != stateHash && Time.time < timeoutTime)
        {
            yield return null;
        }
    }

    private IEnumerator WaitUntilState(int stateHash, bool lookAtPlayer)
    {
        float timeoutTime = Time.time + _maxStepWaitTime;

        while (!IsInState(stateHash) && Time.time < timeoutTime)
        {
            if (lookAtPlayer)
            {
                BossMove.LookAtPlayer();
            }

            yield return null;
        }
    }

    private IEnumerator WaitWhileState(int stateHash)
    {
        float timeoutTime = Time.time + _maxStepWaitTime;

        while (Animator.GetCurrentAnimatorStateInfo(0).shortNameHash == stateHash
               && !Animator.IsInTransition(0)
               && Time.time < timeoutTime)
        {
            yield return null;
        }
    }

    private bool IsInState(int stateHash)
    {
        if (Animator.GetCurrentAnimatorStateInfo(0).shortNameHash == stateHash) return true;

        return Animator.IsInTransition(0) && Animator.GetNextAnimatorStateInfo(0).shortNameHash == stateHash;
    }
}