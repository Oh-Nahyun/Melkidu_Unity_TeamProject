using UnityEngine;

// 보스가 맞을 때 몸 전체를 잠깐 빛나게 한다 (HitFlash). 보스 루트(BossHealth 가 있는 오브젝트)에 붙인다.
// 보스 몸 · 검 렌더러에 덧그리기 섬광 머티리얼(NormalMonster/BodyFlash 셰이더)을 잠깐 덧붙이고, 색 · 세기는 MaterialPropertyBlock 으로 바꾼다.
// 스킬처럼 큰 공격(밀어내는 공격)에 맞으면 더 밝고 조금 더 길게 빛난다. 쓰러졌거나 은신 중이면 빛나지 않는다.
// 다른 연출이 렌더러 머티리얼을 바꿔 두었을 수 있으므로, 원래 목록을 저장해 되돌리지 않고 섬광 머티리얼만 붙였다 뗀다.
[RequireComponent(typeof(BossHealth))]
public class BossHitFlash : MonoBehaviour
{
    // 섬광 셰이더의 색(HDR), 몸 전체 채움 정도, 세기(1 이 가장 밝고 0 이면 보이지 않는다)
    private static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");
    private static readonly int FillId = Shader.PropertyToID("_Fill");
    private static readonly int FlashAmountId = Shader.PropertyToID("_FlashAmount");

    [Tooltip("몸 위에 덧그리는 섬광 머티리얼 (NormalMonster/BodyFlash 셰이더, M_BossHitFlash). 비워 두면 빛나지 않는다")]
    [SerializeField] private Material _flashMaterial;

    [Tooltip("일반 공격에 맞았을 때 섬광 색 (HDR)")]
    [SerializeField, ColorUsage(false, true)] private Color _flashColor = new Color(2.2f, 2.1f, 2f, 1f);

    [Tooltip("스킬 · 강공격(밀어내는 공격)에 맞았을 때 섬광 색 (HDR)")]
    [SerializeField, ColorUsage(false, true)] private Color _largeFlashColor = new Color(3.2f, 2.4f, 1.8f, 1f);

    [Tooltip("가장자리뿐 아니라 몸 전체가 밝아지는 정도 (0 = 가장자리만, 1 = 몸 전체)")]
    [SerializeField, Range(0f, 1f)] private float _fill = 0.35f;

    [Tooltip("일반 공격에 맞았을 때 빛났다가 식는 시간 (초)")]
    [SerializeField, Min(0.01f)] private float _duration = 0.12f;

    [Tooltip("스킬 · 강공격에 맞았을 때 빛났다가 식는 시간 (초)")]
    [SerializeField, Min(0.01f)] private float _largeDuration = 0.2f;

    private BossHealth _bossHealth;
    private BossMove _bossMove;
    private Renderer[] _renderers;
    private MaterialPropertyBlock _propertyBlock;
    private bool _isFlashing;
    private float _elapsed;
    private float _flashDuration;

    private void Awake()
    {
        _bossHealth = GetComponent<BossHealth>();
        _bossMove = GetComponent<BossMove>();
        _propertyBlock = new MaterialPropertyBlock();
        _renderers = FindBodyRenderers();
    }

    private void OnEnable()
    {
        _bossHealth.Damaged += HandleDamaged;
    }

    private void OnDisable()
    {
        _bossHealth.Damaged -= HandleDamaged;
        StopFlash();
    }

    private void Update()
    {
        if (!_isFlashing) return;

        _elapsed += Time.deltaTime;
        float amount = 1f - Mathf.Clamp01(_elapsed / _flashDuration);
        SetFlashAmount(amount);

        if (amount <= 0f)
            StopFlash();
    }

    private void HandleDamaged(DamageInfo damageInfo)
    {
        if (_flashMaterial == null || _bossHealth.IsDead) return;
        if (_bossMove != null && _bossMove.IsStealthed) return;

        bool isLarge = damageInfo.Knockback != KnockbackType.None;
        Play(isLarge ? _largeFlashColor : _flashColor, isLarge ? _largeDuration : _duration);
    }

    // color 로 빛났다가 duration 초에 걸쳐 식는다. 빛나는 도중에 다시 맞으면 처음부터 다시 빛난다
    private void Play(Color color, float duration)
    {
        if (!_isFlashing)
            AttachFlashMaterial();

        _isFlashing = true;
        _elapsed = 0f;
        _flashDuration = duration;

        foreach (Renderer bodyRenderer in _renderers)
        {
            if (bodyRenderer == null) continue;

            bodyRenderer.GetPropertyBlock(_propertyBlock);
            _propertyBlock.SetColor(FlashColorId, color);
            _propertyBlock.SetFloat(FillId, _fill);
            _propertyBlock.SetFloat(FlashAmountId, 1f);
            bodyRenderer.SetPropertyBlock(_propertyBlock);
        }
    }

    private void SetFlashAmount(float amount)
    {
        foreach (Renderer bodyRenderer in _renderers)
        {
            if (bodyRenderer == null) continue;

            bodyRenderer.GetPropertyBlock(_propertyBlock);
            _propertyBlock.SetFloat(FlashAmountId, amount);
            bodyRenderer.SetPropertyBlock(_propertyBlock);
        }
    }

    private void StopFlash()
    {
        if (!_isFlashing) return;

        _isFlashing = false;
        DetachFlashMaterial();
    }

    // 렌더러마다 지금 머티리얼 목록 끝에 섬광 머티리얼을 붙인다
    private void AttachFlashMaterial()
    {
        foreach (Renderer bodyRenderer in _renderers)
        {
            if (bodyRenderer == null) continue;

            Material[] current = bodyRenderer.sharedMaterials;
            if (System.Array.IndexOf(current, _flashMaterial) >= 0) continue;

            var withFlash = new Material[current.Length + 1];
            current.CopyTo(withFlash, 0);
            withFlash[current.Length] = _flashMaterial;
            bodyRenderer.sharedMaterials = withFlash;
        }
    }

    // 렌더러마다 붙였던 섬광 머티리얼만 뗀다 (그 사이 다른 연출이 바꾼 머티리얼은 그대로 둔다)
    private void DetachFlashMaterial()
    {
        foreach (Renderer bodyRenderer in _renderers)
        {
            if (bodyRenderer == null) continue;

            Material[] current = bodyRenderer.sharedMaterials;
            int flashIndex = System.Array.IndexOf(current, _flashMaterial);
            if (flashIndex < 0) continue;

            var withoutFlash = new Material[current.Length - 1];
            for (int i = 0, j = 0; i < current.Length; i++)
            {
                if (i != flashIndex)
                    withoutFlash[j++] = current[i];
            }

            bodyRenderer.sharedMaterials = withoutFlash;
        }
    }

    // 보스 몸(스킨드 메시)과 들고 있는 검(메시) 렌더러. 파티클 · 트레일 렌더러는 빼고 찾는다
    private Renderer[] FindBodyRenderers()
    {
        var bodyRenderers = new System.Collections.Generic.List<Renderer>();
        foreach (Renderer candidate in GetComponentsInChildren<Renderer>(true))
        {
            if (candidate is SkinnedMeshRenderer || candidate is MeshRenderer)
                bodyRenderers.Add(candidate);
        }

        return bodyRenderers.ToArray();
    }
}
