using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// 타이틀 배경의 시간 흐름. 아래 순서를 계속 되풀이한다.
// 푸른 밤 → 불길이 오른쪽 위부터 왼쪽 아래까지 화면을 태움 → 붉은 밤 → 불이 식으며 재가 내려앉고 푸른 밤으로 돌아옴
// 그림 효과(달빛·안개·아지랑이·연기·불똥·재·불길 경계)는 HUD/Title Background 셰이더가 그리고, 여기서는 진행 값(_Burn, _Cool)만 움직인다.
// 실행 중 머티리얼을 복제해 쓰므로 원본 머티리얼 에셋은 바뀌지 않는다.
[RequireComponent(typeof(RawImage))]
public class UI_TitleBackground : MonoBehaviour
{
    private static readonly int BurnId = Shader.PropertyToID("_Burn");
    private static readonly int CoolId = Shader.PropertyToID("_Cool");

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

    private void Awake()
    {
        _image = GetComponent<RawImage>();
        if (_image.material == null)
            return;

        _material = new Material(_image.material) { name = $"{_image.material.name} (Instance)" };
        _image.material = _material;
        ResetToNight();
    }

    private void OnEnable()
    {
        if (_material == null)
            return;

        ResetToNight();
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
        while (true)
        {
            yield return new WaitForSeconds(_nightDuration);
            yield return Animate(BurnId, _burnDuration);
            yield return new WaitForSeconds(_fireDuration);
            yield return Animate(CoolId, _coolDuration);
            ResetToNight();
        }
    }

    // 값을 0에서 1로 부드럽게 올린다
    private IEnumerator Animate(int propertyId, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            _material.SetFloat(propertyId, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration)));
            yield return null;
        }

        _material.SetFloat(propertyId, 1f);
    }

    private void ResetToNight()
    {
        _material.SetFloat(BurnId, 0f);
        _material.SetFloat(CoolId, 0f);
    }
}
