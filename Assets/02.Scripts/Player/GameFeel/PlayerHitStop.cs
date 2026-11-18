using System.Collections;
using UnityEngine;

public class PlayerHitStop : MonoBehaviour
{
    private const float NormalTimeScale = 1f;

    private Coroutine _hitStopRoutine;

    private void OnDisable()
    {
        if (_hitStopRoutine == null) return;

        StopCoroutine(_hitStopRoutine);
        _hitStopRoutine = null;
        Time.timeScale = NormalTimeScale;
    }

    public void Play(float duration, float timeScale)
    {
        if (duration <= 0f) return;

        if (_hitStopRoutine != null) StopCoroutine(_hitStopRoutine);

        _hitStopRoutine = StartCoroutine(HitStopRoutine(duration, timeScale));
    }

    private IEnumerator HitStopRoutine(float duration, float timeScale)
    {
        Time.timeScale = timeScale;

        yield return new WaitForSecondsRealtime(duration);

        Time.timeScale = NormalTimeScale;
        _hitStopRoutine = null;
    }
}
