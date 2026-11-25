using UnityEngine;

// 투사체를 따라다니는 반복 소리의 위치. 투사체가 사라져도 그 자리에 남아 소리를 줄인 뒤 스스로 사라진다.
// SoundManager는 따라가던 대상이 사라지면 반복 소리를 바로 끊으므로, 투사체 대신 이 오브젝트를 따라가게 한다.
public class EliteProjectileLoopSound : MonoBehaviour
{
    private EliteSwordWave _wave;
    private SoundHandle _handle;
    private float _fadeOutTime;

    // 투사체가 사라진 뒤 이 시각(실제 시간)에 스스로 사라진다.
    private float _destroyTime = float.PositiveInfinity;

    public static void Play(SoundCue cue, EliteSwordWave wave, float fadeOutTime)
    {
        if (cue == null || wave == null || SoundManager.Instance == null)
            return;

        var anchor = new GameObject(nameof(EliteProjectileLoopSound));
        anchor.transform.position = wave.transform.position;

        EliteProjectileLoopSound loopSound = anchor.AddComponent<EliteProjectileLoopSound>();
        loopSound._wave = wave;
        loopSound._fadeOutTime = fadeOutTime;
        loopSound._handle = SoundManager.Instance.Play(cue, anchor.transform);
        wave.Destroyed += loopSound.OnWaveDestroyed;
    }

    private void LateUpdate()
    {
        if (_wave != null)
        {
            transform.position = _wave.transform.position;
            return;
        }

        if (Time.unscaledTime >= _destroyTime)
        {
            Destroy(gameObject);
        }
    }

    private void OnDestroy()
    {
        if (_wave != null)
        {
            _wave.Destroyed -= OnWaveDestroyed;
        }

        _handle.Stop();
    }

    private void OnWaveDestroyed(EliteSwordWave wave)
    {
        wave.Destroyed -= OnWaveDestroyed;
        _wave = null;

        // SoundManager의 페이드는 실제 시간으로 세므로 같은 기준으로 기다린다.
        _handle.Stop(_fadeOutTime);
        _destroyTime = Time.unscaledTime + _fadeOutTime;
    }
}
