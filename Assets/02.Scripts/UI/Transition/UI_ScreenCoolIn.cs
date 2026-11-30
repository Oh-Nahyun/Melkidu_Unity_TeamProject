using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// 씬이 열릴 때의 화면 전환
[RequireComponent(typeof(Canvas))]
public class UI_ScreenCoolIn : MonoBehaviour
{
    private static readonly int CoolId = Shader.PropertyToID("_Cool");

    // 한 프레임에 흐르는 시간의 상한 (초)
    private const float MaxFrameStep = 1f / 30f;

    // 그을린 화면을 덮는 전체 화면 그림
    [SerializeField]
    private Graphic _overlay;

    // 시작할 때 그을린 화면을 그대로 보여 주는 시간 (초)
    [SerializeField]
    private float _holdDuration = 0.8f;

    // 다 식어 게임 화면이 드러나는 시간 (초)
    [SerializeField]
    private float _coolDuration = 3.5f;

    // 화면이 걷히는 동안 플레이어를 무릎 꿇린 채 두었다가, 다 걷히면 일어나게 할지
    [SerializeField]
    private bool _playPlayerEntrance = true;

    // 화면이 이만큼(0~1) 걷히면 일어나기 시작한다
    [SerializeField, Range(0f, 1f)]
    private float _standUpProgress = 0.55f;

    private readonly PlayerEntrance _entrance = new PlayerEntrance();

    private Canvas _canvas;
    private Material _material;

    // 화면이 아직 다 드러나지 않았는지
    public bool IsPlaying { get; private set; } = true;

    private void Awake()
    {
        _canvas = GetComponent<Canvas>();
        if (_overlay == null || _overlay.material == null || !_overlay.material.HasProperty(CoolId))
            return;

        Material source = _overlay.material;
        _material = new Material(source) { name = $"{source.name} (Instance)" };
        _overlay.material = _material;
        SetCool(0f);
    }

    private IEnumerator Start()
    {
        _canvas.enabled = true;
        SetCool(0f);
        if (_playPlayerEntrance)
            _entrance.Begin(true);

        float held = 0f;
        while (held < _holdDuration)
        {
            held += FrameStep();
            _entrance.Tick();
            yield return null;
        }

        float elapsed = 0f;
        while (elapsed < _coolDuration)
        {
            elapsed += FrameStep();
            float cool = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / _coolDuration));
            SetCool(cool);
            _entrance.Tick();
            if (cool >= _standUpProgress)
                _entrance.Finish();

            yield return null;
        }

        SetCool(1f);
        _canvas.enabled = false;
        IsPlaying = false;
        _entrance.Finish();
    }

    // 연출 도중 꺼지면(오브젝트를 끄는 등) 다시 켜지기 전까지는 재생 중으로 보지 않는다
    private void OnDisable()
    {
        IsPlaying = false;
        _entrance.Finish();
    }

    private void OnDestroy()
    {
        if (_material != null)
            Destroy(_material);
    }

    private static float FrameStep()
    {
        return Mathf.Min(Time.unscaledDeltaTime, MaxFrameStep);
    }

    private void SetCool(float value)
    {
        if (_material != null)
            _material.SetFloat(CoolId, value);
    }
}
