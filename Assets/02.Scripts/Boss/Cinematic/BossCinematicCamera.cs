using UnityEngine;
using UnityEngine.Rendering.Universal;

// 보스 연출 전용 카메라. 플레이어 메인 카메라로는 찍지 않고, 연출을 시작할 때 카메라를 새로 만들어 메인 카메라 설정을 복사해 쓴다.
// 연출 동안 메인 카메라는 그대로 두되 아무것도 그리지 않게 해서, 다른 스크립트의 Camera.main 은 그대로 쓸 수 있다.
// 연출이 매 프레임 자리를 정하면(Set), LateUpdate 에서 Apply 가 손떨림·충격 흔들림을 더해 카메라에 넣는다
public class BossCinematicCamera
{
    private const string ObjectName = "BossCinematicCamera";

    /// <summary>
    /// 흔들림 잡음 위상을 축마다 다르게 두는 간격과, 충격 흔들림 잡음 속도
    /// </summary>
    private const float NoiseAxisOffset = 17.3f;

    private const float ShakeNoiseSpeed = 25f;

    /// <summary>
    /// 연출 카메라의 가까운 클립 거리 (m). 메인 카메라(0.3)를 그대로 쓰면 보스 시점 컷에서 머리 옆을 지나는 검날 끝이 잘려 보이지 않는다
    /// </summary>
    private const float NearClipPlane = 0.03f;

    private readonly GameObject _root;
    private readonly Camera _camera;
    private readonly Camera _mainCamera;
    private readonly int _mainCullingMask;
    private readonly float _handheldAmplitude;
    private readonly float _handheldFrequency;

    private Vector3 _position;
    private Quaternion _rotation;
    private float _fov;

    private float _shakeStartTime = float.NegativeInfinity;
    private float _shakeAmplitude;
    private float _shakeDuration;

    public BossCinematicCamera(float handheldAmplitude, float handheldFrequency)
    {
        _handheldAmplitude = handheldAmplitude;
        _handheldFrequency = handheldFrequency;
        _mainCamera = Camera.main;

        _root = new GameObject(ObjectName);
        _camera = _root.AddComponent<Camera>();
        _root.AddComponent<UniversalAdditionalCameraData>();

        if (_mainCamera != null)
        {
            _camera.CopyFrom(_mainCamera);
            _camera.depth = _mainCamera.depth + 1f;
            _camera.nearClipPlane = Mathf.Min(_mainCamera.nearClipPlane, NearClipPlane);
            CopyRenderSettings(_mainCamera, _camera);

            _mainCullingMask = _mainCamera.cullingMask;
            _mainCamera.cullingMask = 0;
        }

        _position = _camera.transform.position;
        _rotation = _camera.transform.rotation;
        _fov = _camera.fieldOfView;
    }

    // 플레이어 메인 카메라 (연출이 끝날 때 돌아갈 구도)
    public Camera MainCamera => _mainCamera;

    public Vector3 Position => _position;
    public Quaternion Rotation => _rotation;
    public float FieldOfView => _fov;

    public void Set(Vector3 position, Vector3 lookAt, float fov)
    {
        Vector3 forward = lookAt - position;
        Quaternion rotation = (forward.sqrMagnitude > Mathf.Epsilon) ? Quaternion.LookRotation(forward) : _rotation;

        SetRotation(position, rotation, fov);
    }

    public void SetRotation(Vector3 position, Quaternion rotation, float fov)
    {
        _position = position;
        _rotation = rotation;
        _fov = fov;
    }

    // amplitude(m) 세기로 duration 초 동안 점점 잦아들며 흔든다
    public void Shake(float amplitude, float duration)
    {
        _shakeStartTime = Time.time;
        _shakeAmplitude = amplitude;
        _shakeDuration = Mathf.Max(duration, Mathf.Epsilon);
    }

    // 정한 자리에 손떨림과 충격 흔들림을 더해 카메라에 넣는다
    public void Apply()
    {
        float time = Time.time;
        Vector3 shake = GetNoise(time * _handheldFrequency) * _handheldAmplitude;

        float shakeElapsed = time - _shakeStartTime;

        if (shakeElapsed < _shakeDuration)
        {
            float decay = 1f - shakeElapsed / _shakeDuration;
            shake += GetNoise(time * ShakeNoiseSpeed) * (_shakeAmplitude * decay * decay);
        }

        _camera.transform.SetPositionAndRotation(_position + _rotation * shake, _rotation);
        _camera.fieldOfView = _fov;
    }

    // 메인 카메라가 다시 그리게 하고 연출 카메라를 없앤다
    public void Destroy()
    {
        if (_mainCamera != null)
            _mainCamera.cullingMask = _mainCullingMask;

        if (_root != null)
            Object.Destroy(_root);
    }

    private static void CopyRenderSettings(Camera source, Camera target)
    {
        if (!source.TryGetComponent(out UniversalAdditionalCameraData sourceData)) return;
        if (!target.TryGetComponent(out UniversalAdditionalCameraData targetData)) return;

        targetData.renderPostProcessing = sourceData.renderPostProcessing;
        targetData.antialiasing = sourceData.antialiasing;
        targetData.volumeLayerMask = sourceData.volumeLayerMask;
        targetData.renderShadows = sourceData.renderShadows;
    }

    // -1 ~ 1 사이의 부드러운 잡음 (가로·세로)
    private static Vector3 GetNoise(float time)
    {
        return new Vector3(
            Mathf.PerlinNoise(time, 0f) * 2f - 1f,
            Mathf.PerlinNoise(time, NoiseAxisOffset) * 2f - 1f,
            0f
        );
    }
}
