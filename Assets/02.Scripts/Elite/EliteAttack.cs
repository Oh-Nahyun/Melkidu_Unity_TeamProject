using System;
using System.Collections.Generic;
using UnityEngine;

// 엘리트의 공격 판정.
// attack_1~7 클립에 심은 애니메이션 이벤트(AnimEvent_HitOn / AnimEvent_HitOff)가 판정 창을 열고 닫는다.
// Animator 와 같은 오브젝트(엘리트 루트)에 있어야 이벤트를 받을 수 있다.
public class EliteAttack : MonoBehaviour
{
    [Serializable]
    public class AttackData
    {
        [Tooltip("Animator 상태 이름 (Attack1 ~ Attack7)")]
        public string StateName = "Attack1";

        [Tooltip("한 번 맞았을 때 들어가는 데미지")]
        public float Damage = 25f;

        [Tooltip("정면으로 띄우는 판정 중심 거리")]
        public float Distance = 1.8f;

        [Tooltip("판정 구 반지름")]
        public float Radius = 1.6f;

        [Tooltip("판정 중심 높이")]
        public float Height = 1.1f;

        [Tooltip("패링 가능한 공격인지 (빨간 예고)")]
        public bool Parryable = true;
    }

    [Header("공격 데이터 (Attack1 ~ Attack7 순서)")]
    [SerializeField]
    private AttackData[] _attacks =
    {
        new AttackData { StateName = "Attack1" },
        new AttackData { StateName = "Attack2" },
        new AttackData { StateName = "Attack3" },
        new AttackData { StateName = "Attack4" },
        new AttackData { StateName = "Attack5" },
        new AttackData { StateName = "Attack6" },
        new AttackData { StateName = "Attack7" },
    };

    [Header("판정")]
    [Tooltip("맞는 대상 레이어. 기본값은 Player.")]
    [SerializeField] private LayerMask _targetMask = 1 << Layers.Player;

    [Header("연출")]
    [Tooltip("비워두면 같은 오브젝트에서 찾는다.")]
    [SerializeField] private EliteTelegraph _telegraph;

    [Tooltip("비워두면 같은 오브젝트에서 찾는다.")]
    [SerializeField] private EliteWeaponGlow _weaponGlow;

    private readonly Dictionary<int, AttackData> _attackByState = new Dictionary<int, AttackData>();

    private Animator _animator;
    private AttackData _current;
    private int _attackStateHash;
    private bool _hitWindowOpen;
    private bool _parriedThisWindow;

    public AttackData Current => _current;
    public bool IsHitWindowOpen => _hitWindowOpen;

    // 패링 가능한 공격이 지금 판정 창 안에 있는지.
    // 이미 패링된 공격은 창이 열려 있어도 다시 패링되지 않는다.
    public bool IsParryableAttack => _hitWindowOpen && _current != null && _current.Parryable && !_parriedThisWindow;

    // 예고 표시가 같은 데이터를 쓰도록 인덱스로도 공개한다. (Attack1 ~ Attack7 순서)
    public AttackData GetAttack(int index)
    {
        if (_attacks == null || index < 0 || index >= _attacks.Length)
        {
            return null;
        }

        return _attacks[index];
    }

    private void Awake()
    {
        _animator = GetComponent<Animator>();

        if (_telegraph == null)
        {
            _telegraph = GetComponent<EliteTelegraph>();
        }

        if (_weaponGlow == null)
        {
            _weaponGlow = GetComponent<EliteWeaponGlow>();
        }

        if (_attacks != null)
        {
            foreach (AttackData attack in _attacks)
            {
                if (attack == null || string.IsNullOrEmpty(attack.StateName))
                {
                    continue;
                }

                _attackByState[Animator.StringToHash(attack.StateName)] = attack;
            }
        }

        if (_animator == null)
        {
            Debug.LogError("[EliteAttack] 같은 오브젝트에 Animator 가 없습니다.", this);
        }
    }

    private void Update()
    {
        // HitOff 이벤트가 누락되거나 공격이 피격으로 끊겨도 창이 남지 않게 한다.
        if (!_hitWindowOpen || _animator == null)
        {
            return;
        }

        if (_animator.IsInTransition(0))
        {
            return;
        }

        if (_animator.GetCurrentAnimatorStateInfo(0).shortNameHash != _attackStateHash)
        {
            _hitWindowOpen = false;
        }
    }

    // 애니메이션 이벤트: 판정 창 시작. (패링 창이 열린다)
    public void AnimEvent_HitOn()
    {
        AttackData attack = ResolveAttack(out int stateHash);
        if (attack == null)
        {
            Debug.LogWarning("[EliteAttack] 현재 애니메이터 상태에 해당하는 공격 데이터가 없습니다.", this);
            return;
        }

        _current = attack;
        _attackStateHash = stateHash;
        _hitWindowOpen = true;
        _parriedThisWindow = false;

        // 타격 순간을 예고 표시와 무기 발광에 알린다.
        if (_telegraph != null)
        {
            _telegraph.Impact();
        }

        if (_weaponGlow != null)
        {
            _weaponGlow.Flash();
        }
    }

    // 애니메이션 이벤트: 판정 창 종료 = 타격 순간.
    // 창이 열린 뒤 패링당하지 않았을 때만 데미지가 들어간다.
    public void AnimEvent_HitOff()
    {
        if (!_hitWindowOpen)
        {
            return;
        }

        AttackData attack = _current;
        _hitWindowOpen = false;

        if (attack == null || _parriedThisWindow)
        {
            return;
        }

        DealDamage(attack);
    }

    // 플레이어가 패링에 성공했을 때 EliteParryable 이 호출한다. 이번 공격은 무효가 된다.
    public void NotifyParried()
    {
        _parriedThisWindow = true;
    }

    private AttackData ResolveAttack(out int stateHash)
    {
        stateHash = 0;

        if (_animator == null)
        {
            return null;
        }

        AnimatorStateInfo current = _animator.GetCurrentAnimatorStateInfo(0);
        if (_attackByState.TryGetValue(current.shortNameHash, out AttackData attack))
        {
            stateHash = current.shortNameHash;
            return attack;
        }

        // 전환 중이라 아직 현재 상태가 이전 상태일 수 있다.
        if (_animator.IsInTransition(0))
        {
            AnimatorStateInfo next = _animator.GetNextAnimatorStateInfo(0);
            if (_attackByState.TryGetValue(next.shortNameHash, out attack))
            {
                stateHash = next.shortNameHash;
                return attack;
            }
        }

        return null;
    }

    private void DealDamage(AttackData attack)
    {
        Vector3 center = transform.position + Vector3.up * attack.Height + transform.forward * attack.Distance;

        Collider[] hits = Physics.OverlapSphere(
            center, attack.Radius, _targetMask, QueryTriggerInteraction.Ignore);

        var damaged = new List<IDamageable>(hits.Length);

        foreach (Collider hit in hits)
        {
            IDamageable damageable = hit.GetComponentInParent<IDamageable>();
            if (damageable == null || damaged.Contains(damageable))
            {
                continue;
            }

            damaged.Add(damageable);
            damageable.TakeDamage(new DamageInfo(attack.Damage, hit.bounds.center, transform.forward, false));
        }
    }

    private void OnDrawGizmosSelected()
    {
        AttackData attack = _current;
        if (attack == null && _attacks != null && _attacks.Length > 0)
        {
            attack = _attacks[0];
        }

        if (attack == null)
        {
            return;
        }

        Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.7f);
        Gizmos.DrawWireSphere(transform.position + Vector3.up * attack.Height + transform.forward * attack.Distance, attack.Radius);
    }
}
