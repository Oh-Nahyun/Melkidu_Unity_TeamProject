using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

// 연출 동안 Animator 에 클립을 직접 재생하는 도우미. 애니메이터 컨트롤러는 건드리지 않는다.
// 만들면 컨트롤러 대신 이 그래프가 자세를 정하고, Destroy 하면 컨트롤러로 돌아간다.
// 클립 사이는 섞어서 넘어가고, 반복하지 않는 클립은 마지막 자세에서 멈춘다 (클립 자체가 반복 설정이어도)
public class BossCinematicClipPlayer
{
    /// <summary>
    /// 클립 프레임 레이트를 모를 때 쓰는 최소값 (끝에서 한 프레임 앞을 셀 때)
    /// </summary>
    private const float MinFrameRate = 30f;

    private PlayableGraph _graph;
    private AnimationMixerPlayable _mixer;
    private readonly AnimationClipPlayable[] _clips;
    private readonly bool[] _isLooping;

    // 반복하지 않는 클립을 멈춰 둘 시간 (음수면 끝에서 한 프레임 앞)
    private readonly float[] _holdTimes;

    // 지금 클립과 섞여 사라지는 이전 클립 (없으면 -1)
    private int _current = -1;
    private int _previous = -1;
    private float _fadeDuration;
    private float _fadeElapsed;

    public BossCinematicClipPlayer(Animator animator, string name, AnimationClip[] clips)
    {
        _clips = new AnimationClipPlayable[clips.Length];
        _isLooping = new bool[clips.Length];
        _holdTimes = new float[clips.Length];

        _graph = PlayableGraph.Create(name);
        _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);

        var output = AnimationPlayableOutput.Create(_graph, name, animator);
        _mixer = AnimationMixerPlayable.Create(_graph, clips.Length);
        output.SetSourcePlayable(_mixer);

        for (int i = 0; i < clips.Length; i++)
        {
            if (clips[i] == null) continue;

            var clip = AnimationClipPlayable.Create(_graph, clips[i]);
            clip.Pause();
            _graph.Connect(clip, 0, _mixer, i);
            _mixer.SetInputWeight(i, 0f);
            _clips[i] = clip;
        }

        _graph.Play();
    }

    public int CurrentIndex => _current;

    // index 클립을 처음부터 재생하며 fadeDuration 초 동안 섞어 넘어간다. 반복하지 않으면 holdTime 초 (음수면 끝)에서 멈춘다
    public void Play(int index, float fadeDuration, bool isLooping, float holdTime = -1f)
    {
        if (!HasClip(index)) return;

        if (_previous >= 0 && _previous != index)
            StopInput(_previous);

        _previous = (_current != index) ? _current : -1;
        _current = index;
        _isLooping[index] = isLooping;
        _holdTimes[index] = holdTime;
        _fadeDuration = fadeDuration;
        _fadeElapsed = 0f;

        // 두 번 정해야 이전 재생 시간과의 차이가 루트 모션으로 들어가지 않는다 (처음으로 순간 이동하지 않게)
        AnimationClipPlayable clip = _clips[index];
        clip.SetTime(0d);
        clip.SetTime(0d);
        clip.Play();

        if (_previous < 0 || fadeDuration <= 0f)
        {
            if (_previous >= 0)
                StopInput(_previous);

            _previous = -1;
        }

        ApplyWeights(1f);
    }

    // 섞는 비율을 넘기고, 반복하지 않는 클립이 끝나면 마지막 자세에서 멈춘다. 연출이 매 프레임 부른다
    public void Tick(float deltaTime)
    {
        if (!_graph.IsValid()) return;

        if (_previous >= 0)
        {
            _fadeElapsed += deltaTime;
            float blend = (_fadeDuration > 0f) ? Mathf.Clamp01(_fadeElapsed / _fadeDuration) : 1f;
            ApplyWeights(blend);

            if (blend >= 1f)
            {
                StopInput(_previous);
                _previous = -1;
            }
        }

        if (_current >= 0 && !_isLooping[_current])
            HoldAtEnd(_current);
    }

    // index 클립이 재생된 시간 (초)
    public float GetTime(int index)
    {
        return HasClip(index) ? (float)_clips[index].GetTime() : 0f;
    }

    public float GetLength(int index)
    {
        return HasClip(index) ? _clips[index].GetAnimationClip().length : 0f;
    }

    public bool HasClip(int index)
    {
        return index >= 0 && index < _clips.Length && _clips[index].IsValid();
    }

    public void Destroy()
    {
        if (_graph.IsValid())
            _graph.Destroy();
    }

    // 정해 둔 시간에서 멈춘다. 정하지 않았으면, 반복 설정 클립은 끝 시간에서 첫 자세로 돌아가 보이므로 끝에서 한 프레임 앞 자세에 멈춘다
    private void HoldAtEnd(int index)
    {
        AnimationClipPlayable clip = _clips[index];
        AnimationClip source = clip.GetAnimationClip();
        double lastFrame = source.length - 1d / Mathf.Max(source.frameRate, MinFrameRate);
        double holdTime = (_holdTimes[index] >= 0f) ? System.Math.Min(_holdTimes[index], lastFrame) : lastFrame;

        if (clip.GetTime() < holdTime) return;

        clip.SetTime(holdTime);
        clip.Pause();
    }

    private void StopInput(int index)
    {
        _mixer.SetInputWeight(index, 0f);
        _clips[index].Pause();
    }

    private void ApplyWeights(float blend)
    {
        if (_previous >= 0)
            _mixer.SetInputWeight(_previous, 1f - blend);

        if (_current >= 0)
            _mixer.SetInputWeight(_current, (_previous >= 0) ? blend : 1f);
    }
}
