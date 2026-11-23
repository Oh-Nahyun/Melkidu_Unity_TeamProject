using UnityEngine;

public class PlayerParryVfx : MonoBehaviour
{
    [Header("방어막")]
    [SerializeField] private ParticleSystem _parryShield;
    [SerializeField] private ParticleSystem _groggyShield;
    [SerializeField] private ParticleSystem _guardShield;

    [Header("불꽃")]
    [SerializeField] private ParticleSystem _parrySparks;
    [SerializeField] private ParticleSystem _groggySparks;
    [SerializeField] private ParticleSystem _guardSparks;

    [Header("위치")]
    [SerializeField] private float _chestHeight = 1.1f;
    [SerializeField] private float _contactDistance = 0.6f;
    [SerializeField] private float _contactSideOffset = 0.25f;
    // 가드 VFX를 오른쪽(숄더뷰 카메라 쪽)으로 더 띄워 플레이어 몸·검에 가려지지 않게 한다.
    [SerializeField] private float _guardContactSideOffset = 0.5f;

    // 이보다 짧은 수평 방향은 방향을 정할 수 없는 것으로 보고 플레이어 정면을 쓴다(부동소수점 오차 방지).
    private const float MinDirectionSqr = 0.0001f;

    public void PlayParry(Vector3 hitPoint)
    {
        PlayAtContact(_parryShield, _parrySparks, GetChestToPoint(hitPoint), _contactSideOffset);
    }

    public void PlayGroggyParry(Vector3 hitPoint)
    {
        PlayAtContact(_groggyShield, _groggySparks, GetChestToPoint(hitPoint), _contactSideOffset);
    }

    public void PlayGuard(Vector3 hitPoint)
    {
        PlayAtContact(_guardShield, _guardSparks, GetChestToPoint(hitPoint), _guardContactSideOffset);
    }

    // 가드 피격용. 피격 지점은 플레이어 콜라이더 중심이라 방향을 정할 수 없으므로, 공격자 쪽 방향을 직접 받는다.
    public void PlayGuardHit(Vector3 toAttacker)
    {
        PlayAtContact(_guardShield, _guardSparks, toAttacker, _guardContactSideOffset);
    }

    private void PlayAtContact(ParticleSystem shield, ParticleSystem sparks, Vector3 direction, float sideOffset)
    {
        Vector3 chest = GetChest();
        Vector3 flatDirection = GetFlatDirection(direction);
        var rotation = Quaternion.LookRotation(flatDirection);
        Vector3 contact = chest + flatDirection * _contactDistance + rotation * Vector3.right * sideOffset;

        Play(shield, contact, rotation);
        Play(sparks, contact, rotation);
    }

    private Vector3 GetChest()
    {
        return transform.position + Vector3.up * _chestHeight;
    }

    private Vector3 GetChestToPoint(Vector3 point)
    {
        return point - GetChest();
    }

    private Vector3 GetFlatDirection(Vector3 direction)
    {
        direction.y = 0f;

        return direction.sqrMagnitude > MinDirectionSqr ? direction.normalized : transform.forward;
    }

    private static void Play(ParticleSystem vfx, Vector3 position, Quaternion rotation)
    {
        if (vfx == null) return;

        vfx.transform.SetPositionAndRotation(position, rotation);
        vfx.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        vfx.Play(true);
    }
}
