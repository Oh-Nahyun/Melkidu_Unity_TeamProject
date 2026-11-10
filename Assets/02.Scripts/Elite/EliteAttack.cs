using System;
using System.Collections.Generic;
using UnityEngine;

// 엘리트의 공격 판정.
// attack_1~7 클립에 심은 애니메이션 이벤트(AnimEvent_HitOn / AnimEvent_HitOff)가 판정 창을 열고 닫는다.
// Animator 와 같은 오브젝트(엘리트 루트)에 있어야 이벤트를 받을 수 있다.
//
// 공격 범위는 기획서의 7개 공격 형태를 그대로 옮긴다.
// - ForwardCircle : 정면 Distance 지점의 원 (바로 앞 / 1칸 앞)
// - AroundSelf    : 자신을 중심으로 한 원 (좌우 한 바퀴)
// - Projectile    : 정면으로 날아가는 검기 (HorizontalAttack)
// 판정과 예고 표시(EliteTelegraph)가 같은 데이터를 쓰기 때문에 표시와 실제 범위가 어긋나지 않는다.
public class EliteAttack : MonoBehaviour
{
    public enum AttackShape
    {
        // 아직 기획 기본값을 저장하지 않은 상태. 실행 시 기본값으로 채운다.
        Unset = 0,

        // 정면 Distance 지점의 원.
        ForwardCircle = 1,

        // 자신을 중심으로 한 원.
        AroundSelf = 2,

        // 정면으로 날아가는 검기.
        Projectile = 3,
    }

    [Serializable]
    public class AttackData
    {
        [Tooltip("Animator 상태 이름 (Attack1 ~ Attack7)")]
        public string StateName = "Attack1";

        [Tooltip("공격 형태. Unset 이면 실행 시 기획 기본값을 적용한다.")]
        public AttackShape Shape = AttackShape.Unset;

        [Tooltip("한 번 맞았을 때 들어가는 데미지")]
        public float Damage = 25f;

        [Tooltip("정면으로 띄우는 판정 중심 거리. Projectile 은 검기 생성 위치.")]
        public float Distance = 1.8f;

        [Tooltip("판정 구 반지름. Projectile 은 검기 폭의 절반.")]
        public float Radius = 1.6f;

        [Tooltip("판정 중심 높이")]
        public float Height = 1.1f;

        [Tooltip("검기 속도 (m/s)")]
        public float ProjectileSpeed = 13f;

        [Tooltip("검기가 날아가는 거리 (m). 예고 표시 길이도 같다.")]
        public float ProjectileRange = 6f;

        [Tooltip("패링 가능한 공격인지 (금색 예고 / 빨간 예고)")]
        public bool Parryable = true;
    }

    [Header("공격 데이터 (Attack1 ~ Attack7 순서)")]
    [SerializeField]
    private AttackData[] _attacks = CreateDesignDefaults();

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

    // 프리팹에 저장된 예전 값(7개 모두 같은 범위)을 기획 기본값으로 바꾼다.
    // 컴포넌트 우클릭 → 이 항목을 실행한 뒤 Ctrl+S 로 프리팹을 저장한다.
    [ContextMenu("기획 기본값 적용 (공격 범위)")]
    private void ApplyDesignDefaults()
    {
        _attacks = CreateDesignDefaults();
        Debug.Log("[EliteAttack] 공격 범위를 기획 기본값으로 바꿨습니다. 프리팹을 저장하세요.", this);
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

        ApplyMissingDesignDefaults();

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

        // 검기형 공격은 이 순간 검기를 띄운다. 데미지는 검기가 닿을 때 들어간다.
        if (attack.Shape == AttackShape.Projectile)
        {
            EliteSwordWave.Spawn(attack, GetProjectileOrigin(attack), transform.rotation, _targetMask);
        }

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
        // 검기형 공격은 검기가 날아가면서 직접 판정한다.
        if (attack.Shape == AttackShape.Projectile)
        {
            return;
        }

        Collider[] hits = Physics.OverlapSphere(
            GetHitCenter(attack), attack.Radius, _targetMask, QueryTriggerInteraction.Ignore);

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

    private Vector3 GetHitCenter(AttackData attack)
    {
        Vector3 center = transform.position + Vector3.up * attack.Height;

        // 자신 주변 공격은 정면으로 띄우지 않는다.
        if (attack.Shape == AttackShape.AroundSelf)
        {
            return center;
        }

        return center + transform.forward * attack.Distance;
    }

    private Vector3 GetProjectileOrigin(AttackData attack)
    {
        return transform.position + Vector3.up * attack.Height + transform.forward * attack.Distance;
    }

    // 기획 기본값을 아직 프리팹에 저장하지 않았으면(Shape == Unset) 실행 중에 채운다.
    // 인스펙터에서 직접 손본 공격은 Shape 이 설정되어 있으므로 건드리지 않는다.
    private void ApplyMissingDesignDefaults()
    {
        if (_attacks == null || _attacks.Length == 0)
        {
            return;
        }

        AttackData[] defaults = CreateDesignDefaults();
        bool applied = false;

        for (int i = 0; i < _attacks.Length && i < defaults.Length; i++)
        {
            if (_attacks[i] == null || _attacks[i].Shape != AttackShape.Unset)
            {
                continue;
            }

            _attacks[i] = defaults[i];
            applied = true;
        }

        if (applied)
        {
            Debug.LogWarning(
                "[EliteAttack] 공격 범위가 기획 기본값으로 저장되어 있지 않아 실행 중 기본값을 적용했습니다. " +
                "EliteAttack 우클릭 → '기획 기본값 적용 (공격 범위)' 실행 후 프리팹을 저장하세요.", this);
        }
    }

    // 기획서 기준 공격 범위.
    // Attack1~7 순서: TwoCombo / RightSpin / Down / Horizontal / Up / ThreeCombo / LeftSpin.
    private static AttackData[] CreateDesignDefaults()
    {
        return new[]
        {
            // Attack1 TwoComboAttack: 바로 앞 2연타.
            new AttackData
            {
                StateName = "Attack1",
                Shape = AttackShape.ForwardCircle,
                Distance = 1.5f,
                Radius = 1.35f,
                Height = 1f,
            },

            // Attack2 RightSpinAttack: 자신 주변 한 바퀴.
            new AttackData
            {
                StateName = "Attack2",
                Shape = AttackShape.AroundSelf,
                Distance = 0f,
                Radius = 2.5f,
                Height = 1f,
            },

            // Attack3 DownAttack: 바로 앞 내려찍기.
            new AttackData
            {
                StateName = "Attack3",
                Shape = AttackShape.ForwardCircle,
                Distance = 1.7f,
                Radius = 1.4f,
                Height = 0.8f,
            },

            // Attack4 HorizontalAttack: 정면으로 날아가는 검기. (피할 수 있는 공격)
            new AttackData
            {
                StateName = "Attack4",
                Shape = AttackShape.Projectile,
                Distance = 0.6f,
                Radius = 1.1f,
                Height = 1f,
                ProjectileSpeed = 13f,
                ProjectileRange = 6f,
                Parryable = false,
            },

            // Attack5 UpAttack: 1칸(약 2.5m) 앞.
            new AttackData
            {
                StateName = "Attack5",
                Shape = AttackShape.ForwardCircle,
                Distance = 2.6f,
                Radius = 1.25f,
                Height = 1f,
            },

            // Attack6 ThreeComboAttack: 바로 앞 3연타.
            new AttackData
            {
                StateName = "Attack6",
                Shape = AttackShape.ForwardCircle,
                Distance = 1.6f,
                Radius = 1.5f,
                Height = 1f,
            },

            // Attack7 LeftSpinAttack: 자신 주변 한 바퀴.
            new AttackData
            {
                StateName = "Attack7",
                Shape = AttackShape.AroundSelf,
                Distance = 0f,
                Radius = 2.5f,
                Height = 1f,
            },
        };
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

        switch (attack.Shape)
        {
            case AttackShape.AroundSelf:
                Gizmos.DrawWireSphere(transform.position + Vector3.up * attack.Height, attack.Radius);
                break;

            case AttackShape.Projectile:
                DrawProjectileGizmo(attack);
                break;

            default:
                Gizmos.DrawWireSphere(GetHitCenter(attack), attack.Radius);
                break;
        }
    }

    private void DrawProjectileGizmo(AttackData attack)
    {
        Vector3 start = GetProjectileOrigin(attack);
        Vector3 end = start + transform.forward * attack.ProjectileRange;
        Vector3 right = transform.right * attack.Radius;

        Gizmos.DrawLine(start - right, end - right);
        Gizmos.DrawLine(start + right, end + right);
        Gizmos.DrawLine(start - right, start + right);
        Gizmos.DrawLine(end - right, end + right);
    }
}
