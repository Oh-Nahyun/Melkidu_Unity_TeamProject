using PixPlays.ElementalVFX;
using UnityEngine;

// 엘리트가 쓰는 효과 프리팹을 띄우는 헬퍼.
// PixPlays 효과(BaseVfx)면 VfxData 로 재생하고 효과가 스스로 정리된다.
// 일반 파티클 프리팹이면 생성하자마자 재생(Play On Awake)되므로 lifetime 뒤에 지운다.
public static class EliteVfx
{
    // 띄운 효과가 PixPlays 효과면 그 컴포넌트를 돌려준다. 빔처럼 도중에 끊어야 하는 효과를 멈출 때 쓴다.
    public static BaseVfx Spawn(GameObject prefab, Vector3 position, Quaternion rotation, VfxData data, float lifetime)
    {
        if (prefab == null)
        {
            return null;
        }

        GameObject instance = Object.Instantiate(prefab, position, rotation);

        if (instance.TryGetComponent(out BaseVfx vfx))
        {
            vfx.Play(data);
            return vfx;
        }

        Object.Destroy(instance, Mathf.Max(0.1f, lifetime));
        return null;
    }

    // 위치·방향만 정하는 일반 파티클 프리팹을 띄운다.
    public static void SpawnParticle(GameObject prefab, Vector3 position, Quaternion rotation, float lifetime)
    {
        if (prefab == null)
        {
            return;
        }

        GameObject instance = Object.Instantiate(prefab, position, rotation);
        Object.Destroy(instance, Mathf.Max(0.1f, lifetime));
    }
}
