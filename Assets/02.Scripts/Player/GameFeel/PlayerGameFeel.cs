using UnityEngine;

[RequireComponent(typeof(PlayerSlashVfx))]
[RequireComponent(typeof(PlayerWeaponSwitchVfx))]
[RequireComponent(typeof(PlayerHitStop))]
[RequireComponent(typeof(PlayerRageVisual))]
[RequireComponent(typeof(PlayerParryVfx))]
[RequireComponent(typeof(PlayerSkillVfx))]
public class PlayerGameFeel : MonoBehaviour
{
    [Header("무기 전환 해방")]
    [SerializeField] private CameraShakePreset _weaponSwitchReleaseShake;
    [SerializeField] private float _weaponSwitchHitStopDuration = 0.06f;
    [SerializeField] private float _weaponSwitchHitStopTimeScale = 0.05f;

    [Header("패링 줌 펀치")]
    [SerializeField] private float _parryZoomPunch = 0.4f;
    [SerializeField] private float _groggyParryZoomPunch = 0.6f;

    [Header("스킬 내려찍기")]
    [SerializeField] private CameraShakePreset _skillImpactShake;
    [SerializeField] private float _skillImpactHitStopDuration = 0.08f;
    [SerializeField] private float _skillImpactHitStopTimeScale = 0.05f;
    [SerializeField] private float _skillImpactZoomPunch = 0.6f;

    private PlayerSlashVfx _playerSlashVfx;
    private PlayerSkillVfx _playerSkillVfx;
    private PlayerWeaponSwitchVfx _playerWeaponSwitchVfx;
    private PlayerHitStop _playerHitStop;
    private PlayerRageVisual _playerRageVisual;
    private PlayerParryVfx _playerParryVfx;
    private PlayerCamera _playerCamera;

    private void Awake()
    {
        _playerSlashVfx = GetComponent<PlayerSlashVfx>();
        _playerSkillVfx = GetComponent<PlayerSkillVfx>();
        _playerWeaponSwitchVfx = GetComponent<PlayerWeaponSwitchVfx>();
        _playerHitStop = GetComponent<PlayerHitStop>();
        _playerRageVisual = GetComponent<PlayerRageVisual>();
        _playerParryVfx = GetComponent<PlayerParryVfx>();
        _playerCamera = GetComponent<PlayerCamera>();
    }

    public void PlaySlash(int slashIndex, bool isDualBlade)
    {
        _playerSlashVfx.Play(slashIndex, isDualBlade);
    }

    public void PlayParry(ParryResult result, Vector3 hitPoint)
    {
        switch (result)
        {
            case ParryResult.Groggy:
                _playerParryVfx.PlayGroggyParry(hitPoint);
                _playerCamera.PlayZoomPunch(_groggyParryZoomPunch);
                break;
            case ParryResult.Staggered:
                _playerParryVfx.PlayParry(hitPoint);
                _playerCamera.PlayZoomPunch(_parryZoomPunch);
                break;
            default:
                _playerParryVfx.PlayGuard(hitPoint);
                break;
        }
    }

    public void PlayGuardHit(Vector3 toAttacker)
    {
        _playerParryVfx.PlayGuardHit(toAttacker);
    }

    public void StartWeaponSwitch(bool isDualBlade)
    {
        if (isDualBlade)
        {
            _playerWeaponSwitchVfx.PlayCharge();
            _playerRageVisual.BeginCharge();
            _playerCamera.BeginWeaponSwitchZoom();
            return;
        }

        _playerWeaponSwitchVfx.PlayPowerDown();
        _playerRageVisual.End();
    }

    public void PlayWeaponSwitchRelease()
    {
        _playerWeaponSwitchVfx.PlayRelease();
        _playerRageVisual.Release();
        _playerCamera.EndWeaponSwitchZoom();
        _playerHitStop.Play(_weaponSwitchHitStopDuration, _weaponSwitchHitStopTimeScale);

        if (_weaponSwitchReleaseShake != null) _weaponSwitchReleaseShake.Play(transform.position);
    }

    public void EndWeaponSwitch(bool isDualBlade)
    {
        _playerWeaponSwitchVfx.EndSwitch(isDualBlade);
        _playerCamera.EndWeaponSwitchZoom();

        if (isDualBlade) _playerRageVisual.Sustain();
    }

    public void StartSkill()
    {
        _playerSkillVfx.PlayCharge();
    }

    public void PlaySkillSlash(int slashIndex)
    {
        _playerSkillVfx.PlaySlash(slashIndex);
    }

    public void PlaySkillImpact(Vector3 impactPoint)
    {
        _playerSkillVfx.PlayImpact(impactPoint);
        _playerCamera.EndSkillWideShot();
        _playerCamera.PlayZoomPunch(_skillImpactZoomPunch);
        _playerHitStop.Play(_skillImpactHitStopDuration, _skillImpactHitStopTimeScale);

        if (_skillImpactShake != null) _skillImpactShake.Play(impactPoint);
    }

    // 도약 직전 카메라를 뒤로 빼 도약~내려찍기 전체가 보이게 한다. 착지(PlaySkillImpact)에서 되돌린다
    public void PlaySkillWideShot()
    {
        _playerCamera.BeginSkillWideShot();
    }

    public void EndSkill()
    {
        _playerSkillVfx.EndSkill();
        _playerCamera.EndSkillWideShot();
    }

    public void ResetWeaponSwitch()
    {
        _playerWeaponSwitchVfx.ResetVfx();
        _playerRageVisual.ResetImmediate();
        _playerCamera.EndWeaponSwitchZoom();
    }
}
