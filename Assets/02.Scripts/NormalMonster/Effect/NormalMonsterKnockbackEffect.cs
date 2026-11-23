using UnityEngine;

// 넉백당한 일반 몬스터를 눈에 띄게 한다. 몸이 붉게 번쩍였다가 식고, 밀려나는 동안 발밑에서 흙먼지와 끌린 자국이 남는다.
// NormalMonsterAI가 넉백을 (다시) 시작할 때 Play를 호출한다.
// 섬광은 몸 렌더러에 섬광 머티리얼을 잠깐 덧붙이고 세기만 MaterialPropertyBlock으로 바꾼다. 원래 머티리얼은 건드리지 않는다.
// 흙먼지 이펙트는 몬스터마다 처음 한 번만 만들어 재사용한다. 몬스터가 돌아도 끌린 자국이 같이 돌지 않게 부모 없이 둔다.
[RequireComponent(typeof(NormalMonsterMove))]
public class NormalMonsterKnockbackEffect : MonoBehaviour
{
    // 섬광 셰이더(NormalMonster/KnockbackFlash)의 세기. 1이 가장 밝고 0이면 보이지 않는다.
    private static readonly int FlashAmountId = Shader.PropertyToID("_FlashAmount");
    private const float FullFlash = 1f;
    private const float NoFlash = 0f;

    [Header("몸 섬광")]
    [Tooltip("섬광을 덧그릴 몸 렌더러(Demon-mesh)")]
    [SerializeField]
    private Renderer _bodyRenderer;

    [Tooltip("몸 위에 덧그리는 섬광 머티리얼(NormalMonster/KnockbackFlash). 비워 두면 섬광 없이 흙먼지만 낸다")]
    [SerializeField]
    private Material _flashMaterial;

    [Tooltip("섬광이 가장 밝은 상태에서 꺼질 때까지 걸리는 시간(초)")]
    [SerializeField, Min(0.01f)]
    private float _flashDuration = 0.35f;

    [Header("흙먼지")]
    [Tooltip("흙먼지 이펙트 프리팹(NormalMonsterKnockbackDust가 붙은 것). 비워 두면 흙먼지를 내지 않는다")]
    [SerializeField]
    private NormalMonsterKnockbackDust _dustPrefab;

    [Tooltip("밀려나는 동안 이 거리(m)만큼 움직일 때마다 발밑에 흙먼지와 끌린 자국을 남긴다")]
    [SerializeField, Min(0.05f)]
    private float _dustSpacing = 0.3f;

    private NormalMonsterMove _move;
    private MaterialPropertyBlock _propertyBlock;

    // 원래 머티리얼 목록과, 끝에 섬광 머티리얼을 붙인 목록. 넉백할 때마다 배열을 새로 만들지 않도록 Awake에서 만든다.
    private Material[] _bodyMaterials;
    private Material[] _flashingMaterials;
    private bool _isFlashing;
    private float _flashElapsed;

    private NormalMonsterKnockbackDust _dust;
    private bool _isTrailing;
    private Vector3 _trailDirection;
    private Vector3 _lastDustPosition;

    private void Awake()
    {
        _move = GetComponent<NormalMonsterMove>();
        _propertyBlock = new MaterialPropertyBlock();

        if (_bodyRenderer != null && _flashMaterial != null)
        {
            _bodyMaterials = _bodyRenderer.sharedMaterials;
            _flashingMaterials = new Material[_bodyMaterials.Length + 1];
            _bodyMaterials.CopyTo(_flashingMaterials, 0);
            _flashingMaterials[_bodyMaterials.Length] = _flashMaterial;
        }

        if (_dustPrefab != null)
        {
            _dust = Instantiate(_dustPrefab);
        }
    }

    private void OnDisable()
    {
        // 풀로 돌아갈 때 섬광 머티리얼이 붙은 채로 남지 않게 한다.
        StopFlash();
        _isTrailing = false;
    }

    private void OnDestroy()
    {
        // 부모 없이 만든 흙먼지 이펙트는 몬스터와 함께 지운다.
        if (_dust != null)
        {
            Destroy(_dust.gameObject);
        }
    }

    private void Update()
    {
        if (_isFlashing)
        {
            UpdateFlash();
        }

        if (_isTrailing)
        {
            UpdateTrail();
        }
    }

    // direction 쪽으로 밀려나기 시작할 때 호출한다. 넉백 중에 다시 밀리면 처음부터 다시 번쩍인다.
    public void Play(Vector3 direction)
    {
        StartFlash();

        if (_dust == null)
            return;

        direction.y = 0f;
        _trailDirection = direction.sqrMagnitude > 0f ? direction.normalized : -transform.forward;
        _lastDustPosition = transform.position;
        _isTrailing = true;
        _dust.PlayBurst(_lastDustPosition, _trailDirection);
    }

    private void StartFlash()
    {
        if (_flashingMaterials == null)
            return;

        if (!_isFlashing)
        {
            _bodyRenderer.sharedMaterials = _flashingMaterials;
            _isFlashing = true;
        }

        _flashElapsed = 0f;
        SetFlashAmount(FullFlash);
    }

    // 처음에 확 밝았다가 빠르게 식도록 남은 비율의 제곱으로 줄인다.
    private void UpdateFlash()
    {
        _flashElapsed += Time.deltaTime;
        float remaining = 1f - _flashElapsed / _flashDuration;
        if (remaining <= 0f)
        {
            StopFlash();
            return;
        }

        SetFlashAmount(remaining * remaining);
    }

    private void StopFlash()
    {
        if (!_isFlashing)
            return;

        _isFlashing = false;
        SetFlashAmount(NoFlash);
        _bodyRenderer.sharedMaterials = _bodyMaterials;
    }

    // EnemyDissolve도 같은 렌더러에 값을 쓰므로, 기존 값을 읽어 섬광 세기만 바꾼다.
    private void SetFlashAmount(float amount)
    {
        _bodyRenderer.GetPropertyBlock(_propertyBlock);
        _propertyBlock.SetFloat(FlashAmountId, amount);
        _bodyRenderer.SetPropertyBlock(_propertyBlock);
    }

    // 밀려나는 동안 일정 거리마다 흙먼지를 남기고, 밀려나기가 끝나면 멈춘다.
    private void UpdateTrail()
    {
        Vector3 position = transform.position;
        Vector3 moved = position - _lastDustPosition;
        moved.y = 0f;
        if (moved.sqrMagnitude >= _dustSpacing * _dustSpacing)
        {
            _dust.EmitTrail(position, _trailDirection);
            _lastDustPosition = position;
        }

        if (!_move.IsKnockedBack)
        {
            _isTrailing = false;
        }
    }
}
