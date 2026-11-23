using UnityEngine;

// 일반 몬스터의 몸을 잠깐 빛나게 한다. 피격(흰빛)·넉백(붉은빛)처럼 부르는 쪽이 색·채움 정도·시간을 정한다.
// 몸 렌더러에 섬광 머티리얼(NormalMonster/BodyFlash)을 잠깐 덧붙이고, 색과 세기는 MaterialPropertyBlock으로 바꾼다.
// 원래 머티리얼은 건드리지 않는다. 빛나는 도중에 다시 부르면 새 섬광으로 처음부터 다시 빛난다.
public class NormalMonsterBodyFlash : MonoBehaviour
{
    // 섬광 셰이더의 색(HDR), 몸 전체 채움 정도, 세기. 세기는 1이 가장 밝고 0이면 보이지 않는다.
    private static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");
    private static readonly int FillId = Shader.PropertyToID("_Fill");
    private static readonly int FlashAmountId = Shader.PropertyToID("_FlashAmount");
    private const float FullFlash = 1f;
    private const float NoFlash = 0f;

    [Tooltip("섬광을 덧그릴 몸 렌더러(Demon-mesh)")]
    [SerializeField]
    private Renderer _bodyRenderer;

    [Tooltip("몸 위에 덧그리는 섬광 머티리얼(NormalMonster/BodyFlash). 비워 두면 빛나지 않는다")]
    [SerializeField]
    private Material _flashMaterial;

    private MaterialPropertyBlock _propertyBlock;

    // 원래 머티리얼 목록과, 끝에 섬광 머티리얼을 붙인 목록. 빛날 때마다 배열을 새로 만들지 않도록 Awake에서 만든다.
    private Material[] _bodyMaterials;
    private Material[] _flashingMaterials;
    private bool _isFlashing;
    private float _elapsed;
    private float _duration;

    private void Awake()
    {
        _propertyBlock = new MaterialPropertyBlock();

        if (_bodyRenderer != null && _flashMaterial != null)
        {
            _bodyMaterials = _bodyRenderer.sharedMaterials;
            _flashingMaterials = new Material[_bodyMaterials.Length + 1];
            _bodyMaterials.CopyTo(_flashingMaterials, 0);
            _flashingMaterials[_bodyMaterials.Length] = _flashMaterial;
        }
    }

    private void OnDisable()
    {
        // 풀로 돌아갈 때 섬광 머티리얼이 붙은 채로 남지 않게 한다.
        Stop();
    }

    private void Update()
    {
        if (_isFlashing)
        {
            UpdateFlash();
        }
    }

    // color(HDR)로 빛났다가 duration(초)에 걸쳐 식는다. fill이 클수록 가장자리뿐 아니라 몸 전체가 밝아진다.
    public void Play(Color color, float fill, float duration)
    {
        if (_flashingMaterials == null || duration <= 0f)
            return;

        if (!_isFlashing)
        {
            _bodyRenderer.sharedMaterials = _flashingMaterials;
            _isFlashing = true;
        }

        _elapsed = 0f;
        _duration = duration;

        // EnemyDissolve도 같은 렌더러에 값을 쓰므로, 기존 값을 읽어 섬광 값만 바꾼다.
        _bodyRenderer.GetPropertyBlock(_propertyBlock);
        _propertyBlock.SetColor(FlashColorId, color);
        _propertyBlock.SetFloat(FillId, fill);
        _propertyBlock.SetFloat(FlashAmountId, FullFlash);
        _bodyRenderer.SetPropertyBlock(_propertyBlock);
    }

    // 처음에 확 밝았다가 빠르게 식도록 남은 비율의 제곱으로 줄인다.
    private void UpdateFlash()
    {
        _elapsed += Time.deltaTime;
        float remaining = 1f - _elapsed / _duration;
        if (remaining <= 0f)
        {
            Stop();
            return;
        }

        SetFlashAmount(remaining * remaining);
    }

    private void Stop()
    {
        if (!_isFlashing)
            return;

        _isFlashing = false;
        SetFlashAmount(NoFlash);
        _bodyRenderer.sharedMaterials = _bodyMaterials;
    }

    private void SetFlashAmount(float amount)
    {
        _bodyRenderer.GetPropertyBlock(_propertyBlock);
        _propertyBlock.SetFloat(FlashAmountId, amount);
        _bodyRenderer.SetPropertyBlock(_propertyBlock);
    }
}
