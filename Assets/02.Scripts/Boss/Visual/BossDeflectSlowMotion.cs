using System;
using System.Collections.Generic;
using UnityEngine;

// 보스 검기를 플레이어가 패링해 받아쳤을 때의 연출.
// 받아친 순간 : 짧게 멈췄다가 느려지고, 카메라가 다가가며 흔들리고, 화면 가장자리가 어두워진다.
// 받아친 검기가 날아가는 동안 : 느린 채로 카메라를 뒤로 빼 되날아가는 검기와 보스를 함께 담는다.
// 받아친 검기가 사라지기 시작하면 : 가볍게 흔들리며 원래 속도와 구도로 부드럽게 돌아온다.
// 게임 속도는 GameTimeController, 카메라 거리는 PlayerCamera 의 공개 기능만 쓴다.
// 패턴이 Track 으로 검기를 넘기고, 매 프레임 Tick 을, 꺼질 때 Stop 을 부른다
[Serializable]
public class BossDeflectSlowMotion
{
    [Tooltip("받아친 순간 완전히 멈추는 시간 (초, 실제 시간)")]
    [SerializeField, Min(0f)] private float _parryFreezeDuration = 0.07f;

    [Tooltip("느린 연출 속도 (0~1)")]
    [SerializeField, Range(0.05f, 1f)] private float _slowScale = 0.2f;

    [Tooltip("멈춘 뒤 느린 속도로 풀려나기까지 걸리는 시간 (초, 실제 시간)")]
    [SerializeField, Min(0.01f)] private float _slowInDuration = 0.08f;

    [Tooltip("받아친 검기가 사라지기 시작한 뒤 원래 속도로 돌아오는 시간 (초, 실제 시간)")]
    [SerializeField, Min(0.01f)] private float _slowOutDuration = 0.45f;

    [Tooltip("검기가 오래 남아도 이 시간(초, 실제 시간)이 지나면 원래 속도로 돌아온다")]
    [SerializeField, Min(0.1f)] private float _maxSlowDuration = 3f;

    [Tooltip("느린 동안 카메라 회전 배율 (0~1). 마우스로 시점이 휙휙 돌면 느린 느낌이 깨지므로 낮춘다")]
    [SerializeField, Range(0f, 1f)] private float _cameraLookScale = 0.25f;

    [Header("카메라 거리 (음수 = 다가감, 양수 = 뒤로 뺌). 시간은 게임 시간 기준이라 느린 동안 그만큼 길어진다")]
    [SerializeField] private float _zoomInDistance = -1.3f;

    [SerializeField, Min(0.001f)] private float _zoomInSmoothTime = 0.02f;

    [Tooltip("받아친 뒤 카메라를 뒤로 빼기 시작할 때까지의 시간 (초, 실제 시간)")]
    [SerializeField, Min(0f)] private float _zoomOutDelay = 0.35f;

    [SerializeField] private float _zoomOutDistance = 1.5f;

    [SerializeField, Min(0.001f)] private float _zoomOutSmoothTime = 0.08f;

    [SerializeField, Min(0.001f)] private float _zoomReturnSmoothTime = 0.35f;

    [Header("카메라 흔들림 : 받아친 순간, 받아친 검기가 사라질 때 (비워두면 없음)")]
    [SerializeField] private CameraShakePreset _parryShake;

    [SerializeField, Min(0f)] private float _parryShakeStrength = 1f;
    [SerializeField] private CameraShakePreset _finishShake;
    [SerializeField, Min(0f)] private float _finishShakeStrength = 0.8f;

    [Header("받아친 순간 화면 효과 (주변 어둡게 등, 비워두면 없음). 멈춤·느린 연출은 이 클래스가 직접 걸므로 프리셋에서는 비워 둔다")]
    [SerializeField] private FeedbackPreset _screenFeedback;

    /// <summary>
    /// 매 프레임 거는 느린 연출 요청의 수명 (초, 실제 시간). 연출이 끝나면 이 시간 안에 저절로 풀린다
    /// </summary>
    private const float RequestLifetime = 0.05f;

    private const float NormalScale = 1f;

    private static readonly Predicate<BossSwordWave> IsDestroyed = wave => wave == null;

    // 받아쳐서 아직 날아가는 검기. 모두 사라지기 시작하면 원래대로 돌아온다
    private readonly List<BossSwordWave> _deflectedWaves = new List<BossSwordWave>();

    private PlayerCamera _playerCamera;
    private bool _isPlaying;
    private bool _isReleasing;
    private bool _hasZoomedOut;
    private float _startTime;
    private float _releaseStartTime;
    private Vector3 _lastWavePosition;

    // GameTimeController 가 없어 Time.timeScale 을 직접 바꾸고 있는지
    private bool _isSettingTimeScaleDirectly;

    // 검기가 받아쳐지면 연출을 시작하도록 지켜본다
    public void Track(BossSwordWave wave)
    {
        if (wave == null) return;

        wave.Deflected += HandleDeflected;
        wave.FadeOutStarted += HandleFadeOutStarted;
    }

    public void Tick()
    {
        if (!_isPlaying) return;

        _deflectedWaves.RemoveAll(IsDestroyed);

        float elapsed = Time.unscaledTime - _startTime;

        if (!_isReleasing && (_deflectedWaves.Count == 0 || elapsed >= _maxSlowDuration))
            BeginRelease(_lastWavePosition);

        if (!_isReleasing && !_hasZoomedOut && elapsed >= _zoomOutDelay)
        {
            _hasZoomedOut = true;

            if (_playerCamera != null)
                _playerCamera.BeginSkillWideShot(_zoomOutDistance, _zoomOutSmoothTime);
        }

        float scale = GetScale(elapsed);

        if (scale >= NormalScale)
        {
            _isPlaying = false;
            RestoreDirectTimeScale();
            return;
        }

        ApplyScale(scale);
    }

    // 패턴이 꺼지거나 끊길 때 카메라·게임 속도를 바로 되돌린다. GameTimeController 요청은 짧은 수명이라 저절로 풀린다
    public void Stop()
    {
        _deflectedWaves.Clear();

        if (!_isPlaying) return;

        _isPlaying = false;
        RestoreDirectTimeScale();

        if (_playerCamera != null)
            _playerCamera.EndSkillWideShot(_zoomReturnSmoothTime);
    }

    // 게임 속도는 GameTimeController 에 요청한다. 없는 씬(보스 테스트 씬 등)에서만 직접 바꾸고 끝나면 되돌린다
    private void ApplyScale(float scale)
    {
        GameTimeController time = GameTimeController.Instance;

        if (time != null)
        {
            time.SlowMotion(scale, RequestLifetime);
            time.SlowCameraLook(_cameraLookScale, RequestLifetime);
            return;
        }

        Time.timeScale = scale;
        _isSettingTimeScaleDirectly = true;
    }

    private void RestoreDirectTimeScale()
    {
        if (!_isSettingTimeScaleDirectly) return;

        Time.timeScale = NormalScale;
        _isSettingTimeScaleDirectly = false;
    }

    private void HandleDeflected(BossSwordWave wave)
    {
        _lastWavePosition = wave.transform.position;

        if (!_deflectedWaves.Contains(wave))
            _deflectedWaves.Add(wave);

        // X자 검기의 두 날은 한 번에 받아쳐지므로 연출은 한 번만 시작한다
        if (_isPlaying && !_isReleasing) return;

        Begin(wave.transform.position);
    }

    private void HandleFadeOutStarted(BossSwordWave wave)
    {
        wave.Deflected -= HandleDeflected;
        wave.FadeOutStarted -= HandleFadeOutStarted;

        if (!_deflectedWaves.Remove(wave)) return;

        _lastWavePosition = wave.transform.position;

        if (_isPlaying && !_isReleasing && _deflectedWaves.Count == 0)
            BeginRelease(_lastWavePosition);
    }

    private void Begin(Vector3 position)
    {
        _isPlaying = true;
        _isReleasing = false;
        _hasZoomedOut = false;
        _startTime = Time.unscaledTime;
        ApplyScale(GetScale(0f));

        if (_parryShake != null)
            _parryShake.Play(position, _parryShakeStrength);

        if (_screenFeedback != null && GameFeelDirector.Instance != null)
            GameFeelDirector.Instance.Play(_screenFeedback, position);

        if (_playerCamera == null)
            _playerCamera = UnityEngine.Object.FindFirstObjectByType<PlayerCamera>();

        if (_playerCamera != null)
            _playerCamera.BeginSkillWideShot(_zoomInDistance, _zoomInSmoothTime);
    }

    // 받아친 검기가 사라지기 시작했다 : 가볍게 흔들고 원래 속도·구도로 돌아오기 시작한다
    private void BeginRelease(Vector3 position)
    {
        _isReleasing = true;
        _releaseStartTime = Time.unscaledTime;

        if (_finishShake != null)
            _finishShake.Play(position, _finishShakeStrength);

        if (_playerCamera != null)
            _playerCamera.EndSkillWideShot(_zoomReturnSmoothTime);
    }

    // 받아친 순간 잠깐 멈췄다가, 느린 속도로 들어간다(멈춤에서 바로 느린 속도로 이어진다).
    // 나올 때는 처음엔 천천히 마지막에 빠르게 원래 속도로 돌아온다
    private float GetScale(float elapsed)
    {
        if (!_isReleasing)
        {
            if (elapsed < _parryFreezeDuration) return 0f;

            float inProgress = Mathf.Clamp01((elapsed - _parryFreezeDuration) / _slowInDuration);
            return Mathf.Lerp(0f, _slowScale, Mathf.SmoothStep(0f, 1f, inProgress));
        }

        float outProgress = Mathf.Clamp01((Time.unscaledTime - _releaseStartTime) / _slowOutDuration);
        return Mathf.Lerp(_slowScale, NormalScale, outProgress * outProgress);
    }
}
