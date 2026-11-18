using UnityEngine;
using UnityEngine.Audio;

// 엘리트 전투 배경음악. 교전이 시작되면 들리기 시작하고, 격노하면 격노 곡으로 넘어간다.
// 플레이어와 멀어지거나 대상을 잃거나 엘리트가 죽으면 서서히 줄어든다. 실제 재생은 EliteBgmPlayer 가 맡는다.
// 두 곡을 같은 시점에 함께 재생해 섞어야 해서, 한 번에 한 곡만 트는 SoundManager.PlayBGM 대신 직접 재생한다.
[RequireComponent(typeof(EliteRig))]
[RequireComponent(typeof(EliteMonsterAI))]
public class EliteBgm : MonoBehaviour
{
    [Header("곡")]
    [Tooltip("평소 전투 곡 (EliteNormalCombat).")]
    [SerializeField] private AudioClip _normalClip;

    [Tooltip("격노 전투 곡 (EliteRageCombat). 평소 곡과 길이가 같아야 박자가 맞는다.")]
    [SerializeField] private AudioClip _rageClip;

    [SerializeField, Range(0f, 1f)] private float _normalVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float _rageVolume = 1f;

    [Tooltip("출력할 Mixer 그룹. MainMixer 의 BGM 그룹을 넣어야 설정의 BGM 볼륨을 따른다.")]
    [SerializeField] private AudioMixerGroup _output;

    [Header("거리")]
    [Tooltip("엘리트와 플레이어가 이 거리(m) 안이면 가장 크게 들린다.")]
    [SerializeField] private float _fullVolumeDistance = 12f;

    [Tooltip("이 거리(m)부터는 들리지 않는다. 엘리트가 대상을 놓치는 거리(EliteMonsterAI 의 Lose Range)와 맞춘다.")]
    [SerializeField] private float _silentDistance = 20f;

    [Header("전환 시간(초)")]
    [Tooltip("교전이 시작되거나 가까워질 때 커지는 시간.")]
    [SerializeField] private float _fadeInTime = 2f;

    [Tooltip("멀어지거나 대상을 잃을 때 줄어드는 시간.")]
    [SerializeField] private float _fadeOutTime = 3f;

    [Tooltip("평소 곡과 격노 곡이 서로 넘어가는 시간.")]
    [SerializeField] private float _rageCrossfadeTime = 1.5f;

    [Tooltip("엘리트가 죽은 뒤 완전히 사라지는 시간.")]
    [SerializeField] private float _deathFadeOutTime = 4f;

    private EliteRig _rig;
    private EliteMonsterAI _ai;
    private EliteBgmPlayer _player;
    private float _lastMaster;

    private void Awake()
    {
        _rig = GetComponent<EliteRig>();
        _ai = GetComponent<EliteMonsterAI>();

        if (_normalClip == null || _rageClip == null)
        {
            Debug.LogWarning("[EliteBgm] 전투 곡이 비어 있어 배경음악을 틀지 않습니다.", this);
            enabled = false;
        }
    }

    // 엘리트가 사망 연출 뒤 꺼지거나 씬에서 지워져도 음악은 끝까지 서서히 줄어든다.
    private void OnDisable()
    {
        ReleasePlayer();
    }

    private void Update()
    {
        if (_rig.IsDead)
        {
            ReleasePlayer();
            enabled = false;
            return;
        }

        float master = GetDistanceVolume();
        if (_player == null)
        {
            // 교전 전에는 곡을 불러오지 않는다.
            if (master <= 0f)
            {
                return;
            }

            _player = EliteBgmPlayer.Create(_normalClip, _normalVolume, _rageClip, _rageVolume, _output);
        }

        float fadeTime = master >= _lastMaster ? _fadeInTime : _fadeOutTime;
        _player.SetTarget(master, fadeTime, _ai.IsRaging ? 1f : 0f, _rageCrossfadeTime);
        _lastMaster = master;
    }

    // 교전 중인 대상과의 거리로 볼륨을 정한다. 대상이 없으면 0.
    private float GetDistanceVolume()
    {
        Transform target = _ai.Target;
        if (target == null)
        {
            return 0f;
        }

        float distance = Vector3.Distance(transform.position, target.position);
        return Mathf.InverseLerp(_silentDistance, _fullVolumeDistance, distance);
    }

    private void ReleasePlayer()
    {
        if (_player == null)
        {
            return;
        }

        _player.Release(_deathFadeOutTime);
        _player = null;
    }
}
