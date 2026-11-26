using PixPlays.ElementalVFX;
using UnityEngine;
using UnityEngine.Playables;

// 엘리트 효과 프리팹 생성. PixPlays 효과는 스스로 정리되고, 일반 파티클은 lifetime 뒤에 지운다.
public static class EliteVfx
{
    // 이 값 이상이면 흰색으로 본다. 색 덮어쓰기에서 섬광·돌 조각처럼 색이 없는 파티클을 거르기 위함이다.
    private const float WhiteThreshold = 0.95f;

    // 색을 바꿀 때 이미 나온 파티클을 읽어 오는 버퍼. 매번 할당하지 않도록 재사용한다.
    private static ParticleSystem.Particle[] _particleBuffer = new ParticleSystem.Particle[0];

    public static BaseVfx Spawn(
        GameObject prefab,
        Vector3 position,
        Quaternion rotation,
        VfxData data,
        float lifetime,
        float scale,
        Color? colorOverride = null
    )
    {
        if (prefab == null)
        {
            return null;
        }

        GameObject instance = Object.Instantiate(prefab, position, rotation);

        // 손·무기 끝에서 모이는 시전 효과는 기준점을 따라가게 한다.
        if (data != null && instance.TryGetComponent(out EliteVfxFollowSource follow))
        {
            follow.Follow(data);
        }

        // 기준 반지름이 적힌 효과는 공격 반지름에 맞춰 키운다. data.Radius 에는 효과 크기 배율이 이미 곱해져 있다.
        if (instance.TryGetComponent(out EliteVfxRadiusScale radiusScale) && data != null && data.Radius > 0f)
        {
            scale = radiusScale.GetScale(data.Radius);
            radiusScale.Apply(scale);
        }

        // 빔은 재생을 시작할 때 몸통 굵기를 읽어 가므로 재생 전에 키워야 한다.
        ApplyScale(instance, scale);

        // 재생과 함께 터지는 파티클도 바뀐 색으로 나오도록 재생 전에 바꾼다.
        if (colorOverride.HasValue)
        {
            ApplyColor(instance, colorOverride.Value);
        }

        Activate(instance);

        if (instance.TryGetComponent(out BaseVfx vfx))
        {
            HideWhenTimelineStops(instance);
            vfx.Play(data);
            return vfx;
        }

        Object.Destroy(instance, Mathf.Max(0.1f, lifetime));
        return null;
    }

    // 타임라인(PlayableDirector) 효과는 멈추는 순간 처음 상태로 되돌아가, 이미 끝난 섬광·돌 파티클이 다시 켜져 한 번 더 터진다.
    // PixPlays 는 멈춘 뒤 _DestoyDelay(EarthSlamSpikesAoeVFX 는 1초) 동안 오브젝트를 남겨 두므로, 멈추는 즉시 숨겨 다시 보이지 않게 한다.
    private static void HideWhenTimelineStops(GameObject instance)
    {
        foreach (PlayableDirector director in instance.GetComponentsInChildren<PlayableDirector>(true))
        {
            director.stopped += _ =>
            {
                if (instance != null)
                {
                    instance.SetActive(false);
                }
            };
        }
    }

    public static void SpawnParticle(GameObject prefab, Vector3 position, Quaternion rotation, float lifetime, float scale)
    {
        if (prefab == null)
        {
            return;
        }

        GameObject instance = Object.Instantiate(prefab, position, rotation);
        ApplyScale(instance, scale);
        Activate(instance);
        Object.Destroy(instance, Mathf.Max(0.1f, lifetime));
    }

    // PixPlays 의 시전·투사체·명중 프리팹(StonebulletCast 등)은 꺼진 채로 저장돼 있다. 켜지 않으면 화면에 나오지 않는다.
    public static void Activate(GameObject instance)
    {
        if (instance != null && !instance.activeSelf)
        {
            instance.SetActive(true);
        }
    }

    // 색이 들어간 파티클의 시작 색만 바꾼다. 흰색으로 시작하는 파티클(섬광·돌 조각 등)은 텍스처 색을 그대로 쓰는 것이라 두고, 알파는 원래 값을 지킨다.
    // 프리팹 원본이 아니라 생성된 인스턴스의 값만 바꾼다.
    public static void ApplyColor(GameObject instance, Color color)
    {
        if (instance == null)
        {
            return;
        }

        foreach (ParticleSystem particle in instance.GetComponentsInChildren<ParticleSystem>(true))
        {
            ParticleSystem.MainModule main = particle.main;
            ParticleSystem.MinMaxGradient startColor = main.startColor;
            if (startColor.mode != ParticleSystemGradientMode.Color || IsWhite(startColor.color))
            {
                continue;
            }

            Color recolored = color;
            recolored.a = startColor.color.a;
            main.startColor = recolored;

            // 미리 데워 두는(prewarm) 파티클은 생성되는 순간 이미 원래 색으로 나와 있어 함께 바꾼다.
            RecolorAliveParticles(particle, recolored);
        }
    }

    private static void RecolorAliveParticles(ParticleSystem particle, Color32 color)
    {
        int count = particle.particleCount;
        if (count == 0)
        {
            return;
        }

        if (_particleBuffer.Length < count)
        {
            _particleBuffer = new ParticleSystem.Particle[count];
        }

        count = particle.GetParticles(_particleBuffer, count);
        for (int i = 0; i < count; i++)
        {
            _particleBuffer[i].startColor = color;
        }

        particle.SetParticles(_particleBuffer, count);
    }

    private static bool IsWhite(Color color)
    {
        return color.r >= WhiteThreshold && color.g >= WhiteThreshold && color.b >= WhiteThreshold;
    }

    public static void ApplyScale(GameObject instance, float scale)
    {
        if (instance == null || scale <= 0f || Mathf.Approximately(scale, 1f))
        {
            return;
        }

        Transform root = instance.transform;

        // 장판형 효과는 VfxData 반지름으로 크기를 덮어쓰므로, 부르는 쪽이 반지름에 배율을 곱해서 넘긴다.
        if (instance.TryGetComponent(out LocationVfx _))
        {
            return;
        }

        // 빔(BeamVfx)은 몸통의 로컬 z 를 빔 길이로 덮어쓴다. 루트를 키우면 길이까지 늘어나 목표 지점을 지나치므로 자식들만 키운다.
        if (instance.TryGetComponent(out BeamVfx _))
        {
            foreach (Transform child in root)
            {
                child.localScale *= scale;
            }

            return;
        }

        root.localScale *= scale;

        // Local 스케일 모드 파티클은 부모 스케일을 따르지 않으므로 자기 스케일을 직접 키운다.
        foreach (ParticleSystem particle in instance.GetComponentsInChildren<ParticleSystem>(true))
        {
            if (particle.transform != root && particle.main.scalingMode == ParticleSystemScalingMode.Local)
            {
                particle.transform.localScale *= scale;
            }
        }

        // 트레일 굵기는 트랜스폼 스케일을 따르지 않는다.
        foreach (TrailRenderer trail in instance.GetComponentsInChildren<TrailRenderer>(true))
        {
            trail.widthMultiplier *= scale;
        }
    }
}
