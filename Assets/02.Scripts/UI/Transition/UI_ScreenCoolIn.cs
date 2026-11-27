using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// 씬이 열릴 때의 화면 전환. 까맣게 그을린 화면(타이틀·엔딩에서 불타 넘어온 마지막 모습)으로 시작해,
// 잠시 뒤 아래부터 식으며 재가 떨어지고 게임 화면이 드러난다. 다 드러나면 캔버스를 끈다.
// 그림은 HUD/Screen Cool 셰이더가 그리고, 여기서는 진행 값(_Cool)만 움직인다.
// 실행 중 머티리얼을 복제해 쓰므로 원본 머티리얼 에셋은 바뀌지 않는다. 시간이 느려져 있어도 같은 빠르기로 흐르도록 실제 시간을 쓴다.
// 씬을 불러온 직후에는 한 프레임이 몇 초씩 걸리기도 해서, 한 프레임에 흐르는 시간을 MaxFrameStep으로 묶어 연출이 건너뛰어지지 않게 한다.
// 화면이 다 드러나기 전까지(그을린 화면을 보여 주는 동안 + 식는 동안) IsPlaying이 true다. 일시정지 메뉴가 이 동안 열리지 않게 본다.
// 플레이어 첫 등장(PlayerEntrance)도 여기서 맞춘다: 화면이 걷히는 동안 플레이어는 조작이 막힌 채 무릎 꿇은 자세로 있다가,
// 화면이 걷히는 진행도가 _standUpProgress에 이르면 바로 일어난다 (_playPlayerEntrance로 끌 수 있다).
// 게임 씬에 하나만 둔다.
[RequireComponent(typeof(Canvas))]
public class UI_ScreenCoolIn : MonoBehaviour
{
    private static readonly int CoolId = Shader.PropertyToID("_Cool");

    // 한 프레임에 흐르는 시간의 상한 (초). 30fps 한 프레임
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

    // 화면이 이만큼(0~1) 걷히면 일어나기 시작한다. 셰이더상 이쯤이면 플레이어 주변이 다 드러나 있다
    [SerializeField, Range(0f, 1f)]
    private float _standUpProgress = 0.55f;

    private readonly PlayerEntrance _entrance = new PlayerEntrance();

    private Canvas _canvas;
    private Material _material;

    // 화면이 아직 다 드러나지 않았는지 (씬이 열린 직후부터 캔버스를 끌 때까지)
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
