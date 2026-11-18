using UnityEngine;

public class PlayerWeaponSwitchVfx : MonoBehaviour
{
    [Header("응축 · 해방")]
    [SerializeField] private ParticleSystem _chargeVfx;
    [SerializeField] private ParticleSystem[] _chargeBladeTrailVfx;
    [SerializeField] private ParticleSystem _releaseVfx;

    [Header("쌍검 모드 유지")]
    [SerializeField] private ParticleSystem _leftBladeAuraVfx;
    [SerializeField] private ParticleSystem _rightBladeAuraVfx;
    [SerializeField] private ParticleSystem _buffAuraVfx;

    private bool _isEmpowered;

    public void PlayCharge()
    {
        Play(_chargeVfx);

        foreach (ParticleSystem trail in _chargeBladeTrailVfx)
        {
            Play(trail);
        }
    }

    public void PlayRelease()
    {
        StopCharge(ParticleSystemStopBehavior.StopEmitting);
        Play(_releaseVfx);
        StartEmpowered();
    }

    public void EndSwitch(bool isDualBlade)
    {
        StopCharge(ParticleSystemStopBehavior.StopEmitting);

        if (isDualBlade) StartEmpowered();
    }

    public void PlayPowerDown()
    {
        StopEmpowered(ParticleSystemStopBehavior.StopEmitting);
    }

    public void ResetVfx()
    {
        StopCharge(ParticleSystemStopBehavior.StopEmittingAndClear);
        Stop(_releaseVfx, ParticleSystemStopBehavior.StopEmittingAndClear);
        StopEmpowered(ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private void StopCharge(ParticleSystemStopBehavior stopBehavior)
    {
        Stop(_chargeVfx, stopBehavior);

        foreach (ParticleSystem trail in _chargeBladeTrailVfx)
        {
            Stop(trail, stopBehavior);
        }
    }

    private void StartEmpowered()
    {
        if (_isEmpowered) return;

        _isEmpowered = true;
        Play(_leftBladeAuraVfx);
        Play(_rightBladeAuraVfx);
        Play(_buffAuraVfx);
    }

    private void StopEmpowered(ParticleSystemStopBehavior stopBehavior)
    {
        _isEmpowered = false;
        Stop(_leftBladeAuraVfx, stopBehavior);
        Stop(_rightBladeAuraVfx, stopBehavior);
        Stop(_buffAuraVfx, stopBehavior);
    }

    private static void Play(ParticleSystem vfx)
    {
        if (vfx == null) return;

        vfx.Play(true);
    }

    private static void Stop(ParticleSystem vfx, ParticleSystemStopBehavior stopBehavior)
    {
        if (vfx == null) return;

        vfx.Stop(true, stopBehavior);
    }
}
