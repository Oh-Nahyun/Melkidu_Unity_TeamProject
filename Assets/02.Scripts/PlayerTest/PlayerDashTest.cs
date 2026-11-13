using UnityEngine;
using UnityEngine.InputSystem;

// 임시 플레이어 대시 (테스트용).
// Space 를 누르면 바라보는 방향으로 짧게 대시하고, 대시 시작부터 _invincibleDuration 동안 무적이다.
// 무적 중에도 강 공격(DamageInfo.IgnoresDashInvincibility)은 맞는다. 판정은 PlayerHealthTest 가 IsInvincible 을 보고 한다.
// 실제 플레이어 대시가 나오면 이 파일은 삭제한다.
[RequireComponent(typeof(CharacterController))]
public class PlayerDashTest : MonoBehaviour
{
    [Header("대시")]
    [Tooltip("대시 키")]
    [SerializeField] private Key _dashKey = Key.Space;

    [Tooltip("대시로 이동하는 거리 (m)")]
    [SerializeField] private float _dashDistance = 4f;

    [Tooltip("대시에 걸리는 시간(초)")]
    [SerializeField] private float _dashDuration = 0.2f;

    [Tooltip("대시 시작부터 무적인 시간(초)")]
    [SerializeField] private float _invincibleDuration = 0.3f;

    [Tooltip("대시를 다시 쓸 수 있을 때까지의 시간(초). 대시 시작부터 센다.")]
    [SerializeField] private float _dashCooldown = 0.6f;

    private CharacterController _controller;
    private Vector3 _dashDirection;
    private float _dashStartTime = float.NegativeInfinity;

    public bool IsDashing => Time.time - _dashStartTime < _dashDuration;
    public bool IsInvincible => Time.time - _dashStartTime < _invincibleDuration;

    private void Awake()
    {
        _controller = GetComponent<CharacterController>();
    }

    private void Update()
    {
        if (IsDashKeyPressed() && Time.time - _dashStartTime >= _dashCooldown)
        {
            StartDash();
        }

        if (IsDashing && _dashDuration > 0f)
        {
            _controller.Move(_dashDirection * (_dashDistance / _dashDuration * Time.deltaTime));
        }
    }

    // 지금 바라보는 방향(이동 중이면 이동 방향)으로 대시한다.
    private void StartDash()
    {
        var forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        _dashDirection = forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
        _dashStartTime = Time.time;
        // Debug.Log("[PlayerDashTest] 대시");
    }

    private bool IsDashKeyPressed()
    {
        Keyboard keyboard = Keyboard.current;
        return keyboard != null && _dashKey != Key.None && keyboard[_dashKey].wasPressedThisFrame;
    }
}
