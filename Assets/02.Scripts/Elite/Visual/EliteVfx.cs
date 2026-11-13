using PixPlays.ElementalVFX;
using UnityEngine;

// 엘리트가 쓰는 효과 프리팹을 띄우는 헬퍼.
// PixPlays 효과(BaseVfx)면 VfxData 로 재생하고 효과가 스스로 정리된다.
// 일반 파티클 프리팹이면 생성하자마자 재생(Play On Awake)되므로 lifetime 뒤에 지운다.
public static class EliteVfx
{
    // 띄운 효과가 PixPlays 효과면 그 컴포넌트를 돌려준다. 빔처럼 도중에 끊어야 하는 효과를 멈출 때 쓴다.
    // scale 은 효과 프리팹 전체의 크기 배율이다(EliteAttackData.VfxScale).
    public static BaseVfx Spawn(
        GameObject prefab,
        Vector3 position,
        Quaternion rotation,
        VfxData data,
        float lifetime,
        float scale
    )
    {
        if (prefab == null)
        {
            return null;
        }

        GameObject instance = Object.Instantiate(prefab, position, rotation);

        // 빔은 재생을 시작할 때 몸통 굵기를 읽어 가므로 재생 전에 키워야 한다.
        ApplyScale(instance, scale);
        Activate(instance);

        if (instance.TryGetComponent(out BaseVfx vfx))
        {
            vfx.Play(data);
            return vfx;
        }

        Object.Destroy(instance, Mathf.Max(0.1f, lifetime));
        return null;
    }

    // 위치·방향만 정하는 일반 파티클 프리팹을 띄운다.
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

    // 이미 만든 효과 인스턴스의 크기를 배율만큼 키운다. 프리팹 에셋은 건드리지 않는다.
    public static void ApplyScale(GameObject instance, float scale)
    {
        if (instance == null || scale <= 0f || Mathf.Approximately(scale, 1f))
        {
            return;
        }

        Transform root = instance.transform;

        // 장판형 효과(LocationVfx)는 재생할 때 VfxData 의 반지름으로 자기 크기를 덮어쓴다.
        // 여기서 키워도 소용없거나 두 번 곱해지므로, 부르는 쪽이 반지름에 배율을 곱해서 넘긴다.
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
