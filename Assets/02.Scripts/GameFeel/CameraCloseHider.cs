using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// 카메라가 벽에 밀려 플레이어 몸에 너무 가까워지면 플레이어 모델을 숨긴다 (그림자는 남긴다).
[RequireComponent(typeof(Camera))]
public class CameraCloseHider : MonoBehaviour
{
    [Tooltip("숨길 플레이어. 비워 두면 PlayerCamera가 있는 오브젝트를 찾는다")]
    [SerializeField] private Transform _player;

    [Tooltip("카메라가 플레이어 몸 겉면에서 이 거리(m) 안으로 들어오면 숨긴다")]
    [SerializeField, Min(0f)] private float _hideDistance = 0.35f;

    [Tooltip("숨긴 뒤 이 거리(m)보다 멀어지면 다시 보인다 (숨김 거리보다 크게)")]
    [SerializeField, Min(0f)] private float _showDistance = 0.5f;

    // CharacterController가 없을 때 쓰는 몸 크기 (m)
    private const float FallbackHeight = 1.8f;
    private const float FallbackRadius = 0.3f;

    private readonly List<Renderer> _renderers = new List<Renderer>();
    private readonly List<ShadowCastingMode> _originalModes = new List<ShadowCastingMode>();

    private Camera _camera;
    private CharacterController _controller;
    private bool _isHidden;

    private void Awake()
    {
        _camera = GetComponent<Camera>();

        if (_player == null)
        {
            PlayerCamera playerCamera = FindAnyObjectByType<PlayerCamera>();
            if (playerCamera != null)
                _player = playerCamera.transform;
        }

        if (_player == null)
        {
            Debug.LogWarning($"{nameof(CameraCloseHider)}: 플레이어를 찾지 못했습니다.", this);
            return;
        }

        _controller = _player.GetComponent<CharacterController>();
    }

    private void OnEnable()
    {
        RenderPipelineManager.beginCameraRendering += HandleBeginCameraRendering;
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= HandleBeginCameraRendering;
        SetHidden(false);
    }

    private void HandleBeginCameraRendering(ScriptableRenderContext context, Camera renderingCamera)
    {
        if (renderingCamera != _camera || _player == null)
            return;

        float distance = GetDistanceToBody(renderingCamera.transform.position);
        if (_isHidden && distance > _showDistance)
            SetHidden(false);
        else if (!_isHidden && distance < _hideDistance)
            SetHidden(true);
    }

    // 카메라에서 플레이어 몸(캡슐) 겉면까지의 거리
    private float GetDistanceToBody(Vector3 cameraPosition)
    {
        Vector3 up = _player.up;
        Vector3 center;
        float height;
        float radius;

        if (_controller != null)
        {
            float scale = _player.lossyScale.y;
            center = _player.TransformPoint(_controller.center);
            height = _controller.height * scale;
            radius = _controller.radius * scale;
        }
        else
        {
            center = _player.position + up * (FallbackHeight * 0.5f);
            height = FallbackHeight;
            radius = FallbackRadius;
        }

        float halfSegment = Mathf.Max(0f, height * 0.5f - radius);
        Vector3 bottom = center - up * halfSegment;
        Vector3 top = center + up * halfSegment;

        Vector3 segment = top - bottom;
        float t = segment.sqrMagnitude > 0f ? Mathf.Clamp01(Vector3.Dot(cameraPosition - bottom, segment) / segment.sqrMagnitude) : 0f;
        Vector3 closest = bottom + segment * t;
        return Vector3.Distance(cameraPosition, closest) - radius;
    }

    // 숨길 때 그 순간의 몸 렌더러(메시)를 모은다
    private void SetHidden(bool hidden)
    {
        if (_isHidden == hidden)
            return;

        _isHidden = hidden;

        if (hidden)
        {
            _renderers.Clear();
            _originalModes.Clear();
            if (_player == null)
                return;

            foreach (Renderer renderer in _player.GetComponentsInChildren<Renderer>())
            {
                if (renderer is not SkinnedMeshRenderer && renderer is not MeshRenderer)
                    continue;

                _renderers.Add(renderer);
                _originalModes.Add(renderer.shadowCastingMode);
                renderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            }

            return;
        }

        for (int i = 0; i < _renderers.Count; i++)
        {
            if (_renderers[i] != null)
                _renderers[i].shadowCastingMode = _originalModes[i];
        }

        _renderers.Clear();
        _originalModes.Clear();
    }
}
