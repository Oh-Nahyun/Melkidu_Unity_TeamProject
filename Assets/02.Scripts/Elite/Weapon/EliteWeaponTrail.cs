using UnityEngine;

// 낫 궤적 공격의 판정 창이 열려 있는 동안 판정 띠(EliteSlashBand)를 궤적 효과로 그린다.
// 판정과 같은 띠를 그리므로 궤적이 지나간 자리가 곧 맞는 범위다. 휘두를 때마다 효과를 새로 만들어 앞 궤적이 사라지는 동안 다음 궤적이 이어진다.
[RequireComponent(typeof(EliteRig))]
public class EliteWeaponTrail : MonoBehaviour
{
    [Tooltip("낫 궤적 효과 프리팹 (VFX_EliteScytheSlash). 비워두면 궤적 효과 없이 공격한다.")]
    [SerializeField] private EliteScytheSlash _slashPrefab;

    private EliteRig _rig;
    private EliteScytheSlash _active;

    private void Awake()
    {
        _rig = GetComponent<EliteRig>();
    }

    private void OnDisable()
    {
        ReleaseActive();
    }

    // 애니메이터가 뼈대를 움직인 뒤에 띠를 읽어야 이번 프레임의 낫 위치가 들어간다.
    private void LateUpdate()
    {
        if (_slashPrefab == null)
            return;

        EliteAttack attack = _rig.Attack;
        bool isSlashing = attack != null && !_rig.IsDead && attack.IsSlashing;

        if (!isSlashing)
        {
            ReleaseActive();
            return;
        }

        if (!attack.TryGetSlashBand(out Vector3 inner, out Vector3 outer))
            return;

        if (_active == null)
        {
            _active = Instantiate(_slashPrefab, Vector3.zero, Quaternion.identity);
            _active.Begin(_rig.SizeScale, attack.Current != null && attack.Current.IsHeavy);
        }

        _active.AddSample(inner, outer);
    }

    private void ReleaseActive()
    {
        if (_active == null)
            return;

        _active.Release();
        _active = null;
    }
}
