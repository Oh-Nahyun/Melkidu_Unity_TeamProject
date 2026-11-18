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

    public void PlayParry(Vector3 hitPoint)
    {
        PlayAtContact(_parryShield, _parrySparks, hitPoint);
    }

    public void PlayGroggyParry(Vector3 hitPoint)
    {
        PlayAtContact(_groggyShield, _groggySparks, hitPoint);
    }

    public void PlayGuard(Vector3 hitPoint)
    {
        PlayAtContact(_guardShield, _guardSparks, hitPoint);
    }

    private void PlayAtContact(ParticleSystem shield, ParticleSystem sparks, Vector3 hitPoint)
    {
        Vector3 chest = transform.position + Vector3.up * _chestHeight;
        Vector3 direction = GetFlatDirection(chest, hitPoint);
        var rotation = Quaternion.LookRotation(direction);
        Vector3 contact = chest + direction * _contactDistance + rotation * Vector3.right * _contactSideOffset;

        Play(shield, contact, rotation);
        Play(sparks, contact, rotation);
    }

    private Vector3 GetFlatDirection(Vector3 from, Vector3 to)
    {
        Vector3 direction = to - from;
        direction.y = 0f;

        return direction.sqrMagnitude > Mathf.Epsilon ? direction.normalized : transform.forward;
    }

    private static void Play(ParticleSystem vfx, Vector3 position, Quaternion rotation)
    {
        if (vfx == null) return;

        vfx.transform.SetPositionAndRotation(position, rotation);
        vfx.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        vfx.Play(true);
    }
}
