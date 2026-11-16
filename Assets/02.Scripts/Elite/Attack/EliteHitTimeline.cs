using System.Collections.Generic;
using UnityEngine;

// 공격 클립의 AnimEvent_HitOn 시각표. 콤보 타수와 간격을 클립 이벤트에서 읽는다.
public class EliteHitTimeline
{
    // 지금 처리 중인 HitOn 이벤트 자신을 다음 타격으로 잡지 않기 위한 여유 시간(초).
    private const float NextHitEpsilon = 0.02f;

    private readonly struct Timeline
    {
        public readonly float[] HitTimes;
        public readonly float ClipLength;

        public Timeline(float[] hitTimes, float clipLength)
        {
            HitTimes = hitTimes;
            ClipLength = clipLength;
        }
    }

    private readonly Animator _animator;

    // 클립의 이벤트 배열은 읽을 때마다 복사되므로 상태별로 한 번만 읽어 둔다.
    private readonly Dictionary<int, Timeline> _timelineByState = new Dictionary<int, Timeline>();

    public EliteHitTimeline(Animator animator)
    {
        _animator = animator;
    }

    // 다음 AnimEvent_HitOn 까지 남은 시간(초). 마지막 타격이면 0.
    public float GetNextHitDelay(int stateHash, out bool isNextHitFinal)
    {
        isNextHitFinal = false;

        if (!TryGetPlayback(stateHash, out float[] hitTimes, out float now, out float playbackSpeed))
            return 0f;

        for (int i = 0; i < hitTimes.Length; i++)
        {
            if (hitTimes[i] > now + NextHitEpsilon)
            {
                isNextHitFinal = i == hitTimes.Length - 1;
                return (hitTimes[i] - now) / playbackSpeed;
            }
        }

        return 0f;
    }

    // 재생 중이 아니거나 멈춰 있으면 false.
    public bool TryGetPlayback(int stateHash, out float[] hitTimes, out float now, out float playbackSpeed)
    {
        hitTimes = null;
        now = 0f;
        playbackSpeed = 0f;

        if (_animator == null)
            return false;

        AnimatorStateInfo state = _animator.GetCurrentAnimatorStateInfo(0);
        bool isNextState = false;

        if (state.shortNameHash != stateHash)
        {
            if (!_animator.IsInTransition(0))
                return false;

            state = _animator.GetNextAnimatorStateInfo(0);
            if (state.shortNameHash != stateHash)
                return false;

            isNextState = true;
        }

        playbackSpeed = state.speed * state.speedMultiplier * _animator.speed;
        if (playbackSpeed <= 0f)
            return false;

        if (!TryGetTimeline(stateHash, isNextState, out Timeline timeline))
            return false;

        hitTimes = timeline.HitTimes;
        now = Mathf.Repeat(state.normalizedTime, 1f) * timeline.ClipLength;
        return true;
    }

    private bool TryGetTimeline(int stateHash, bool isNextState, out Timeline timeline)
    {
        if (_timelineByState.TryGetValue(stateHash, out timeline))
            return true;

        AnimatorClipInfo[] clips = isNextState
            ? _animator.GetNextAnimatorClipInfo(0)
            : _animator.GetCurrentAnimatorClipInfo(0);

        if (clips.Length == 0 || clips[0].clip == null)
            return false;

        AnimationClip clip = clips[0].clip;
        var hitTimes = new List<float>();

        foreach (AnimationEvent animationEvent in clip.events)
        {
            if (animationEvent.functionName == nameof(EliteAttack.AnimEvent_HitOn))
            {
                hitTimes.Add(animationEvent.time);
            }
        }

        hitTimes.Sort();
        timeline = new Timeline(hitTimes.ToArray(), clip.length);
        _timelineByState[stateHash] = timeline;
        return true;
    }
}
