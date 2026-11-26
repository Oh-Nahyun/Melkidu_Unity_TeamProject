using System;
using UnityEngine;

// 엘리트 피격·체력·사망. 기획상 피격 모션은 없고 피격 연출은 EliteHitEffect 가 맡는다.
[RequireComponent(typeof(EliteRig))]
[RequireComponent(typeof(EliteMotor))]
public class EliteDamageable : MonoBehaviour, IDamageable
{
    [Header("체력")]
    [SerializeField] private float _maxHealth = 300f;

    [Header("받는 데미지 배율")]
    [Tooltip("일반 상태에서 받는 데미지 배율")]
    [Range(0f, 3f)]
    [SerializeField] private float _normalDamageTakenMultiplier = 1f;
    [Tooltip("격노 상태에서 받는 데미지 배율")]
    [Range(0f, 3f)]
    [SerializeField] private float _rageDamageTakenMultiplier = 1.3f;

    [Header("사망")]
    [Tooltip("사망 후 변경할 레이어. Layers.Corpse")]
    [SerializeField] private int _corpseLayer = Layers.Corpse;

    private static readonly int DeathHash = Animator.StringToHash("Death");

    private EliteRig _rig;
    private EliteMonsterAI _ai;

    private float _health;
    private bool _dead;

    public bool IsDead => _dead;
    public float Health => _health;
    public float MaxHealth => _maxHealth;

    // 치명타도 사망 처리 전에 발생한다.
    public event Action<DamageInfo> Damaged;

    private void Awake()
    {
        _rig = GetComponent<EliteRig>();
        _ai = GetComponent<EliteMonsterAI>();

        _health = _maxHealth;
    }

    public void TakeDamage(DamageInfo damageInfo)
    {
        if (_dead || _rig.IsInvulnerable)
        {
            return;
        }

        // 공격 대기 중이면 AI 가 뒤로 점프해 피할 수 있다. 피하면 이 타격은 들어가지 않는다.
        if (_ai != null && _ai.TryDodge())
        {
            return;
        }

        // 배율을 적용한 값으로 Damaged 에도 넘긴다.
        bool isRaging = _ai != null && _ai.IsRaging;
        damageInfo.Damage *= isRaging ? _rageDamageTakenMultiplier : _normalDamageTakenMultiplier;

        _health = Mathf.Max(0f, _health - damageInfo.Damage);
        Damaged?.Invoke(damageInfo);

        if (_health <= 0f)
        {
            Die();
        }
    }

    private void Die()
    {
        _dead = true;

        _rig.NotifyDeath();
        _rig.Motor.StopMoving();

        Animator animator = _rig.Animator;

        if (animator != null)
        {
            // 사망 직전에 넣어 둔 공격·회전 트리거가 남아 있으면, Death 상태에서도 Any State 전이로 공격에 들어갔다가
            // Locomotion 으로 돌아와 죽은 채로 서 있게 된다. Death 외의 트리거를 모두 지운다.
            ResetOtherTriggers(animator);
            animator.SetTrigger(DeathHash);
        }

        _rig.Agent.enabled = false;
        _rig.Motor.enabled = false;

        gameObject.layer = _corpseLayer;
    }

    // 사망은 한 번만 일어나므로 파라미터 목록을 그때 읽는다.
    private static void ResetOtherTriggers(Animator animator)
    {
        foreach (AnimatorControllerParameter parameter in animator.parameters)
        {
            if (parameter.type == AnimatorControllerParameterType.Trigger && parameter.nameHash != DeathHash)
            {
                animator.ResetTrigger(parameter.nameHash);
            }
        }
    }
}
