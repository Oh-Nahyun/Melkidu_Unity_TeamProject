using System.Collections.Generic;
using PixPlays.ElementalVFX;
using UnityEngine;

// 공격의 투사체와 땅 속성 효과를 띄운다. 효과 기준점(왼손, 무기 끝)도 여기서 고른다.
public class EliteAttackEffects
{
    private const float MinDirectionSqr = 0.001f;

    private readonly EliteRig _rig;
    private readonly Transform _owner;
    private readonly Transform _leftHandAnchor;
    private readonly Transform _weaponTipAnchor;
    private readonly LayerMask _targetMask;

    private BaseVfx _activeVfx;

    public EliteAttackEffects(
        EliteRig rig,
        Transform leftHandAnchor,
        Transform weaponTipAnchor,
        LayerMask targetMask
    )
    {
        _rig = rig;
        _owner = rig.transform;
        _leftHandAnchor = leftHandAnchor;
        _weaponTipAnchor = weaponTipAnchor;
        _targetMask = targetMask;
    }

    // 지면에서 시작하는 효과이거나 기준점이 비어 있으면 null.
    public Transform GetAnchor(EliteAttack.VfxAnchor anchor)
    {
        switch (anchor)
        {
            case EliteAttack.VfxAnchor.LeftHand:
                return _leftHandAnchor;
            case EliteAttack.VfxAnchor.WeaponTip:
                return _weaponTipAnchor;
            default:
                return null;
        }
    }

    // sharedDamaged 는 같은 타격의 다른 판정(낫 궤적)과 맞힌 대상을 공유할 때 넘긴다.
    public void SpawnProjectile(EliteAttackData attack, List<IDamageable> sharedDamaged = null)
    {
        float sizeScale = _rig.SizeScale;
        Transform anchor = GetAnchor(attack.VfxSource);
        if (anchor == null)
        {
            Vector3 origin = EliteAttackHitbox.GetProjectileOrigin(_owner, attack, sizeScale);
            _rig.SpawnSwordWave(attack, origin, _owner.rotation, _targetMask, sharedDamaged);
            return;
        }

        Vector3 direction = EliteAttackHitbox.GetAttackEnd(_owner, attack, sizeScale) - anchor.position;
        Quaternion rotation = direction.sqrMagnitude > MinDirectionSqr
            ? Quaternion.LookRotation(direction)
            : _owner.rotation;
        _rig.SpawnSwordWave(attack, anchor.position, rotation, _targetMask, sharedDamaged);
    }

    // 손·무기 끝 효과는 Transform 을 넘겨 빔이 무기를 따라 움직이게 한다.
    public void PlayElementVfx(EliteAttackData attack)
    {
        if (attack.ElementVfx == null)
        {
            return;
        }

        // 효과 프리팹은 엘리트의 자식이 아니라서 엘리트 스케일을 따르지 않는다. 크기 배율을 직접 곱해 준다.
        float sizeScale = _rig.SizeScale;
        float vfxScale = attack.VfxScale * sizeScale;

        Transform anchor = GetAnchor(attack.VfxSource);
        Vector3 source = anchor != null ? anchor.position : GetGroundSource(attack, sizeScale);
        Vector3 target = EliteAttackHitbox.GetAttackEnd(_owner, attack, sizeScale);

        // 장판형 효과는 반지름으로 크기가 정해지므로 VfxScale 을 여기서 곱한다. 나머지 효과는 EliteVfx 가 키운다.
        float radius = attack.Radius * attack.VfxRadiusMultiplier * vfxScale;

        VfxData data = anchor != null
            ? new VfxData(anchor, target, attack.VfxDuration, radius)
            : new VfxData(source, target, attack.VfxDuration, radius);

        Color? colorOverride = attack.OverrideVfxColor ? attack.VfxColor : (Color?)null;
        BaseVfx vfx = EliteVfx.Spawn(
            attack.ElementVfx, source, _owner.rotation, data, attack.VfxDuration, vfxScale, colorOverride);
        if (vfx != null)
        {
            _activeVfx = vfx;
        }
    }

    public void StopActiveVfx()
    {
        if (_activeVfx != null)
        {
            _activeVfx.Stop();
        }

        _activeVfx = null;
    }

    private Vector3 GetGroundSource(EliteAttackData attack, float sizeScale)
    {
        if (attack.VfxSource == EliteAttack.VfxAnchor.Self)
        {
            return _owner.position;
        }

        Vector3 center = EliteAttackHitbox.GetHitCenter(_owner, attack, sizeScale);
        center.y = _owner.position.y;
        return center;
    }
}
