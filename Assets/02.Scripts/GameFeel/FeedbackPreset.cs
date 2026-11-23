using UnityEngine;

// 반응 한 종류의 설정 (「게임 필 · 사운드 세부 기획서」 2장 강도 표의 한 줄).
// 멈춤 · 화면 효과 · 카메라 흔들림 · 이펙트 · 소리를 한 에셋에 모아, 수치를 인스펙터에서 맞춘다.
// 비워 둔 칸은 쓰지 않는다. 에셋은 11.ScriptableObjects/GameFeel 폴더에 둔다.
[CreateAssetMenu(fileName = "FB_Feedback", menuName = "Scriptable Objects/GameFeel/FeedbackPreset")]
public class FeedbackPreset : ScriptableObject
{
    public enum ScreenEffect
    {
        [InspectorName("없음")]
        None,

        [InspectorName("주변 어둡게")]
        Dim,

        [InspectorName("화면 붉게")]
        RedFlash
    }

    [Tooltip("높을수록 우선한다. 우선순위가 더 높은 반응이 진행 중이면, 이 반응의 멈춤·화면 효과·흔들림은 건너뛰고 이펙트·소리만 낸다 (한 순간에 주인공은 하나). 1단계 10, 2단계 20, 3단계 30 권장")]
    [SerializeField] private int _priority = 10;

    [Tooltip("우선순위를 지키는 시간 (초, 실제 시간). 이 시간 동안 더 낮은 반응의 화면 효과를 막는다. 0이면 막지 않는다")]
    [SerializeField, Min(0f)] private float _holdPriorityDuration;

    [Header("멈춤 · 느린 연출 (실제 시간)")]
    [Tooltip("완전히 멈추는 시간 (초). 0이면 멈추지 않는다. 느린 연출과 함께 쓰면 멈춤이 끝날 때까지는 멈춤이 이긴다 (겹치면 더 느린 쪽을 쓴다)")]
    [SerializeField, Min(0f)] private float _freezeDuration;

    [Tooltip("느린 연출 속도 (0~1). 1이면 쓰지 않는다. 0.05면 아주 느리게 계속 흐른다")]
    [SerializeField, Range(0f, 1f)] private float _slowScale = 1f;

    [Tooltip("느린 연출 시간 (초, 실제 시간)")]
    [SerializeField, Min(0f)] private float _slowDuration;

    [Tooltip("멈춤 · 느린 연출 동안 카메라 회전 배율 (0~1). 1이면 그대로 돈다. 시점이 마우스대로 휙휙 돌면 느려진 느낌이 깨지므로 낮춘다")]
    [SerializeField, Range(0f, 1f)] private float _cameraLookScale = 1f;

    [Header("화면 효과 (실제 시간)")]
    [SerializeField] private ScreenEffect _screenEffect = ScreenEffect.None;

    [SerializeField, Range(0f, 1f)] private float _screenStrength = 0.8f;

    [SerializeField, Min(0f)] private float _screenFadeIn = 0.05f;

    [SerializeField, Min(0f)] private float _screenHold = 0.3f;

    [SerializeField, Min(0f)] private float _screenFadeOut = 0.2f;

    [Header("카메라 흔들림")]
    [Tooltip("비우면 흔들지 않는다. 기획: 적의 강공격에만 쓴다")]
    [SerializeField] private CameraShakePreset _cameraShake;

    [SerializeField, Min(0f)] private float _cameraShakeStrength = 1f;

    [Header("이펙트 · 소리")]
    [Tooltip("반응 위치에 만들 이펙트 (금빛 불꽃 등). 비우면 만들지 않는다")]
    [SerializeField] private GameObject _effectPrefab;

    [Tooltip("이펙트를 지우기까지의 시간 (초)")]
    [SerializeField, Min(0.1f)] private float _effectLifetime = 2f;

    [SerializeField] private SoundCue _sound;

    public int Priority => _priority;
    public float HoldPriorityDuration => _holdPriorityDuration;
    public float FreezeDuration => _freezeDuration;
    public float SlowScale => _slowScale;
    public float SlowDuration => _slowDuration;
    public float CameraLookScale => _cameraLookScale;
    public ScreenEffect ScreenEffectType => _screenEffect;
    public float ScreenStrength => _screenStrength;
    public float ScreenFadeIn => _screenFadeIn;
    public float ScreenHold => _screenHold;
    public float ScreenFadeOut => _screenFadeOut;
    public CameraShakePreset CameraShake => _cameraShake;
    public float CameraShakeStrength => _cameraShakeStrength;
    public GameObject EffectPrefab => _effectPrefab;
    public float EffectLifetime => _effectLifetime;
    public SoundCue Sound => _sound;

    // 멈춤 · 느린 연출 · 화면 효과 · 흔들림처럼 화면 전체에 걸리는 것이 있는지
    public bool HasScreenLevelEffect =>
        _freezeDuration > 0f
        || (_slowScale < 1f && _slowDuration > 0f)
        || _screenEffect != ScreenEffect.None
        || _cameraShake != null;
}
