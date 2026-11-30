using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BossDodgeSwordThrowPattern : BossPatternBase
{
    [Header("오른손에 든 검")]
    [SerializeField] private GameObject _rightHandSword;

    [Header("오른손 던지기 애니메이션에서 검을 놓는 시점")]
    [SerializeField, Range(0f, 1f)] private float _rightReleaseTiming = 0.1f;

    [Header("왼손에 든 검")]
    [SerializeField] private GameObject _leftHandSword;

    [Header("왼손 던지기 애니메이션에서 검을 놓는 시점")]
    [SerializeField, Range(0f, 1f)] private float _leftReleaseTiming = 0.1f;

    [Header("검 속도")]
    [SerializeField, Min(0f)] private float _swordSpeed = 18f;

    [Header("검 최대 사거리")]
    [SerializeField, Min(0f)] private float _swordRange = 25f;

    [Header("빗나간 검이 플레이어를 지나 더 날아가는 거리 (m). 이만큼 지나면 그 자리에서 사라진다 (사거리보다 멀리는 안 간다)")]
    [SerializeField, Min(0f)] private float _swordMissOvershoot = 3f;

    [Header("검 피격 판정 반지름")]
    [SerializeField, Min(0f)] private float _swordHitRadius = 0.5f;

    [Header("검이 날아가며 도는 속도")]
    [SerializeField] private float _swordSpinSpeed = 1350f;

    [Header("검을 바닥과 평행하게 눕히는 외형 회전값")]
    [SerializeField] private Vector3 _swordFlatRotationEuler = new Vector3(0f, 0f, 90f);

    [Header("조준할 플레이어 몸 높이")]
    [SerializeField, Min(0f)] private float _aimHeight = 1f;

    [Header("대시 무적 중인 플레이어도 맞힐지 여부")]
    [SerializeField] private bool _ignoresDashInvincibility;

    [Header("한 단계(회피·던지기)를 기다리는 최대 시간")]
    [SerializeField] private float _maxStepWaitTime = 5f;

    [Header("날아가는 검의 칼끝 빛 꼬리 머티리얼 (Boss/GlowTrail 셰이더). 비워두면 없음")]
    [SerializeField] private Material _swordTipTrailMaterial;

    [Header("칼끝 빛 꼬리가 남는 시간 (초)")]
    [SerializeField, Min(0f)] private float _swordTipTrailTime = 0.18f;

    [Header("칼끝 빛 꼬리 폭 (m)")]
    [SerializeField, Min(0f)] private float _swordTipTrailWidth = 0.18f;

    [Header("날아가는 검 뒤에 남는 검은 연기 꼬리 (비워두면 없음. 반복, World 시뮬레이션, Stop Action = Destroy)")]
    [SerializeField] private ParticleSystem _swordSmokeTrailPrefab;

    [Header("검이 사라지고 다시 생겨날 때 쓰는 디졸브 머티리얼 (Elite/DissolveLit 셰이더, 예: M_BossSwordDissolve). 비워두면 바로 사라지고 나타난다")]
    [SerializeField] private Material _swordDissolveMaterial;

    [Header("던진 검이 가장자리부터 타들어 가며 사라지는 시간 (초)")]
    [SerializeField, Min(0f)] private float _swordVanishDuration = 0.35f;

    [Header("던진 검이 사라지기 시작한 뒤 손에 검이 생겨나기 시작할 때까지의 시간 (초)")]
    [SerializeField, Min(0f)] private float _swordReturnDelay = 0.2f;

    [Header("손에 검이 생겨나는 시간 (초)")]
    [SerializeField, Min(0f)] private float _swordAppearDuration = 0.35f;

    [Header("던진 검이 사라진 자리에서 터지는 VFX (비워두면 없음, 예: VFX_BossSwordAppear)")]
    [SerializeField] private GameObject _swordVanishEffectPrefab;

    [Header("손에 검이 생겨날 때 검을 따라 피어나는 VFX (비워두면 없음, 예: VFX_BossSwordAppear)")]
    [SerializeField] private GameObject _swordAppearEffectPrefab;

    [Header("사라짐 · 생겨남 VFX 를 지우기까지의 시간 (초)")]
    [SerializeField, Min(0.1f)] private float _swordEffectLifetime = 2f;

    [Header("효과음 : 검 던지기, 날아가는 검(검을 따라간다). 던지는 순서대로(오른손, 왼손) 쓰고 모자라면 마지막 소리를 쓴다. 회피음은 BossSound 가 낸다")]
    [SerializeField] private SoundCue[] _swordThrowCues;

    [SerializeField] private SoundCue[] _thrownSwordSpinCues;

    [Header("검이 사라질 때 날아가는 소리를 줄이며 끄는 시간 (초)")]
    [SerializeField, Min(0f)] private float _thrownSwordSpinFadeTime = 0.1f;

    /// <summary>
    /// 회피 방향 검사에 쓰는 장애물 레이어
    /// </summary>
    private static readonly int ObstacleLayerMask = (1 << Layers.Environment) | (1 << Layers.Barrier);

    /// <summary>
    /// 보스 애니메이터 파라미터 해쉬값
    /// </summary>
    private static readonly int UseSwordThrowHash = Animator.StringToHash("UseSwordThrow");

    private static readonly int IsDualSwordThrowHash = Animator.StringToHash("IsDualSwordThrow");
    private static readonly int SwordThrowRightStateHash = Animator.StringToHash("SwordThrowRight");
    private static readonly int SwordThrowLeftStateHash = Animator.StringToHash("SwordThrowLeft");

    /// <summary>
    /// 보스 컨트롤러 클래스
    /// </summary>
    private BossController _bossController;

    /// <summary>
    /// 던져서 아직 날아가는 중인 검 (손에 든 검 → 던진 검). 던진 검이 사라져야 손에 다시 나타난다
    /// </summary>
    private readonly Dictionary<GameObject, BossThrownSword> _flyingSwords = new Dictionary<GameObject, BossThrownSword>();

    /// <summary>
    /// 손에 든 검마다 다시 생겨나기를 기다리거나 생겨나는 중인 코루틴
    /// </summary>
    private readonly Dictionary<GameObject, Coroutine> _returnRoutines = new Dictionary<GameObject, Coroutine>();

    /// <summary>
    /// 손에 든 검마다 생겨나는 동안 바꿔 둔 디졸브 외형. 끝나거나 끊기면 원래 머티리얼로 되돌린다
    /// </summary>
    private readonly Dictionary<GameObject, BossSwordDissolver> _appearingSwords =
        new Dictionary<GameObject, BossSwordDissolver>();

    protected override void Awake()
    {
        base.Awake();
        _bossController = GetComponentInParent<BossController>();
    }

    // 꺼질 때는 기다리던 연출을 멈추고 손에 검을 바로 되돌린다
    private void OnDisable()
    {
        foreach (Coroutine routine in _returnRoutines.Values)
        {
            if (routine != null)
                StopCoroutine(routine);
        }

        _returnRoutines.Clear();
        _flyingSwords.Clear();

        foreach (BossSwordDissolver dissolver in _appearingSwords.Values)
        {
            dissolver.Restore();
        }

        _appearingSwords.Clear();

        SetHeldSwordVisible(_rightHandSword, true);
        SetHeldSwordVisible(_leftHandSword, IsPhase2());
    }

    // 회피로 시작하는 패턴이라, 방금 회피했으면 (회피 대기 시간 안이면) 뽑히지 않는다
    public override bool CanStart => BossMove.IsDodgeReady;

    protected override IEnumerator RunPattern()
    {
        BossMove.Stop();

        yield return DodgeAway();

        bool isDualThrow = IsPhase2();

        Animator.SetBool(IsDualSwordThrowHash, isDualThrow);
        Animator.SetTrigger(UseSwordThrowHash);

        yield return ThrowAt(SwordThrowRightStateHash, _rightReleaseTiming, _rightHandSword, HumanBodyBones.RightHand, 0);

        if (isDualThrow)
        {
            GameObject leftSword = (_leftHandSword != null) ? _leftHandSword : _rightHandSword;

            yield return ThrowAt(SwordThrowLeftStateHash, _leftReleaseTiming, leftSword, HumanBodyBones.LeftHand, 1);
        }

        yield return WaitWhileState(isDualThrow ? SwordThrowLeftStateHash : SwordThrowRightStateHash);
    }

    protected override void CleanUp()
    {
        Animator.ResetTrigger(UseSwordThrowHash);
        Animator.SetBool(IsDualSwordThrowHash, false);
        BossMove.Stop();

        // 아직 날아가는 검은 사라질 때 손에 돌아온다. 던지지 못하고 끝난 검만 지금 되돌린다
        ReturnIfNotFlying(_rightHandSword);
        ReturnIfNotFlying(_leftHandSword);

        // 왼손 검은 2페이즈에 각성하면서 나타나므로, 1페이즈에는 다시 보이지 않게 둔다
        if (!IsPhase2())
            SetHeldSwordVisible(_leftHandSword, false);
    }

    // 연출(사망 연출 등)이 시작될 때 부른다. 날아가던 검을 없애고 다시 생겨나기를 기다리던 · 생겨나던 검을 바로 다 보이게 해,
    // 연출 도중 손에 검이 없다가 갑자기 생겨나지 않게 한다 (왼손 검은 2페이즈일 때만)
    public void RestoreHeldSwordsNow()
    {
        foreach (Coroutine routine in _returnRoutines.Values)
        {
            if (routine != null)
                StopCoroutine(routine);
        }

        _returnRoutines.Clear();

        foreach (BossSwordDissolver dissolver in _appearingSwords.Values)
        {
            dissolver.Restore();
        }

        _appearingSwords.Clear();

        foreach (BossThrownSword thrownSword in _flyingSwords.Values)
        {
            if (thrownSword != null)
                Destroy(thrownSword.gameObject);
        }

        _flyingSwords.Clear();

        if (_rightHandSword != null)
            _rightHandSword.SetActive(true);

        if (_leftHandSword != null && IsPhase2())
            _leftHandSword.SetActive(true);
    }

    private void ReturnIfNotFlying(GameObject heldSword)
    {
        if (heldSword == null || _flyingSwords.ContainsKey(heldSword)) return;

        StartReturn(heldSword, 0f);
    }

    // 던진 검이 사라지기 시작하면(던진 검 쪽에서 디졸브로 사라진다), 잠시 뒤 손에 검을 생겨나게 한다
    private void HandleThrownSwordVanished(GameObject heldSword, Vector3 position)
    {
        _flyingSwords.Remove(heldSword);
        PlaySwordEffect(_swordVanishEffectPrefab, position, null);
        StartReturn(heldSword, _swordReturnDelay);
    }

    // 검 VFX 를 position 에 띄우고 잠시 뒤 지운다. parent 가 있으면 그 검을 따라 움직인다
    private void PlaySwordEffect(GameObject effectPrefab, Vector3 position, Transform parent)
    {
        if (effectPrefab == null) return;

        GameObject effect = Instantiate(effectPrefab, position, Quaternion.identity, parent);
        Destroy(effect, _swordEffectLifetime);
    }

    // 검 메시의 가운데 (손잡이 쪽 기준점이 아니라 칼날 가운데에서 VFX 가 피어나게)
    private static Vector3 GetSwordCenter(GameObject sword)
    {
        MeshRenderer swordRenderer = sword.GetComponentInChildren<MeshRenderer>();
        return (swordRenderer != null) ? swordRenderer.bounds.center : sword.transform.position;
    }

    private void StartReturn(GameObject heldSword, float delay)
    {
        if (!CanReturn(heldSword)) return;

        // 꺼져 있어 코루틴을 돌릴 수 없으면 연출 없이 바로 되돌린다
        if (!isActiveAndEnabled)
        {
            heldSword.SetActive(true);
            return;
        }

        if (_returnRoutines.TryGetValue(heldSword, out Coroutine previous) && previous != null)
            StopCoroutine(previous);

        _returnRoutines[heldSword] = StartCoroutine(AppearSword(heldSword, delay));
    }

    // 이미 보이는 검이나 1페이즈의 왼손 검은 되돌리지 않는다
    private bool CanReturn(GameObject heldSword)
    {
        if (heldSword == null || heldSword.activeSelf) return false;

        return heldSword != _leftHandSword || IsPhase2();
    }

    // 잠시 기다린 뒤, 손에 검을 가장자리부터 타오르듯 생겨나게 한다. 디졸브 머티리얼이 없으면 바로 나타난다
    private IEnumerator AppearSword(GameObject heldSword, float delay)
    {
        if (delay > 0f)
            yield return new WaitForSeconds(delay);

        heldSword.SetActive(true);
        PlaySwordEffect(_swordAppearEffectPrefab, GetSwordCenter(heldSword), heldSword.transform);

        if (_swordDissolveMaterial != null && _swordAppearDuration > 0f)
        {
            var dissolver = new BossSwordDissolver(heldSword, _swordDissolveMaterial);
            _appearingSwords[heldSword] = dissolver;

            float elapsed = 0f;
            dissolver.SetVisibility(0f);

            while (elapsed < _swordAppearDuration)
            {
                elapsed += Time.deltaTime;
                dissolver.SetVisibility(elapsed / _swordAppearDuration);
                yield return null;
            }

            dissolver.Restore();
            _appearingSwords.Remove(heldSword);
        }

        _returnRoutines.Remove(heldSword);
    }

    private bool IsPhase2()
    {
        return _bossController != null && _bossController.CurrentPhase == BossPhase.Phase2;
    }

    private IEnumerator DodgeAway()
    {
        float timeoutTime = Time.time + _maxStepWaitTime;

        while (!BossMove.Dodge(ObstacleLayerMask) && Time.time < timeoutTime)
        {
            yield return null;
        }
    }

    // 던지기 동작을 시작하며 던질 검에 빨강 예고를 띄운다. 던진 검은 닿는 순간 패링하면 보스 쪽으로 튕겨 나간다
    // throwIndex : 이번 패턴에서 몇 번째로 던지는 검인지 (0 오른손, 1 왼손). 던지기 · 날아가는 소리를 고를 때 쓴다
    private IEnumerator ThrowAt(int stateHash, float releaseTiming, GameObject heldSword, HumanBodyBones hand, int throwIndex)
    {
        FlashWeapon(BossTelegraphType.Parryable, hand == HumanBodyBones.LeftHand);

        float timeoutTime = Time.time + _maxStepWaitTime;

        while (!HasReachedProgress(stateHash, releaseTiming) && Time.time < timeoutTime)
        {
            BossMove.LookAtPlayer();
            yield return null;
        }

        if (!HasReachedProgress(stateHash, releaseTiming)) yield break;

        ThrowSword(heldSword, hand, throwIndex);
    }

    // throwIndex 번째로 던지는 검의 소리. 목록보다 많이 던지면 마지막 소리를 쓴다
    private static SoundCue PickCue(SoundCue[] cues, int throwIndex)
    {
        if (cues == null || cues.Length == 0) return null;

        return cues[Mathf.Min(throwIndex, cues.Length - 1)];
    }

    private bool HasReachedProgress(int stateHash, float timing)
    {
        AnimatorStateInfo stateInfo = Animator.GetCurrentAnimatorStateInfo(0);

        if (Animator.IsInTransition(0))
        {
            AnimatorStateInfo nextStateInfo = Animator.GetNextAnimatorStateInfo(0);

            if (nextStateInfo.shortNameHash == stateHash) return nextStateInfo.normalizedTime >= timing;
        }

        return stateInfo.shortNameHash == stateHash && stateInfo.normalizedTime >= timing;
    }

    private void ThrowSword(GameObject heldSword, HumanBodyBones hand, int throwIndex)
    {
        Vector3 origin = GetThrowOrigin(heldSword, hand);
        Vector3 direction = BossMove.transform.forward;
        float range = _swordRange;

        if (BossMove.TryGetPlayerPosition(out Vector3 playerPosition))
        {
            Vector3 toTarget = playerPosition + Vector3.up * _aimHeight - origin;

            if (toTarget.sqrMagnitude > Mathf.Epsilon)
            {
                direction = toTarget.normalized;
            }

            // 빗나가도 화면 안(플레이어 조금 뒤)에서 사라지는 연출이 보이도록 사거리를 줄인다
            range = Mathf.Min(_swordRange, toTarget.magnitude + _swordMissOvershoot);
        }

        var settings = new BossThrownSwordSettings(
            GetDamage(),
            _swordSpeed,
            range,
            _swordHitRadius,
            _swordSpinSpeed,
            _swordFlatRotationEuler,
            _ignoresDashInvincibility
        );

        var vfx = new BossThrownSwordVfx(
            _swordTipTrailMaterial,
            _swordTipTrailTime,
            _swordTipTrailWidth,
            _swordSmokeTrailPrefab,
            _swordDissolveMaterial,
            _swordVanishDuration
        );

        var thrownSword = BossThrownSword.Spawn(heldSword, origin, direction, settings, vfx);

        PlaySound(PickCue(_swordThrowCues, throwIndex), origin);
        SoundHandle spinSound = PlaySoundFollow(PickCue(_thrownSwordSpinCues, throwIndex), thrownSword.transform);

        // 날아가는 소리는 1회 소리라 검이 없어져도 끝까지 나므로, 검이 사라지기 시작하면 짧게 줄이며 끈다
        thrownSword.Vanished += position => spinSound.Stop(_thrownSwordSpinFadeTime);

        SetHeldSwordVisible(heldSword, false);

        // 던진 검이 사라지면 손에 다시 나타난다
        if (heldSword != null)
        {
            _flyingSwords[heldSword] = thrownSword;
            thrownSword.Vanished += position => HandleThrownSwordVanished(heldSword, position);
        }
    }

    private Vector3 GetThrowOrigin(GameObject heldSword, HumanBodyBones hand)
    {
        if (heldSword != null && heldSword.activeInHierarchy && heldSword.TryGetComponent(out Renderer swordRenderer))
        {
            return swordRenderer.bounds.center;
        }

        Transform handTransform = Animator.isHuman ? Animator.GetBoneTransform(hand) : null;

        return (handTransform != null) ? handTransform.position : BossMove.transform.position + Vector3.up * _aimHeight;
    }

    private static void SetHeldSwordVisible(GameObject heldSword, bool isVisible)
    {
        if (heldSword == null) return;

        heldSword.SetActive(isVisible);
    }

    private float GetDamage()
    {
        return (PatternData != null) ? PatternData.Damage : 0f;
    }

    private IEnumerator WaitWhileState(int stateHash)
    {
        float timeoutTime = Time.time + _maxStepWaitTime;

        while (Time.time < timeoutTime)
        {
            bool isTargetState = Animator.GetCurrentAnimatorStateInfo(0).shortNameHash == stateHash;

            if (!isTargetState && !Animator.IsInTransition(0)) yield break;

            yield return null;
        }
    }
}