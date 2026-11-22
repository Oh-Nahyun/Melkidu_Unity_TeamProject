using UnityEngine;

// 한손검 스킬 연출: 시작 응축, 칼 궤적 슬래시, 내려찍기 충격
public class PlayerSkillVfx : MonoBehaviour
{
    [Header("칼끝")]
    [SerializeField] private Transform _bladeTip;

    [Header("필살기 응축")]
    [SerializeField] private ParticleSystem _chargeVfx;

    // 스킬 클립의 OnSkillSlash(번호) 이벤트 번호 순서
    [Header("스킬 슬래시")]
    [SerializeField] private SwordSlashTrail _slashPrefab;

    [SerializeField]
    private SlashTrailData[] _slashes =
    {
        SlashTrailData.FollowBlade("회전 베기", SlashBlade.Right, 0.3f, 0.25f, 1.8f, 1.3f, new Vector3(0f, 1.0f, 0f)),
        SlashTrailData.FollowBlade("도약 휘두르기", SlashBlade.Right, 0.3f, 0.22f, 1.6f, 1.1f, new Vector3(0f, 1.3f, 0f)),
        SlashTrailData.FollowBlade("내려찍기", SlashBlade.Right, 0.18f, 0.3f, 2.0f, 1.6f, new Vector3(0f, 1.0f, 0f))
    };

    [Header("내려찍기 충격")]
    [SerializeField] private ParticleSystem _impactPrefab;

    public void PlayCharge()
    {
        if (_chargeVfx == null) return;

        _chargeVfx.Play(true);
    }

    public void StopCharge()
    {
        if (_chargeVfx == null) return;

        _chargeVfx.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    public void PlaySlash(int slashIndex)
    {
        if (_slashPrefab == null || _bladeTip == null || !_bladeTip.gameObject.activeInHierarchy) return;

        if (slashIndex < 0 || slashIndex >= _slashes.Length)
        {
            Debug.LogWarning($"[PlayerSkillVfx] - {slashIndex}번 스킬 슬래시 데이터가 없습니다.");
            return;
        }

        SwordSlashTrail trail = Instantiate(_slashPrefab, Vector3.zero, Quaternion.identity);
        trail.Play(_bladeTip, transform, _slashes[slashIndex]);
    }

    // 충격 프리팹은 루트 파티클의 Stop Action(Destroy)으로 스스로 사라진다
    public void PlayImpact(Vector3 impactPoint)
    {
        if (_impactPrefab == null) return;

        var facing = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        Instantiate(_impactPrefab, impactPoint, facing);
    }
}
