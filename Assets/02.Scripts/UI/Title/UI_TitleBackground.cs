using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// 타이틀 배경의 시간 흐름. 씬이 열리면(게임을 처음 켰을 때도, 엔딩에서 돌아왔을 때도) 먼저 시작 연출을 한 번 한다:
// 까맣게 그을린 화면 → 아래부터 식으며 재가 떨어지고 푸른 밤이 드러남. 끝나면 IntroFinished를 알린다.
// 그 뒤로 아래 순서를 계속 되풀이한다.
// 푸른 밤 → 불길이 오른쪽 위부터 왼쪽 아래까지 화면을 태움 → 붉은 밤 → 불이 식으며 재가 내려앉고 푸른 밤으로 돌아옴
// 그림 효과(달빛·안개·아지랑이·연기·불똥·재·불길 경계)는 HUD/Title Background 셰이더가 그리고, 여기서는 진행 값(_Intro, _Burn, _Cool)만 움직인다.
// 실행 중 머티리얼을 복제해 쓰므로 원본 머티리얼 에셋은 바뀌지 않는다.
[RequireComponent(typeof(RawImage))]
public class UI_TitleBackground : MonoBehaviour
{
    private static readonly int BurnId = Shader.PropertyToID("_Burn");
    private static readonly int CoolId = Shader.PropertyToID("_Cool");
    private static readonly int IntroId = Shader.PropertyToID("_Intro");

    // 시작할 때 그을린 화면을 그대로 보여 주는 시간 (초)
    [SerializeField]
    private float _introHoldDuration = 0.8f;

    // 그을린 화면이 식어 푸른 밤이 다 드러나는 시간 (초)
    [SerializeField]
    private float _introDuration = 4f;

    // 푸른 밤을 보여 주는 시간 (초)
    [SerializeField]
    private float _nightDuration = 6f;

    // 불길이 화면을 다 태우는 시간 (초)
    [SerializeField]
    private float _burnDuration = 3f;

    // 붉은 밤을 보여 주는 시간 (초)
    [SerializeField]
    private float _fireDuration = 18f;

    // 불이 식어 푸른 밤으로 돌아오는 시간 (초)
    [SerializeField]
    private float _coolDuration = 3.5f;

    private RawImage _image;
    private Material _material;
    private Coroutine _cycleRoutine;

    // 시작 연출이 끝나 푸른 밤이 다 드러났을 때
    public event Action IntroFinished;

    private void Awake()
    {
        _image = GetComponent<RawImage>();
        if (_image.material == null)
            return;

        _material = new Material(_image.material) { name = $"{_image.material.name} (Instance)" };
        _image.material = _material;
        ResetToNight();
        _material.SetFloat(IntroId, 1f);
    }

    private void OnEnable()
    {
        if (_material == null)
            return;

        ResetToNight();
        _material.SetFloat(IntroId, 1f);
        _cycleRoutine = StartCoroutine(CycleRoutine());
    }

    private void OnDisable()
    {
        if (_cycleRoutine != null)
        {
            StopCoroutine(_cycleRoutine);
            _cycleRoutine = null;
        }
    }

    private void OnDestroy()
    {
        if (_material != null)
            Destroy(_material);
    }

    private IEnumerator CycleRoutine()
    {
        yield return new WaitForSeconds(_introHoldDuration);
        yield return Animate(IntroId, _introDuration);
        _material.SetFloat(IntroId, 0f);
        IntroFinished?.Invoke();

        while (true)
        {
            yield return new WaitForSeconds(_nightDuration);
            yield return Animate(BurnId, _burnDuration);
            yield return new WaitForSeconds(_fireDuration);
            yield return Animate(CoolId, _coolDuration);
            ResetToNight();
        }
    }

    // 값을 0에서 1로 부드럽게 올린다. 시작 연출(_Intro)은 거꾸로 1에서 0으로 내린다
    private IEnumerator Animate(int propertyId, float duration)
    {
        bool isReversed = propertyId == IntroId;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float value = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            _material.SetFloat(propertyId, isReversed ? 1f - value : value);
            yield return null;
        }

        _material.SetFloat(propertyId, isReversed ? 0f : 1f);
    }

    private void ResetToNight()
    {
        _material.SetFloat(BurnId, 0f);
        _material.SetFloat(CoolId, 0f);
    }
}
