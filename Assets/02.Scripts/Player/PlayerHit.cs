using UnityEngine;

[RequireComponent(typeof(PlayerAnimation))]
public class PlayerHit : MonoBehaviour
{
    [Header("가드 브레이크 설정값")]
    [SerializeField] private float _guardBreakStunDuration = 1f;
    [SerializeField] private float _guardBreakKnockbackDistance = 1.5f;
    [SerializeField] private float _guardBreakKnockbackDuration = 0.2f;

    // 컴포넌트
    private PlayerAnimation _playerAnimation;

    // 상수
    private static readonly int HitTagHash = Animator.StringToHash("Hit");

    // 필드 값
    private bool _hasEnteredHit;
    private float _guardBreakStartTime;
    private Vector3 _guardBreakDirection;

    private void Awake()
    {
        _playerAnimation = GetComponent<PlayerAnimation>();
    }

    public void StartHit(Vector3 hitDirection)
    {
        _hasEnteredHit = false;
        _playerAnimation.PlayHitAnimation(GetLocalHitDirection(hitDirection));
    }

    public bool CheckHitFinished()
    {
        if (_playerAnimation.IsPlayingTag(HitTagHash))
        {
            _hasEnteredHit = true;
            return false;
        }

        return _hasEnteredHit;
    }

    private Vector2 GetLocalHitDirection(Vector3 hitDirection)
    {
        Vector3 toAttacker = transform.InverseTransformDirection(-hitDirection);

        if (Mathf.Abs(toAttacker.x) > Mathf.Abs(toAttacker.z))
        {
            return toAttacker.x > 0f ? Vector2.right : Vector2.left;
        }

        return toAttacker.z >= 0f ? Vector2.up : Vector2.down;
    }

    public void StartGuardBreak(Vector3 hitDirection)
    {
        hitDirection.y = 0f;
        _guardBreakDirection = hitDirection.normalized;
        _guardBreakStartTime = Time.time;
        _playerAnimation.PlayHitAnimation(GetLocalHitDirection(hitDirection));
    }

    public Vector3 GetGuardBreakKnockback()
    {
        if (Time.time - _guardBreakStartTime >= _guardBreakKnockbackDuration) return Vector3.zero;

        float speed = _guardBreakKnockbackDistance / _guardBreakKnockbackDuration;
        return _guardBreakDirection * (speed * Time.deltaTime);
    }

    public bool CheckGuardBreakFinished()
    {
        return Time.time - _guardBreakStartTime >= _guardBreakStunDuration;
    }

    public void StartDeath()
    {
        _playerAnimation.PlayDeadAnimation();
    }
}