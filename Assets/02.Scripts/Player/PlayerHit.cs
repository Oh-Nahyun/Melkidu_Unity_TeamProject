using UnityEngine;

[RequireComponent(typeof(PlayerAnimation))]
public class PlayerHit : MonoBehaviour
{
    // 컴포넌트
    private PlayerAnimation _playerAnimation;

    // 상수
    private static readonly int HitTagHash = Animator.StringToHash("Hit");

    // 필드 값
    private bool _hasEnteredHit;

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

    public void StartDeath()
    {
        _playerAnimation.PlayDeadAnimation();
    }
}