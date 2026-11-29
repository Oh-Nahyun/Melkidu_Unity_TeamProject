using UnityEngine;

// 보스 공격 예고 표시. 보스 루트에 붙인다.
// 빨강(패링 가능) : 손잡이에서 칼끝으로 칼날을 타고 번지는 짧고 날카로운 검붉은 섬광, 끝에 칼끝 십자 섬광 (요청하면 빨간 연기도 함께)
// 보라(패링 불가) : 칼에 감기며 피어오르는 검보라 연기
// 패링 창은 여기서 다루지 않고, 각 패턴이 BossPatternBase 를 통해 BossParryable 에 연다
public class BossTelegraph : MonoBehaviour
{
    [Header("빨강 예고 섬광 색 (HDR)")]
    [SerializeField, ColorUsage(false, true)] private Color _parryableColor = new Color(1.8f, 0.05f, 0.04f, 1f);

    [Header("빨강 예고 섬광 셰이더 (Boss/TelegraphGlint)")]
    [SerializeField] private Shader _flashShader;

    [Header("칼날 섬광 폭 (m)")]
    [SerializeField, Min(0.01f)] private float _bladeFlashWidth = 0.2f;

    [Header("칼날 섬광이 손잡이에서 칼끝까지 지나가는 시간 (초)")]
    [SerializeField, Min(0.01f)] private float _sweepDuration = 0.22f;

    [Header("빨강 예고 전체 시간 (초). 칼끝 섬광이 사라질 때까지")]
    [SerializeField, Min(0.05f)] private float _flashDuration = 0.5f;

    [Header("칼끝 십자 섬광 크기 (m)")]
    [SerializeField, Min(0.05f)] private float _tipFlareSize = 1.5f;

    [Header("보라 예고 연기 (비워두면 없음. 반복, World 시뮬레이션, 칼 방향 = 로컬 +Z)")]
    [SerializeField] private ParticleSystem _unparryableSmokePrefab;

    [Header("보라 예고 연기를 뿜는 시간 (초)")]
    [SerializeField, Min(0.05f)] private float _smokeDuration = 0.6f;

    [Header("빨강 예고에 함께 뿜는 빨간 연기 (비워두면 없음). 연기도 함께 요청한 빨강 예고(예: X자 검기)에만 쓴다")]
    [SerializeField] private ParticleSystem _parryableSmokePrefab;

    /// <summary>
    /// 섬광 셰이더 프로퍼티 ID
    /// </summary>
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private static readonly int ModeId = Shader.PropertyToID("_Mode");
    private static readonly int ProgressId = Shader.PropertyToID("_Progress");
    private static readonly int AfterglowId = Shader.PropertyToID("_Afterglow");
    private static readonly int FadeId = Shader.PropertyToID("_Fade");
    private static readonly int BladeMarginId = Shader.PropertyToID("_BladeMargin");

    /// <summary>
    /// 섬광 셰이더의 모양 값 (0 = 칼날, 1 = 칼끝)
    /// </summary>
    private const float BladeMode = 0f;

    private const float TipMode = 1f;

    /// <summary>
    /// 칼날 섬광 사각형에서 칼날 밖으로 남겨 두는 여백 비율 (한쪽 끝)
    /// </summary>
    private const float BladeMargin = 0.1f;

    /// <summary>
    /// 칼날 섬광이 칼끝에 거의 닿았을 때 칼끝 섬광을 터뜨리는 비율 (칼날 섬광 시간 대비)
    /// </summary>
    private const float TipFlareStartRatio = 0.85f;

    /// <summary>
    /// 칼끝 섬광이 가장 커지는 시점 (칼끝 섬광 시간 대비 비율)과 그때부터 줄어드는 비율
    /// </summary>
    private const float TipFlarePeakRatio = 0.2f;

    private const float TipFlareShrink = 0.5f;

    /// <summary>
    /// 칼날을 다 지나간 뒤 칼날에 남는 잔광 세기
    /// </summary>
    private const float MaxAfterglow = 0.2f;

    private Material _flashMaterial;
    private SwordTelegraph _rightSword;
    private SwordTelegraph _leftSword;
    private Camera _camera;

    private void Awake()
    {
        if (_flashShader != null)
        {
            _flashMaterial = new Material(_flashShader) { hideFlags = HideFlags.DontSave };
            _flashMaterial.SetFloat(BladeMarginId, BladeMargin);
        }

        FindSwordTrails(out BossSwordTrail rightTrail, out BossSwordTrail leftTrail);
        _rightSword = new SwordTelegraph(rightTrail, _flashMaterial, _unparryableSmokePrefab, _parryableSmokePrefab,
            transform);
        _leftSword = new SwordTelegraph(leftTrail, _flashMaterial, _unparryableSmokePrefab, _parryableSmokePrefab,
            transform);
    }

    private void OnDisable()
    {
        StopAll();
    }

    private void OnDestroy()
    {
        _rightSword.Destroy();
        _leftSword.Destroy();

        if (_flashMaterial != null) Destroy(_flashMaterial);
    }

    private void LateUpdate()
    {
        if (_camera == null)
            _camera = Camera.main;

        Vector3 cameraPosition = (_camera != null) ? _camera.transform.position : transform.position;
        float deltaTime = Time.deltaTime;

        _rightSword.Tick(deltaTime, cameraPosition, this);
        _leftSword.Tick(deltaTime, cameraPosition, this);
    }

    // 무기 예고를 보여 준다. 빨강은 칼날 섬광, 보라는 검보라 연기.
    // withSmoke 면 빨강 예고에도 칼에서 빨간 연기를 함께 뿜는다
    public void FlashWeapon(BossTelegraphType type, bool isLeftHand = false, bool withSmoke = false)
    {
        SwordTelegraph sword = isLeftHand ? _leftSword : _rightSword;

        if (type == BossTelegraphType.Parryable)
        {
            sword.PlayFlash();

            if (withSmoke)
                sword.PlayParryableSmoke(_smokeDuration);

            return;
        }

        sword.PlaySmoke(_smokeDuration);
    }

    // 칼에서 빨간 연기만 뿜는다 (칼날 섬광 없음). 패링할 수 없는 큰 기술의 시작을 붉은 기운과 함께 알릴 때 쓴다 (예: 패턴 9)
    public void PlayRedSmoke(bool isLeftHand = false)
    {
        SwordTelegraph sword = isLeftHand ? _leftSword : _rightSword;
        sword?.PlayParryableSmoke(_smokeDuration);
    }

    // 보이는 무기 예고를 모두 멈춘다 (패턴이 끝나거나 끊겼을 때). 이미 뿜은 연기는 마저 흩어진다
    public void StopAll()
    {
        _rightSword?.Stop();
        _leftSword?.Stop();
    }

    // 오른손 검 트레일과 그 밖의 검 트레일(왼손)을 찾는다
    private void FindSwordTrails(out BossSwordTrail rightTrail, out BossSwordTrail leftTrail)
    {
        rightTrail = BossSwordTrail.FindRightHand(transform);
        leftTrail = null;

        foreach (BossSwordTrail trail in GetComponentsInChildren<BossSwordTrail>(true))
        {
            if (trail == rightTrail) continue;

            leftTrail = trail;
            break;
        }
    }

    // 검 한 자루의 예고 표시. 칼날 섬광·칼끝 섬광 사각형과 연기 파티클을 가진다
    private class SwordTelegraph
    {
        private readonly BossSwordTrail _swordTrail;
        private readonly MeshRenderer _bladeRenderer;
        private readonly MeshRenderer _tipRenderer;
        private readonly ParticleSystem _smoke;
        private readonly ParticleSystem _parryableSmoke;
        private readonly MaterialPropertyBlock _propertyBlock = new MaterialPropertyBlock();

        private float _flashElapsed;
        private bool _isFlashing;
        private float _smokeRemaining;
        private float _parryableSmokeRemaining;

        // 연기는 검의 자식으로 두지 않는다. 검 던지기가 손에 든 검을 통째로 복제하므로, 자식으로 두면 던진 검에 섞여 들어간다
        public SwordTelegraph(BossSwordTrail swordTrail, Material flashMaterial, ParticleSystem smokePrefab,
            ParticleSystem parryableSmokePrefab, Transform smokeParent)
        {
            _swordTrail = swordTrail;

            if (_swordTrail == null) return;

            if (flashMaterial != null)
            {
                _bladeRenderer = BossTelegraphQuad.Create("BossBladeFlash", flashMaterial);
                _tipRenderer = BossTelegraphQuad.Create("BossTipFlare", flashMaterial);
            }

            if (smokePrefab != null)
                _smoke = CreateSmoke(smokePrefab, smokeParent);

            if (parryableSmokePrefab != null)
                _parryableSmoke = CreateSmoke(parryableSmokePrefab, smokeParent);
        }

        public void PlayFlash()
        {
            if (_bladeRenderer == null) return;

            _flashElapsed = 0f;
            _isFlashing = true;
            _bladeRenderer.gameObject.SetActive(true);
        }

        public void PlaySmoke(float duration)
        {
            if (_smoke == null) return;

            _smoke.Play(true);
            _smokeRemaining = duration;
        }

        public void PlayParryableSmoke(float duration)
        {
            if (_parryableSmoke == null) return;

            _parryableSmoke.Play(true);
            _parryableSmokeRemaining = duration;
        }

        public void Stop()
        {
            StopFlash();
            StopSmoke(_smoke, ref _smokeRemaining);
            StopSmoke(_parryableSmoke, ref _parryableSmokeRemaining);
        }

        public void Destroy()
        {
            if (_bladeRenderer != null) Object.Destroy(_bladeRenderer.gameObject);
            if (_tipRenderer != null) Object.Destroy(_tipRenderer.gameObject);
            if (_smoke != null) Object.Destroy(_smoke.gameObject);
            if (_parryableSmoke != null) Object.Destroy(_parryableSmoke.gameObject);
        }

        public void Tick(float deltaTime, Vector3 cameraPosition, BossTelegraph owner)
        {
            TickSmoke(_smoke, ref _smokeRemaining, deltaTime);
            TickSmoke(_parryableSmoke, ref _parryableSmokeRemaining, deltaTime);

            if (!_isFlashing) return;

            // 검이 사라졌으면(던진 검 등) 섬광도 멈춘다
            if (!_swordTrail.gameObject.activeInHierarchy)
            {
                StopFlash();
                return;
            }

            _flashElapsed += deltaTime;

            if (_flashElapsed >= owner._flashDuration)
            {
                StopFlash();
                return;
            }

            Vector3 hilt = _swordTrail.HiltEndPosition;
            Vector3 tip = _swordTrail.TipPosition;
            Quaternion rotation = GetFacingRotation(hilt, tip, cameraPosition);

            UpdateBlade(hilt, tip, rotation, owner);
            UpdateTip(tip, rotation, owner);
        }

        private void TickSmoke(ParticleSystem smoke, ref float remaining, float deltaTime)
        {
            // 로컬 시뮬레이션이라 연기가 남아 있는 동안 칼을 따라 옮겨야 칼에 감긴 채로 흩어진다
            if (smoke != null && smoke.IsAlive(true))
                FollowBlade(smoke.transform);

            if (remaining <= 0f) return;

            remaining -= deltaTime;

            if (remaining <= 0f)
                StopSmoke(smoke, ref remaining);
        }

        // 칼날 섬광 : 손잡이에서 칼끝으로 빛이 지나가고, 지나간 자리에 옅은 잔광이 남았다가 사라진다
        private void UpdateBlade(Vector3 hilt, Vector3 tip, Quaternion rotation, BossTelegraph owner)
        {
            float sweep = Mathf.Clamp01(_flashElapsed / owner._sweepDuration);
            float easedSweep = 1f - (1f - sweep) * (1f - sweep);

            float fadeTime = Mathf.Max(0.01f, owner._flashDuration - owner._sweepDuration);
            float fadeProgress = Mathf.Clamp01((_flashElapsed - owner._sweepDuration) / fadeTime);
            float fade = 1f - fadeProgress * fadeProgress;

            float bladeLength = Vector3.Distance(hilt, tip);
            float quadLength = bladeLength / (1f - BladeMargin * 2f);

            Transform bladeTransform = _bladeRenderer.transform;
            bladeTransform.SetPositionAndRotation((hilt + tip) * 0.5f, rotation);
            bladeTransform.localScale = new Vector3(owner._bladeFlashWidth, quadLength, 1f);

            _bladeRenderer.GetPropertyBlock(_propertyBlock);
            _propertyBlock.SetColor(ColorId, owner._parryableColor);
            _propertyBlock.SetFloat(ModeId, BladeMode);
            _propertyBlock.SetFloat(ProgressId, easedSweep);
            _propertyBlock.SetFloat(AfterglowId, easedSweep * MaxAfterglow);
            _propertyBlock.SetFloat(FadeId, fade);
            _bladeRenderer.SetPropertyBlock(_propertyBlock);
        }

        // 칼끝 섬광 : 칼날 섬광이 칼끝에 닿을 때 빠르게 커졌다가 줄어들며 사라진다
        private void UpdateTip(Vector3 tip, Quaternion rotation, BossTelegraph owner)
        {
            float startTime = owner._sweepDuration * TipFlareStartRatio;

            if (_flashElapsed < startTime)
            {
                _tipRenderer.gameObject.SetActive(false);
                return;
            }

            float duration = Mathf.Max(0.01f, owner._flashDuration - startTime);
            float progress = Mathf.Clamp01((_flashElapsed - startTime) / duration);

            float scale;
            float fade;

            if (progress < TipFlarePeakRatio)
            {
                float rise = progress / TipFlarePeakRatio;
                scale = 1f - (1f - rise) * (1f - rise);
                fade = 1f;
            }
            else
            {
                float fall = (progress - TipFlarePeakRatio) / (1f - TipFlarePeakRatio);
                scale = 1f - fall * TipFlareShrink;
                fade = 1f - fall * fall;
            }

            Transform tipTransform = _tipRenderer.transform;
            tipTransform.SetPositionAndRotation(tip, rotation);
            tipTransform.localScale = Vector3.one * (owner._tipFlareSize * scale);
            _tipRenderer.gameObject.SetActive(true);

            _tipRenderer.GetPropertyBlock(_propertyBlock);
            _propertyBlock.SetColor(ColorId, owner._parryableColor);
            _propertyBlock.SetFloat(ModeId, TipMode);
            _propertyBlock.SetFloat(FadeId, fade);
            _tipRenderer.SetPropertyBlock(_propertyBlock);
        }

        private void StopFlash()
        {
            _isFlashing = false;

            if (_bladeRenderer != null) _bladeRenderer.gameObject.SetActive(false);
            if (_tipRenderer != null) _tipRenderer.gameObject.SetActive(false);
        }

        private static void StopSmoke(ParticleSystem smoke, ref float remaining)
        {
            remaining = 0f;

            if (smoke != null)
                smoke.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        // 칼 연기. 칼 방향(손잡이 → 칼끝)이 +Z 가 되게 칼 가운데에 놓고, 칼날 길이만큼 퍼뜨려 뿜는다
        private ParticleSystem CreateSmoke(ParticleSystem smokePrefab, Transform parent)
        {
            ParticleSystem smoke = Object.Instantiate(smokePrefab, parent);
            FollowBlade(smoke.transform);

            float scaleZ = Mathf.Max(smoke.transform.lossyScale.z, Mathf.Epsilon);
            float bladeLength = Vector3.Distance(_swordTrail.HiltEndPosition, _swordTrail.TipPosition) / scaleZ;

            foreach (ParticleSystem system in smoke.GetComponentsInChildren<ParticleSystem>(true))
            {
                ParticleSystem.ShapeModule shape = system.shape;
                Vector3 shapeScale = shape.scale;
                shapeScale.z = bladeLength;
                shape.scale = shapeScale;
            }

            smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            return smoke;
        }

        private void FollowBlade(Transform target)
        {
            Vector3 hilt = _swordTrail.HiltEndPosition;
            Vector3 tip = _swordTrail.TipPosition;
            Vector3 blade = tip - hilt;

            if (blade.sqrMagnitude <= Mathf.Epsilon) return;

            target.SetPositionAndRotation((hilt + tip) * 0.5f, Quaternion.LookRotation(blade));
        }

        // 칼 방향을 세로(+Y)로 두고 칼 둘레로 돌려 카메라를 보게 한다
        private static Quaternion GetFacingRotation(Vector3 hilt, Vector3 tip, Vector3 cameraPosition)
        {
            Vector3 axis = tip - hilt;

            if (axis.sqrMagnitude <= Mathf.Epsilon)
                axis = Vector3.up;

            axis.Normalize();

            var toCamera = Vector3.ProjectOnPlane(cameraPosition - (hilt + tip) * 0.5f, axis);

            if (toCamera.sqrMagnitude <= Mathf.Epsilon)
                toCamera = Vector3.Cross(axis, Vector3.right);

            return Quaternion.LookRotation(toCamera.normalized, axis);
        }
    }
}
