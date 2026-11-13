using System;
using UnityEngine;

[RequireComponent(typeof(PlayerAnimation))]
public class PlayerParry : MonoBehaviour
{
    [Header("패링 설정값")]
    [SerializeField] private float _parryWaitDuration = 0.3f;
    [SerializeField] private float _parryRadius = 3.5f;
    [SerializeField] private float _parryCenterHeight = 1f;

    [Header("가드 설정값")]
    [SerializeField] private float _guardAngle = 120f;

    private PlayerAnimation _playerAnimation;

    private const int MaxParryTargets = 8;
    private const int EnemyMask = 1 << Layers.Enemy;

    private readonly Collider[] _parryTargets = new Collider[MaxParryTargets];
    private float _parryStartTime;
    private bool _isParryResolved;
    private bool _isParrySucceeded;

    public bool IsParryWindowOver => Time.time - _parryStartTime >= _parryWaitDuration;
    public bool IsParrySucceeded => _isParrySucceeded;

    public event Action<ParryResult, Vector3> ParriedEvent;
    public event Action<Vector3> GuardHitEvent;

    private void Awake()
    {
        _playerAnimation = GetComponent<PlayerAnimation>();
    }

    public void BeginParry()
    {
        _playerAnimation.ResetParryTriggers();
        _parryStartTime = Time.time;
        _isParryResolved = false;
        _isParrySucceeded = false;
        _playerAnimation.PlayGuardAnimation(true);
        _playerAnimation.SetParryWindow(true);
    }

    public void BeginGuard()
    {
        _playerAnimation.PlayGuardAnimation(true);
        _playerAnimation.SetParryWindow(false);
    }

    public void EndGuard()
    {
        _isParrySucceeded = false;
        _playerAnimation.PlayGuardAnimation(false);
        _playerAnimation.SetParryWindow(false);
    }

    public void PlayParrySuccess()
    {
        _isParrySucceeded = true;
        _playerAnimation.PlayGuardAnimation(false);
        _playerAnimation.SetParryWindow(false);
        _playerAnimation.PlayParrySuccessAnimation();
    }

    public bool TryParry(out ParryResult result)
    {
        result = ParryResult.Blocked;

        if (_isParryResolved) return false;

        Vector3 center = transform.position + Vector3.up * _parryCenterHeight;
        int count = Physics.OverlapSphereNonAlloc(
            center,
            _parryRadius,
            _parryTargets,
            EnemyMask,
            QueryTriggerInteraction.Ignore
        );

        for (int i = 0; i < count; i++)
        {
            IParryable parryable = _parryTargets[i].GetComponentInParent<IParryable>();
            if (parryable == null || !parryable.IsParryableAttackActive) continue;

            Vector3 hitPoint = _parryTargets[i].bounds.center;
            result = parryable.OnParried(new ParryContext(gameObject, hitPoint, false));
            _isParryResolved = true;

            ParriedEvent?.Invoke(result, hitPoint);
            Debug.Log($"[PlayerParry] - 패링 성공");
            return true;
        }

        return false;
    }

    public bool TryBlock(in DamageInfo damageInfo)
    {
        if (!IsInGuardAngle(damageInfo.HitDirection)) return false;

        _playerAnimation.PlayGuardHitAnimation();
        GuardHitEvent?.Invoke(damageInfo.HitPoint);
        return true;
    }

    private bool IsInGuardAngle(Vector3 hitDirection)
    {
        Vector3 toAttacker = -hitDirection;
        toAttacker.y = 0f;

        if (toAttacker.sqrMagnitude <= Mathf.Epsilon) return true;

        return Vector3.Angle(transform.forward, toAttacker) <= _guardAngle * 0.5f;
    }
}
