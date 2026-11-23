using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(PlayerSlashVfx))]
[RequireComponent(typeof(PlayerWeaponSwitchVfx))]
[RequireComponent(typeof(PlayerHitStop))]
[RequireComponent(typeof(PlayerRageVisual))]
[RequireComponent(typeof(PlayerParryVfx))]
[RequireComponent(typeof(PlayerSkillVfx))]
[RequireComponent(typeof(PlayerDualBladeSkillVfx))]
[RequireComponent(typeof(PlayerScreenCutLines))]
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

    // 분신 소환 때 카메라를 뒤로 빼 넓게 퍼진 분신·돌진이 보이게 하고, 일괄 절단 때 천천히 되돌린다
    [Header("쌍검 스킬 와이드샷")]
    [SerializeField] private float _dualSkillWideDistanceOffset = 3f; // 뒤로 빼는 거리 (한손검 스킬보다 멀리)
    [SerializeField] private float _dualSkillWideOutTime = 0.3f;      // 뒤로 빠지는 시간
    [SerializeField] private float _dualSkillWideInTime = 1f;         // 일괄 절단 뒤 되돌아오는 시간

    [Header("쌍검 스킬 돌진 타격")]
    [SerializeField] private float _dualSkillHitStopDuration = 0.03f;
    [SerializeField] private float _dualSkillHitStopTimeScale = 0.1f;

    [Header("쌍검 스킬 일괄 절단")]
    [SerializeField] private CameraShakePreset _dualSkillFinishShake;
    [SerializeField] private float _dualSkillFinishHitStopDuration = 0.07f;
    [SerializeField] private float _dualSkillFinishHitStopTimeScale = 0.05f;
    [SerializeField] private float _dualSkillFinishZoomPunch = 0.5f;

    private PlayerSlashVfx _playerSlashVfx;
    private PlayerScreenCutLines _playerScreenCutLines;
    private PlayerSkillVfx _playerSkillVfx;
    private PlayerDualBladeSkillVfx _playerDualBladeSkillVfx;
    private PlayerWeaponSwitchVfx _playerWeaponSwitchVfx;
    private PlayerHitStop _playerHitStop;
    private PlayerRageVisual _playerRageVisual;
    private PlayerParryVfx _playerParryVfx;
    private PlayerCamera _playerCamera;

    private void Awake()
    {
        _playerSlashVfx = GetComponent<PlayerSlashVfx>();
        _playerSkillVfx = GetComponent<PlayerSkillVfx>();
        _playerDualBladeSkillVfx = GetComponent<PlayerDualBladeSkillVfx>();
        _playerScreenCutLines = GetComponent<PlayerScreenCutLines>();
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

    // 분신 소환과 함께 카메라를 뒤로 빼고, 화면 가장자리를 어둡게 하며 절단선을 받을 준비를 한다
    public void PlayDualBladeSkillClones(IReadOnlyList<Pose> poses)
    {
        _playerDualBladeSkillVfx.SummonClones(poses);
        _playerScreenCutLines.Begin();
        _playerCamera.BeginSkillWideShot(_dualSkillWideDistanceOffset, _dualSkillWideOutTime);
    }

    public void PlayDualBladeSkillCloneReached(int cloneIndex)
    {
        _playerDualBladeSkillVfx.BurnClone(cloneIndex);
    }

    // 돌진 구간마다 화면 절단선이 하나씩 쌓인다 (복귀 길이 꺾이는 지점은 돌진 연출만)
    public void PlayDualBladeSkillDash(Vector3 from, Vector3 to, bool isNewDash)
    {
        _playerDualBladeSkillVfx.PlayDash(from, to);

        if (isNewDash) _playerScreenCutLines.AddCut();
    }

    public void PlayDualBladeSkillHit(Vector3 hitPoint, Vector3 dashDirection)
    {
        _playerDualBladeSkillVfx.PlayHit(hitPoint, dashDirection);
        _playerHitStop.Play(_dualSkillHitStopDuration, _dualSkillHitStopTimeScale);
    }

    // 일괄 절단: 쌓인 선을 따라 화면이 어긋나고, 벤 적마다 큰 폭발이 터진다
    public void PlayDualBladeSkillFinish(IReadOnlyList<Vector3> finishPoints)
    {
        _playerScreenCutLines.Release();
        _playerDualBladeSkillVfx.PlayFinish(finishPoints);
        _playerCamera.EndSkillWideShot(_dualSkillWideInTime);
        _playerCamera.PlayZoomPunch(_dualSkillFinishZoomPunch);
        _playerHitStop.Play(_dualSkillFinishHitStopDuration, _dualSkillFinishHitStopTimeScale);

        if (_dualSkillFinishShake != null) _dualSkillFinishShake.Play(transform.position);
    }

    // 스킬이 끝나거나 끊겨도 카메라가 원래 거리로 돌아오게 한다 (이미 되돌아오는 중이면 그대로 이어진다)
    public void EndDualBladeSkill()
    {
        _playerDualBladeSkillVfx.EndSkill();
        _playerScreenCutLines.End();
        _playerCamera.EndSkillWideShot(_dualSkillWideInTime);
    }

    public void ResetWeaponSwitch()
    {
        _playerWeaponSwitchVfx.ResetVfx();
        _playerRageVisual.ResetImmediate();
        _playerCamera.EndWeaponSwitchZoom();
    }
}
