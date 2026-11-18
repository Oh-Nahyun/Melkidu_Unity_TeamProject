using UnityEngine;
using UnityEngine.Audio;

// 엘리트 전투 배경음악 두 곡(일반·격노)을 함께 틀어 두고 볼륨만 섞는 런타임 오브젝트. EliteBgm 이 만든다.
// 두 곡은 길이가 같은 한 곡의 변주라서 같은 시점에 시작해 볼륨만 바꾸면 박자가 어긋나지 않고 넘어간다.
// 엘리트는 사망 연출 뒤 꺼지므로, 음악은 엘리트와 따로 두어 끝까지 서서히 줄어든 뒤 스스로 지운다.
public class EliteBgmPlayer : MonoBehaviour
{
    private AudioSource _normalSource;
    private AudioSource _rageSource;
    private float _normalVolume;
    private float _rageVolume;

    // 지금 들리는 전체 볼륨(0~1)과 격노 곡 비율(0~1).
    private float _master;
    private float _rageWeight;

    private float _targetMaster;
    private float _targetRageWeight;
    private float _masterFadeTime;
    private float _rageCrossfadeTime;

    // 주인이 사라져 소리가 다 줄어들면 스스로 지운다.
    private bool _isReleased;

    public static EliteBgmPlayer Create(
        AudioClip normalClip,
        float normalVolume,
        AudioClip rageClip,
        float rageVolume,
        AudioMixerGroup output
    )
    {
        var playerObject = new GameObject("EliteBgm (Runtime)");
        EliteBgmPlayer player = playerObject.AddComponent<EliteBgmPlayer>();
        player._normalSource = player.CreateSource(normalClip, output);
        player._rageSource = player.CreateSource(rageClip, output);
        player._normalVolume = normalVolume;
        player._rageVolume = rageVolume;
        return player;
    }

    // 목표 볼륨과 격노 비율을 정한다. 실제 볼륨은 주어진 시간에 걸쳐 따라간다.
    public void SetTarget(float master, float masterFadeTime, float rageWeight, float rageCrossfadeTime)
    {
        _targetMaster = Mathf.Clamp01(master);
        _masterFadeTime = masterFadeTime;
        _targetRageWeight = Mathf.Clamp01(rageWeight);
        _rageCrossfadeTime = rageCrossfadeTime;
    }

    // 주인(엘리트)이 꺼지거나 사라질 때 부른다. fadeTime 동안 줄어든 뒤 스스로 지운다.
    public void Release(float fadeTime)
    {
        _isReleased = true;
        _targetMaster = 0f;
        _masterFadeTime = fadeTime;
    }

    // 히트 스톱(timeScale 변경) 중에도 자연스럽게 진행되도록 unscaledDeltaTime 을 쓴다.
    private void Update()
    {
        float deltaTime = Time.unscaledDeltaTime;
        _master = MoveTowards(_master, _targetMaster, deltaTime, _masterFadeTime);
        _rageWeight = MoveTowards(_rageWeight, _targetRageWeight, deltaTime, _rageCrossfadeTime);

        if (_master <= 0f && _targetMaster <= 0f)
        {
            StopSources();

            if (_isReleased)
            {
                Destroy(gameObject);
            }

            return;
        }

        StartSources();
        _normalSource.volume = _master * (1f - _rageWeight) * _normalVolume;
        _rageSource.volume = _master * _rageWeight * _rageVolume;
    }

    private static float MoveTowards(float current, float target, float deltaTime, float duration)
    {
        if (duration <= 0f)
        {
            return target;
        }

        return Mathf.MoveTowards(current, target, deltaTime / duration);
    }

    // 두 곡을 같은 순간에 시작해 박자를 맞춘다.
    private void StartSources()
    {
        if (_normalSource.isPlaying || _rageSource.isPlaying)
        {
            return;
        }

        double startTime = AudioSettings.dspTime;
        _normalSource.PlayScheduled(startTime);
        _rageSource.PlayScheduled(startTime);
    }

    private void StopSources()
    {
        if (_normalSource.isPlaying)
        {
            _normalSource.Stop();
        }

        if (_rageSource.isPlaying)
        {
            _rageSource.Stop();
        }
    }

    private AudioSource CreateSource(AudioClip clip, AudioMixerGroup output)
    {
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.clip = clip;
        source.outputAudioMixerGroup = output;
        source.loop = true;
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.volume = 0f;

        // SoundManager 의 BGM 과 같이 일시정지 메뉴에서도 끊기지 않게 한다.
        source.ignoreListenerPause = true;
        return source;
    }
}
