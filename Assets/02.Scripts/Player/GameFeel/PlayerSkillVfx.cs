using System.Collections;
using UnityEngine;

// 한손검 스킬 연출: 시작 응축, 칼 궤적 슬래시와 눈보라 연무, 내려찍기 충격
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

    // 칼끝에 붙은 연무. 슬래시가 그려지는 동안만 칼끝이 움직인 거리만큼 뿌린다
    [Header("슬래시 경로 눈보라 연무")]
    [SerializeField] private ParticleSystem _slashMistVfx;

    [Header("내려찍기 충격")]
    [SerializeField] private ParticleSystem _impactPrefab;

    private Coroutine _slashMistRoutine;

    private void OnDisable()
    {
        StopSlashMist();
    }

    public void PlayCharge()
    {
        if (_chargeVfx == null) return;

        _chargeVfx.Play(true);
    }

    // 스킬이 끝나거나 끊기면 응축과 연무 방출을 멈춘다. 이미 뿌려진 입자는 자연스럽게 사라진다
    public void EndSkill()
    {
        StopSlashMist();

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
        PlaySlashMist(_slashes[slashIndex].EmitDuration);
    }

    private void PlaySlashMist(float duration)
    {
        if (_slashMistVfx == null) return;

        StopSlashMist();
        _slashMistRoutine = StartCoroutine(SlashMistRoutine(duration));
    }

    private IEnumerator SlashMistRoutine(float duration)
    {
        _slashMistVfx.Play(true);

        yield return new WaitForSeconds(duration);

        _slashMistRoutine = null;
        _slashMistVfx.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    private void StopSlashMist()
    {
        if (_slashMistRoutine != null)
        {
            StopCoroutine(_slashMistRoutine);
            _slashMistRoutine = null;
        }

        if (_slashMistVfx != null) _slashMistVfx.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    // 충격 프리팹은 루트 파티클의 Stop Action(Destroy)으로 스스로 사라진다
    public void PlayImpact(Vector3 impactPoint)
    {
        if (_impactPrefab == null) return;

        var facing = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        Instantiate(_impactPrefab, impactPoint, facing);
    }
}
