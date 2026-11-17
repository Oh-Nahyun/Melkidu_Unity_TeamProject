using System.Collections;
using UnityEngine;

public class BossComboAttackPattern : BossPatternBase
{
    [Header("공격 전 돌진을 멈추는 플레이어와의 거리")]
    [SerializeField, Min(0f)] private float _approachStopDistance = 1.5f;

    [Header("공격 전 돌진하는 최대 시간")]
    [SerializeField] private float _maxApproachTime = 2f;

    [Header("최소 연속 공격 횟수")]
    [SerializeField, Min(1)] private int _minComboCount = 1;

    [Header("최대 연속 공격 횟수")]
    [SerializeField, Min(1)] private int _maxComboCount = 5;

    [Header("다음 공격으로 넘어가는 시점")]
    [SerializeField, Range(0f, 1f)] private float _nextAttackTiming = 0.85f;

    [Header("마지막 공격이 끝났다고 보는 시점")]
    [SerializeField, Range(0f, 1f)] private float _lastAttackEndTiming = 0.95f;

    [Header("공격을 기다리는 최대 시간")]
    [SerializeField] private float _maxAttackWaitTime = 5f;

    [Header("공격 중 플레이어를 바라볼지 여부")]
    [SerializeField] private bool _lookAtPlayerWhileAttacking = true;

    [Header("공격이 끝난 뒤 Idle로 돌아가는 전환 시간")]
    [SerializeField] private float _returnToIdleDuration = 0.25f;

    [Header("마지막 공격(ComboAttack5)에서 검 손잡이로 바닥을 찍을 때 터지는 폭발 VFX (비워두면 없음. 끝나면 스스로 사라지는 프리팹)")]
    [SerializeField] private GameObject _finalImpactEffectPrefab;

    [Header("마지막 공격에서 검 손잡이가 바닥에 꽂히는 시점 (ComboAttack5 정규화 시간)")]
    [SerializeField, Range(0f, 1f)] private float _finalImpactTiming = 0.26f;

    /// <summary>
    /// 보스 애니메이터 파라미터 해쉬값
    /// </summary>
    private static readonly int UseComboAttackHash = Animator.StringToHash("UseComboAttack");

    private static readonly int UseDashHash = Animator.StringToHash("UseDash");
    private static readonly int ComboAttackCountHash = Animator.StringToHash("ComboAttackCount");
    private static readonly int IsComboAttackingHash = Animator.StringToHash("IsComboAttacking");
    private static readonly int IdleStateHash = Animator.StringToHash("Idle");

    /// <summary>
    /// 폭발 위치의 바닥 높이를 찾는 레이 대상 레이어. 테스트 씬 바닥처럼 Default 레이어인 바닥도 포함한다
    /// </summary>
    private static readonly int GroundLayerMask = (1 << Layers.Ground) | (1 << Layers.Environment) | 1;

    /// <summary>
    /// 바닥 확인 레이를 쏘기 시작하는 칼끝 위 높이와 최대 거리 (m)
    /// </summary>
    private const float GroundCheckStartHeight = 1f;

    private const float GroundCheckDistance = 3f;

    /// <summary>
    /// 칼끝 위치를 알려 주는 보스 검 트레일
    /// </summary>
    private BossSwordTrail _swordTrail;

    protected override void Awake()
    {
        base.Awake();

        if (BossMove != null)
            _swordTrail = BossMove.GetComponentInChildren<BossSwordTrail>(true);
    }

    private static readonly int[] ComboStateHashes =
    {
        Animator.StringToHash("ComboAttack1"),
        Animator.StringToHash("ComboAttack2"),
        Animator.StringToHash("ComboAttack3"),
        Animator.StringToHash("ComboAttack4"),
        Animator.StringToHash("ComboAttack5")
    };

    protected override IEnumerator RunPattern()
    {
        BossMove.Stop();

        yield return ApproachPlayer();

        int comboCount = ChooseComboCount();

        Animator.SetBool(IsComboAttackingHash, true);
        Animator.SetInteger(ComboAttackCountHash, 0);
        Animator.SetTrigger(UseComboAttackHash);

        for (int i = 0; i < comboCount; i++)
        {
            bool isLastAttack = i == comboCount - 1;
            float endTiming = isLastAttack ? _lastAttackEndTiming : _nextAttackTiming;
            bool isFinalSlam = i == ComboStateHashes.Length - 1;

            yield return WaitForAttackProgress(ComboStateHashes[i], endTiming, isFinalSlam);

            if (!isLastAttack)
            {
                Animator.SetInteger(ComboAttackCountHash, i + 1);
            }
        }
    }

    protected override void CleanUp()
    {
        Animator.SetBool(IsComboAttackingHash, false);
        Animator.ResetTrigger(UseDashHash);
        Animator.ResetTrigger(UseComboAttackHash);
        Animator.SetInteger(ComboAttackCountHash, 0);
    }

    private IEnumerator ApproachPlayer()
    {
        if (BossMove.Dash(_approachStopDistance)) yield break;

        Animator.SetTrigger(UseDashHash);

        float timeoutTime = Time.time + _maxApproachTime;

        while (!BossMove.Dash(_approachStopDistance) && Time.time < timeoutTime)
        {
            yield return null;
        }
    }

    private int ChooseComboCount()
    {
        int maxCount = Mathf.Clamp(_maxComboCount, 1, ComboStateHashes.Length);
        int minCount = Mathf.Clamp(_minComboCount, 1, maxCount);

        return Random.Range(minCount, maxCount + 1);
    }

    // playsFinalImpact 가 true 면 검 손잡이가 바닥에 꽂히는 시점에 폭발을 한 번 터뜨린다
    private IEnumerator WaitForAttackProgress(int stateHash, float endTiming, bool playsFinalImpact)
    {
        float timeoutTime = Time.time + _maxAttackWaitTime;
        bool hasPlayedImpact = false;

        while (Time.time < timeoutTime)
        {
            if (_lookAtPlayerWhileAttacking)
            {
                BossMove.LookAtPlayer();
            }

            AnimatorStateInfo stateInfo = Animator.GetCurrentAnimatorStateInfo(0);
            bool isTargetState = stateInfo.shortNameHash == stateHash && !Animator.IsInTransition(0);

            if (playsFinalImpact && !hasPlayedImpact && isTargetState && stateInfo.normalizedTime >= _finalImpactTiming)
            {
                PlayFinalImpactEffect();
                hasPlayedImpact = true;
            }

            if (isTargetState && stateInfo.normalizedTime >= endTiming) yield break;

            yield return null;
        }
    }

    // 검 손잡이 끝 바로 아래 바닥에서 폭발을 터뜨린다. 검을 모르면 보스 앞 바닥에서 터뜨린다
    private void PlayFinalImpactEffect()
    {
        if (_finalImpactEffectPrefab == null) return;

        Transform bossTransform = BossMove.transform;
        Vector3 position = (_swordTrail != null)
            ? _swordTrail.HiltEndPosition
            : bossTransform.position + bossTransform.forward;
        position.y = FindGroundY(position, bossTransform.position.y);

        Instantiate(_finalImpactEffectPrefab, position, bossTransform.rotation);
    }

    private static float FindGroundY(Vector3 position, float fallbackY)
    {
        Vector3 origin = position + Vector3.up * GroundCheckStartHeight;

        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, GroundCheckDistance, GroundLayerMask,
                QueryTriggerInteraction.Ignore))
        {
            return hit.point.y;
        }

        return fallbackY;
    }
}