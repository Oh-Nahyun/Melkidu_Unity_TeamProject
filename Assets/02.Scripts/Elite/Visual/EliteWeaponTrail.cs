using UnityEngine;

// 근접 낫 공격의 궤적 효과.
// 낫 궤적 공격(AttackShape.WeaponTrace)의 판정 창이 열려 있는 동안만 낫 날에 붙인 트레일을 켠다.
// 판정 창은 타격이 끝나거나 패링·그로기·사망으로 끊길 때 닫히므로, 그때마다 트레일도 같이 꺼진다.
// 트레일(VFX_EliteScytheTrail 프리팹)은 낫 날의 기준점 아래에 두고 인스펙터에서 연결한다.
[RequireComponent(typeof(EliteRig))]
public class EliteWeaponTrail : MonoBehaviour
{
    [Tooltip("낫 날에 붙인 트레일. 비워두면 궤적 효과 없이 공격한다.")]
    [SerializeField] private TrailRenderer _trail;

    [Tooltip("트레일 폭 (m). 엘리트 크기 1 기준이며 크기 배율이 곱해진다.")]
    [SerializeField] private float _width = 0.6f;

    private EliteRig _rig;

    private void Awake()
    {
        _rig = GetComponent<EliteRig>();
        StopTrail();
    }

    private void OnDisable()
    {
        StopTrail();
    }

    // 애니메이터가 뼈대를 움직인 뒤에 켜고 꺼야 이번 프레임의 낫 위치에서 궤적이 시작된다.
    private void LateUpdate()
    {
        if (_trail == null)
        {
            return;
        }

        bool isSwinging = IsSwinging();

        if (isSwinging)
        {
            // 트레일 폭은 트랜스폼 스케일을 따르지 않으므로 엘리트 크기 배율을 직접 곱한다.
            _trail.widthMultiplier = _width * _rig.SizeScale;
        }

        if (isSwinging == _trail.emitting)
        {
            return;
        }

        if (isSwinging)
        {
            // 직전 타격의 남은 꼬리가 새 궤적과 이어져 보이지 않게 지우고 시작한다.
            _trail.Clear();
        }

        _trail.emitting = isSwinging;
    }

    // 지금 낫 궤적 공격의 판정 창이 열려 있는지.
    private bool IsSwinging()
    {
        EliteAttack attack = _rig.Attack;
        if (attack == null || _rig.IsDead || !attack.IsHitWindowOpen)
        {
            return false;
        }

        EliteAttackData current = attack.Current;
        return current != null && current.Shape == EliteAttack.AttackShape.WeaponTrace;
    }

    private void StopTrail()
    {
        if (_trail == null)
        {
            return;
        }

        _trail.emitting = false;
        _trail.Clear();
    }
}
