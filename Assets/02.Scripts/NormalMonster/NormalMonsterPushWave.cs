using UnityEngine;

// 밀쳐내기 파형 이펙트 프리팹(VFX_NormalMonsterPushWave)에 붙여, 바닥에서 퍼지는 충격파를 한 번에 터뜨린다.
// 구성: 바닥 균열 빛 · 검은 연기 링 · 불꽃 실금 링 두 겹 · 튀는 불씨 · 피어오르는 불씨 · 돌 파편 · 검은 흙먼지.
// 링은 밀쳐내기 반경까지 퍼지도록 재생할 때마다 크기를 맞춘다. 파티클은 월드 공간에서 움직인다.
public class NormalMonsterPushWave : MonoBehaviour
{
    // 링 텍스처에서 링 바깥 가장자리가 차지하는 비율. 링이 이 비율만큼 그려지므로 크기를 그만큼 키운다.
    private const float RingTextureEdgeRatio = 0.9f;

    // 바닥·낮은 풀과 겹쳐 가려지지 않도록 살짝 띄우는 높이(m).
    private const float GroundOffset = 0.1f;

    // 빛 링 두 겹의 크기(바깥 링 대비 비율). 겹쳐 퍼지며 여러 겹의 파동처럼 보인다.
    private const float GlowRingScale = 0.92f;
    private const float InnerGlowRingScale = 0.6f;

    // 피어오르는 불씨가 나오는 원의 반경(밀쳐내기 반경 대비 비율).
    private const float EmberAreaRatio = 0.7f;

    // 바닥 기울기를 잴 때 쓰는 값. 반경의 이 비율만큼 떨어진 네 점에서, 이 높이 위부터 아래로 바닥을 찾는다.
    private const float SlopeProbeRadiusRatio = 0.8f;
    private const float SlopeProbeHeight = 2f;
    private const float SlopeProbeDistance = 4f;

    [Tooltip("바닥에 퍼지는 검붉은 충격파 링(연기처럼 흐트러진 링)")]
    [SerializeField]
    private ParticleSystem _ring;

    [Tooltip("링 안쪽을 따라 퍼지는 붉은 빛 링(두 겹으로 낸다)")]
    [SerializeField]
    private ParticleSystem _ringGlow;

    [Tooltip("발밑에서 갈라지며 빛나는 바닥 균열")]
    [SerializeField]
    private ParticleSystem _crack;

    [Tooltip("위·바깥으로 튀는 불씨")]
    [SerializeField]
    private ParticleSystem _sparks;

    [Tooltip("사방으로 튀었다 떨어지는 돌 파편")]
    [SerializeField]
    private ParticleSystem _debris;

    [Tooltip("링을 따라 바깥으로 쓸려 나가는 흙먼지")]
    [SerializeField]
    private ParticleSystem _dust;

    [Tooltip("파형 안쪽에서 천천히 피어오르는 불씨")]
    [SerializeField]
    private ParticleSystem _embers;

    [Tooltip("한 번에 튀는 불씨 수")]
    [SerializeField, Min(0)]
    private int _sparkCount = 36;

    [Tooltip("한 번에 튀는 돌 파편 수")]
    [SerializeField, Min(0)]
    private int _debrisCount = 14;

    [Tooltip("한 번에 피어오르는 흙먼지 수")]
    [SerializeField, Min(0)]
    private int _dustCount = 16;

    [Tooltip("한 번에 피어오르는 불씨 수")]
    [SerializeField, Min(0)]
    private int _emberCount = 24;

    // position 바닥에서 radius(m)까지 퍼지는 파형을 터뜨린다.
    public void Play(Vector3 position, float radius)
    {
        // 경사진 바닥에서 링 한쪽이 땅에 묻히지 않도록 바닥 기울기에 맞춰 눕힌다.
        Vector3 groundUp = GetGroundNormal(position, radius * SlopeProbeRadiusRatio);
        transform.SetPositionAndRotation(position + groundUp * GroundOffset, Quaternion.FromToRotation(Vector3.up, groundUp));

        float ringSize = radius * 2f / RingTextureEdgeRatio;
        EmitRing(_ring, ringSize);
        EmitRing(_ringGlow, ringSize * GlowRingScale);
        EmitRing(_ringGlow, ringSize * InnerGlowRingScale);
        Emit(_crack, 1);
        Emit(_sparks, _sparkCount);
        Emit(_debris, _debrisCount);
        Emit(_dust, _dustCount);
        EmitEmbers(radius * EmberAreaRatio);
    }

    // 불씨는 파형 범위 안쪽 원 전체에서 피어오르도록 원의 반경을 맞춘 뒤 낸다.
    private void EmitEmbers(float areaRadius)
    {
        if (_embers == null || _emberCount <= 0)
            return;

        ParticleSystem.ShapeModule shape = _embers.shape;
        shape.radius = areaRadius;
        _embers.Emit(_emberCount);
    }

    // center 주변 동서남북 네 점의 바닥 높이로 평균 기울기를 구한다. 한 점이라도 바닥을 못 찾으면 수평으로 둔다.
    private static Vector3 GetGroundNormal(Vector3 center, float probeRadius)
    {
        if (!TryGetGroundPoint(center + Vector3.right * probeRadius, out Vector3 east)
            || !TryGetGroundPoint(center - Vector3.right * probeRadius, out Vector3 west)
            || !TryGetGroundPoint(center + Vector3.forward * probeRadius, out Vector3 north)
            || !TryGetGroundPoint(center - Vector3.forward * probeRadius, out Vector3 south))
        {
            return Vector3.up;
        }

        Vector3 normal = Vector3.Cross(north - south, east - west).normalized;
        return normal.y > 0f ? normal : Vector3.up;
    }

    private static bool TryGetGroundPoint(Vector3 point, out Vector3 groundPoint)
    {
        Vector3 origin = point + Vector3.up * SlopeProbeHeight;
        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, SlopeProbeDistance, 1 << Layers.Ground, QueryTriggerInteraction.Ignore))
        {
            groundPoint = hit.point;
            return true;
        }

        groundPoint = point;
        return false;
    }

    // 링은 크기만 바꿔 한 장씩 낸다. 회전은 파티클 설정의 무작위 값을 쓴다.
    private static void EmitRing(ParticleSystem ring, float size)
    {
        if (ring == null)
            return;

        var emitParams = new ParticleSystem.EmitParams { startSize = size };
        ring.Emit(emitParams, 1);
    }

    private static void Emit(ParticleSystem particle, int count)
    {
        if (particle != null && count > 0)
        {
            particle.Emit(count);
        }
    }
}
