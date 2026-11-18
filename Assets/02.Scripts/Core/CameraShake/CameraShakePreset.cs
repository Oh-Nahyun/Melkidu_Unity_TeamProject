using Unity.Cinemachine;
using UnityEngine;

// 카메라 흔들림 한 종류의 설정(모양·길이·세기). 누구나 preset.Play(위치) 한 줄로 화면을 흔든다.
// Cinemachine Impulse 를 쓰므로, 흔들림이 보이려면 플레이어 카메라(CinemachineCamera)에 CinemachineImpulseListener 가 있어야 한다.
// 거리 감쇠를 쓰므로 카메라에서 먼 곳의 흔들림은 약하게 느껴진다.
// 프리셋 에셋은 11.ScriptableObjects/CameraShake 폴더에 둔다 (CS_Light / CS_Medium / CS_Heavy).
[CreateAssetMenu(fileName = "CS_CameraShake", menuName = "Scriptable Objects/CameraShakePreset")]
public class CameraShakePreset : ScriptableObject
{
    private const float DefaultDuration = 0.2f;
    private const float DefaultDissipationRate = 0.25f;
    private const float DefaultDissipationDistance = 30f;
    private const float DefaultPropagationSpeed = 343f;

    [Tooltip("흔들림 모양과 길이, 거리에 따른 감쇠. Impulse Type 은 Dissipating(거리에 따라 약해짐)을 권장한다.")]
    [SerializeField] private CinemachineImpulseDefinition _impulse = CreateDefaultImpulse();

    [Tooltip("흔들리는 방향 (월드 기준). 아래(0, -1, 0)면 쿵 하고 내려앉는 느낌, 옆이면 옆으로 밀리는 느낌이다.")]
    [SerializeField] private Vector3 _direction = Vector3.down;

    [Tooltip("기본 세기. Play 에 넘기는 배율이 곱해진다.")]
    [SerializeField, Min(0f)] private float _strength = 0.3f;

    // position: 흔들림이 일어난 월드 위치(거리 감쇠 기준). strengthMultiplier: 이번 한 번의 세기 배율.
    public void Play(Vector3 position, float strengthMultiplier = 1f)
    {
        Play(position, _direction, strengthMultiplier);
    }

    // 방향을 직접 정할 때 쓴다 (날아오던 방향으로 밀리는 흔들림 등). 방향이 0 이면 프리셋 방향을 쓴다.
    public void Play(Vector3 position, Vector3 direction, float strengthMultiplier)
    {
        float strength = _strength * strengthMultiplier;
        if (strength <= 0f)
            return;

        Vector3 shakeDirection = direction.sqrMagnitude > 0f ? direction.normalized : _direction.normalized;
        _impulse.CreateEvent(position, shakeDirection * strength);
    }

    private void OnValidate()
    {
        _impulse?.OnValidate();
    }

    private static CinemachineImpulseDefinition CreateDefaultImpulse()
    {
        return new CinemachineImpulseDefinition
        {
            ImpulseChannel = 1,
            ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Bump,
            CustomImpulseShape = new AnimationCurve(),
            ImpulseDuration = DefaultDuration,
            ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Dissipating,
            DissipationRate = DefaultDissipationRate,
            DissipationDistance = DefaultDissipationDistance,
            PropagationSpeed = DefaultPropagationSpeed,
        };
    }
}
