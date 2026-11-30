using UnityEngine;

// 한손검 스킬: 360도 회전 베기에서 도약 내려찍기로 이어진다. 쿨타임, 애니메이션 재생, 타격 판정을 맡는다
// 스킬 키 입력과 봉인(잠금) 판단은 PlayerSkill이 맡는다
[RequireComponent(typeof(PlayerAnimation))]
[RequireComponent(typeof(PlayerCombat))]
public class PlayerOneHandSkill : MonoBehaviour
{
    [Header("쿨타임")]
    [SerializeField] private float _cooldown = 15f;
    [SerializeField] private float _parryCooldownReduction = 2f;

    [Header("칼끝 (내려찍기 판정 중심)")]
    [SerializeField] private Transform _bladeTip;

    // 회전 베기 클립의 OnSkillHit(번호) 이벤트 번호 순서
    [Header("회전 베기 판정")]
    [SerializeField]
    private AttackHitData[] _spinHits =
    {
        new AttackHitData(20f, 3f, 360f, 0f, KnockbackType.Spin)
    };

    // ForwardOffset은 쓰지 않고, 칼끝이 바닥에 찍힌 지점을 판정 중심으로 쓴다
    [Header("내려찍기 판정")]
    [SerializeField] private AttackHitData _slamHit = new AttackHitData(35f, 3f, 360f, 0f, KnockbackType.Charge);

    // 컴포넌트
    private PlayerAnimation _playerAnimation;
    private PlayerCombat _playerCombat;

    // 상수
    private static readonly int SkillTagHash = Animator.StringToHash("Skill");

    // 필드 값
    private float _readyTime;
    private bool _hasEnteredSkill;

    public bool IsReady => Time.time >= _readyTime;
    public float MaxCooldown => _cooldown;
    public float RemainingCooldown => Mathf.Max(0f, _readyTime - Time.time);

    private void Awake()
    {
        _playerAnimation = GetComponent<PlayerAnimation>();
        _playerCombat = GetComponent<PlayerCombat>();
    }

    public void StartSkill()
    {
        _readyTime = Time.time + _cooldown;
        _hasEnteredSkill = false;
        _playerAnimation.PlaySkillAnimation();
    }

    public void ReduceCooldown()
    {
        _readyTime -= _parryCooldownReduction;
    }

    // 스킬 클립(회전 베기 → 내려찍기)에 들어갔다가 빠져나오면 끝난 것으로 본다
    public bool CheckSkillFinished()
    {
        if (_playerAnimation.IsPlayingTag(SkillTagHash))
        {
            _hasEnteredSkill = true;
            return false;
        }

        return _hasEnteredSkill;
    }

    // 회전 베기 판정. 맞은 적 수를 돌려준다
    public int PerformSpinHit(int hitIndex)
    {
        if (_spinHits == null || hitIndex < 0 || hitIndex >= _spinHits.Length)
        {
            Debug.LogWarning($"[PlayerOneHandSkill] - {hitIndex}번 회전 베기 판정 데이터가 없습니다.");
            return 0;
        }

        AttackHitData hit = _spinHits[hitIndex];
        return _playerCombat.PerformHitAt(transform.position + transform.forward * hit.ForwardOffset, hit, false);
    }

    // 내려찍기 판정. 칼끝을 바닥 높이로 내린 지점을 중심으로 원형 판정하고, 맞은 적 수를 돌려준다
    public int PerformSlamHit(out Vector3 impactPoint)
    {
        Vector3 tipPosition = _bladeTip != null ? _bladeTip.position : transform.position;
        impactPoint = new Vector3(tipPosition.x, transform.position.y, tipPosition.z);

        return _playerCombat.PerformHitAt(impactPoint, _slamHit, false);
    }
}
