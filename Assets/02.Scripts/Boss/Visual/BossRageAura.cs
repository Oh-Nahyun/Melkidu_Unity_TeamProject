using System.Collections.Generic;
using UnityEngine;

// 보스 몸 전체에 붉은 기운을 잠깐 두르고 맥동시킨다 (예: 패턴 8 X자 검기). 보스 루트(BossMove 가 있는 오브젝트)에 붙인다.
// 몸 · 검 렌더러에 붉은 기운 머티리얼(Boss/RageAura 셰이더)을 덧붙여 웅웅 맥동시키고, 맥동할 때마다 몸에서 불씨를 터뜨린다.
// 피격 섬광(BossHitFlash)처럼 다른 연출이 렌더러 머티리얼을 바꿔 두었을 수 있으므로, 기운 머티리얼만 붙였다 뗀다
public class BossRageAura : MonoBehaviour
{
    // 기운 셰이더의 세기 (0 이면 보이지 않는다)
    private static readonly int AuraAmountId = Shader.PropertyToID("_AuraAmount");

    [Header("몸 위에 덧그리는 붉은 기운 머티리얼 (Boss/RageAura 셰이더, M_BossRageAura). 비워 두면 기운 없음")]
    [SerializeField] private Material _auraMaterial;

    [Header("몸 둘레에서 피어오르는 불씨 (비워 두면 없음, 예: VFX_BossRageEmbers)")]
    [SerializeField] private ParticleSystem _emberPrefab;

    [Header("기운이 유지되는 전체 시간 (초)")]
    [SerializeField, Min(0.1f)] private float _duration = 1.3f;

    [Header("그동안 맥동하는 횟수")]
    [SerializeField, Min(1)] private int _pulseCount = 3;

    [Header("맥동 사이 가장 어두울 때의 세기 (가장 밝을 때 1)")]
    [SerializeField, Range(0f, 1f)] private float _pulseMinAmount = 0.3f;

    [Header("처음 켜지고 마지막에 꺼지는 시간 (초)")]
    [SerializeField, Min(0.01f)] private float _fadeInTime = 0.12f;

    [SerializeField, Min(0.01f)] private float _fadeOutTime = 0.3f;

    [Header("맥동이 가장 밝을 때마다 한 번에 터뜨리는 불씨 수")]
    [SerializeField, Min(0)] private int _embersPerPulse = 18;

    private Renderer[] _renderers;
    private Material _auraInstance;
    private ParticleSystem _embers;

    private bool _isPlaying;
    private float _elapsed;
    private int _burstPulseCount;

    // 맥동 · 불씨가 흐르는 빠르기 배율 (1 이면 원래 빠르기)과 불씨 파티클의 원래 재생 속도
    private float _playbackSpeed = 1f;
    private float _emberBaseSpeed = 1f;

    private void Awake()
    {
        _renderers = FindBodyRenderers();

        if (_auraMaterial != null)
        {
            _auraInstance = new Material(_auraMaterial);
            _auraInstance.SetFloat(AuraAmountId, 0f);
        }

        if (_emberPrefab != null)
        {
            _embers = Instantiate(_emberPrefab, transform);
            _embers.transform.localPosition = Vector3.zero;
            _embers.transform.localRotation = Quaternion.identity;
            _embers.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            _emberBaseSpeed = _embers.main.simulationSpeed;
        }
    }

    // 맥동 · 불씨를 speed 배 빠르기로 흐르게 한다. 게임 속도는 그대로 두고 보스만 느리게 하는 패턴(예: 패턴 9 쌍검 스킬)이 보스 속도에 맞춘다.
    // Play 하면 원래 빠르기(1)로 돌아온다
    public void SetPlaybackSpeed(float speed)
    {
        if (Mathf.Approximately(_playbackSpeed, speed)) return;

        _playbackSpeed = speed;

        if (_embers == null) return;

        ParticleSystem.MainModule main = _embers.main;
        main.simulationSpeed = _emberBaseSpeed * speed;
    }

    private void OnDisable()
    {
        Stop();
    }

    private void OnDestroy()
    {
        if (_auraInstance != null) Destroy(_auraInstance);
    }

    private void Update()
    {
        if (!_isPlaying) return;

        _elapsed += Time.deltaTime * _playbackSpeed;

        if (_elapsed >= _duration)
        {
            Stop();
            return;
        }

        // 맥동 위상 : 0.5, 1.5, 2.5 … 에서 가장 밝다
        float pulsePhase = _elapsed / _duration * _pulseCount;
        float pulse = 0.5f - 0.5f * Mathf.Cos(pulsePhase * 2f * Mathf.PI);

        float fadeIn = Mathf.Clamp01(_elapsed / _fadeInTime);
        float fadeOut = Mathf.Clamp01((_duration - _elapsed) / _fadeOutTime);

        if (_auraInstance != null)
        {
            _auraInstance.SetFloat(AuraAmountId, Mathf.Lerp(_pulseMinAmount, 1f, pulse) * fadeIn * fadeOut);
        }

        EmitEmbersOnPulsePeak(pulsePhase);
    }

    // 기운을 처음부터 다시 두른다
    public void Play()
    {
        if (!_isPlaying)
            AttachAuraMaterial();

        _isPlaying = true;
        _elapsed = 0f;
        _burstPulseCount = 0;
        SetPlaybackSpeed(1f);

        if (_embers != null)
            _embers.Play(true);
    }

    // 기운을 바로 걷는다. 이미 나온 불씨는 마저 타오르게 둔다
    public void Stop()
    {
        if (!_isPlaying) return;

        _isPlaying = false;
        DetachAuraMaterial();

        if (_embers != null)
            _embers.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    // 맥동이 가장 밝은 순간을 지날 때마다 불씨를 한 번 터뜨린다
    private void EmitEmbersOnPulsePeak(float pulsePhase)
    {
        int peaksPassed = Mathf.FloorToInt(pulsePhase + 0.5f);

        if (peaksPassed <= _burstPulseCount) return;

        _burstPulseCount = peaksPassed;

        if (_embers != null && _embersPerPulse > 0)
            _embers.Emit(_embersPerPulse);
    }

    // 렌더러마다 지금 머티리얼 목록 끝에 기운 머티리얼을 붙인다
    private void AttachAuraMaterial()
    {
        if (_auraInstance == null) return;

        foreach (Renderer bodyRenderer in _renderers)
        {
            if (bodyRenderer == null) continue;

            Material[] current = bodyRenderer.sharedMaterials;
            if (System.Array.IndexOf(current, _auraInstance) >= 0) continue;

            var withAura = new Material[current.Length + 1];
            current.CopyTo(withAura, 0);
            withAura[current.Length] = _auraInstance;
            bodyRenderer.sharedMaterials = withAura;
        }
    }

    // 렌더러마다 붙였던 기운 머티리얼만 뗀다 (그 사이 다른 연출이 바꾼 머티리얼은 그대로 둔다)
    private void DetachAuraMaterial()
    {
        if (_auraInstance == null) return;

        foreach (Renderer bodyRenderer in _renderers)
        {
            if (bodyRenderer == null) continue;

            Material[] current = bodyRenderer.sharedMaterials;
            int auraIndex = System.Array.IndexOf(current, _auraInstance);
            if (auraIndex < 0) continue;

            var withoutAura = new Material[current.Length - 1];
            for (int i = 0, j = 0; i < current.Length; i++)
            {
                if (i != auraIndex)
                    withoutAura[j++] = current[i];
            }

            bodyRenderer.sharedMaterials = withoutAura;
        }

        _auraInstance.SetFloat(AuraAmountId, 0f);
    }

    // 보스 몸(스킨드 메시)과 들고 있는 검(메시) 렌더러. 파티클 · 트레일 렌더러는 빼고 찾는다
    private Renderer[] FindBodyRenderers()
    {
        var bodyRenderers = new List<Renderer>();
        foreach (Renderer candidate in GetComponentsInChildren<Renderer>(true))
        {
            if (candidate is SkinnedMeshRenderer || candidate is MeshRenderer)
                bodyRenderers.Add(candidate);
        }

        return bodyRenderers.ToArray();
    }
}
