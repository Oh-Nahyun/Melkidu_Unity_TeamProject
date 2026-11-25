using UnityEngine;

[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(PlayerAnimation))]
[RequireComponent(typeof(PlayerCamera))]
public class PlayerMovement : MonoBehaviour
{
    [Header("기본 이동 설정값")]
    [SerializeField] private float _walkSpeed = 2.5f;

    [SerializeField] private float _runSpeed = 5f;

    [Header("중력 설정값")]
    [SerializeField] private float _gravity = -9.81f;       // 중력 가속도

    [SerializeField] private float _groundedVelocity = -2f; // 바닥 위 하강 속력

    [Header("회전 설정값")]
    [SerializeField] private float _rotationSpeed = 720f;   // 카메라 방향 회전 속력

    [Header("공격 회전 설정값")]
    [SerializeField] private float _attackRotationSpeed = 1440f; // 공격 시작 시 카메라 방향으로 도는 속력

    [SerializeField] private float _attackRotationDuration = 0.15f; // 공격 시작 후 회전을 허용하는 시간 (초)

    [Header("공격 전진 설정값")]
    [SerializeField] private float _attackStopDistance = 0.5f; // 공격 루트 모션이 적 표면 앞에서 멈추는 거리

    // 컴포넌트
    private CharacterController _characterController;
    private PlayerCamera _playerCamera;
    private PlayerAnimation _playerAnimation;

    // 움직임 관련 값
    private const float MoveInputThreshold = 0.01f; // 이동 최소 기준 값
    private const int EnemyMask = 1 << Layers.Enemy;
    private const int MaxNearbyEnemies = 16;
    private readonly Collider[] _nearbyEnemies = new Collider[MaxNearbyEnemies];
    private float _moveSpeed;   // 현재 이동 속도
    private float _yVelocity;   // 중력 고려한 y축 속도
    private bool _isMoving;     // 이동 입력이 있는지 여부
    private bool _isRunning;    // 달리기 속도로 움직이는지 여부
    private Vector3 _finalPosition;
    private float _verticalMotion; // 이번 프레임에 중력과 별도로 더할 세로 이동 (지형을 따라가는 돌진용)

    // 공격 순간 회전 값
    private Quaternion _attackTargetRotation;   // 공격 시작 순간에 저장한 목표 방향
    private float _attackRotationRemaining;     // 공격 회전이 남은 시간

    public bool IsMoving => _isMoving;
    public bool IsRunning => _isRunning;

    private void Awake()
    {
        _characterController = GetComponent<CharacterController>();
        _playerAnimation = GetComponent<PlayerAnimation>();
        _playerCamera = GetComponent<PlayerCamera>();
    }

    private void LateUpdate()
    {
        ApplyGravity();
        _finalPosition.y = (_yVelocity * Time.deltaTime) + _verticalMotion;
        _characterController.Move(_finalPosition);
        _finalPosition = Vector3.zero;
        _verticalMotion = 0f;
    }


    public void Move(Vector2 moveInput, bool isRunning)
    {
        // 1. 플레이어 이동 입력 및 방향 설정
        Vector3 direction = _playerCamera.GetRelativeDirection(moveInput);

        // 2. 회전: 이동 중 카메라 방향으로 회전
        _isMoving = moveInput.sqrMagnitude > MoveInputThreshold;
        if (_isMoving)
        {
            RotateToCameraForward();
        }

        // 3. 속도 설정
        _isRunning = isRunning && _isMoving;
        _moveSpeed = isRunning ? _runSpeed : _walkSpeed;

        // 4. 이동
        _finalPosition += direction * (_moveSpeed * Time.deltaTime);

        // 5. 애니메이션 적용
        _playerAnimation.SetLocomotionAnimation(moveInput, isRunning, _isMoving);
    }

    public void HoldPosition()
    {
        // 0. 공격 중 이동 방지 (공격 시작 직후에는 카메라 방향으로 회전)
        _isMoving = false;
        _isRunning = false;
        RotateToAttackDirection();
        _playerAnimation.SetLocomotionAnimation(Vector2.zero, false, false);
    }

    public void BeginAttackRotation()
    {
        _attackTargetRotation = _playerCamera.ForwardRotation;
        _attackRotationRemaining = _attackRotationDuration;
    }

    // 몸을 바로 카메라 방향으로 돌린다. 대시처럼 첫 프레임부터 클립 방향과 이동 방향이 맞아야 하는 동작에 쓴다
    public void FaceCameraForward()
    {
        transform.rotation = _playerCamera.ForwardRotation;
        _attackRotationRemaining = 0f;
    }

    public void ApplyRootMotion(Vector3 deltaPosition)
    {
        deltaPosition.y = 0f;
        _finalPosition += deltaPosition;
    }

    // 정해진 경로를 지형 높이까지 맞춰 따라가는 이동 (쌍검 스킬 돌진).
    // 세로 이동도 그대로 쓰고, 경사를 내려갈 때 중력 속도가 쌓이지 않게 바닥 속력으로 되돌린다.
    // CharacterController.Move로 움직이므로 지형·벽을 뚫지 않는다
    public void ApplyGroundFollowMotion(Vector3 deltaPosition)
    {
        _verticalMotion += deltaPosition.y;
        deltaPosition.y = 0f;
        _finalPosition += deltaPosition;
        _yVelocity = _groundedVelocity;
    }

    public void ApplyKnockback(Vector3 displacement)
    {
        _finalPosition += displacement;
    }

    // 코드가 정한 이동량을 수평으로 더한다 (거리가 정해진 대시 등)
    public void ApplyDisplacement(Vector3 displacement)
    {
        displacement.y = 0f;
        _finalPosition += displacement;
    }

    // 공격 전진이 적을 비껴 미끄러지며 지나치지 않도록, 진행 방향의 적 앞에서 이동을 줄인다
    public void ApplyAttackRootMotion(Vector3 deltaPosition)
    {
        deltaPosition.y = 0f;
        float distance = deltaPosition.magnitude;

        if (distance > Mathf.Epsilon)
        {
            Vector3 direction = deltaPosition / distance;
            Vector3 origin = transform.position + _characterController.center;

            if (IsEnemyCloseAhead(origin, direction))
            {
                deltaPosition = Vector3.zero;
            }
            else
            {
                bool isEnemyAhead = Physics.SphereCast(
                    origin,
                    _characterController.radius,
                    direction,
                    out RaycastHit hit,
                    distance + _attackStopDistance,
                    EnemyMask,
                    QueryTriggerInteraction.Ignore
                );

                if (isEnemyAhead) deltaPosition = direction * Mathf.Max(0f, hit.distance - _attackStopDistance);
            }
        }

        _finalPosition += deltaPosition;
    }

    // SphereCast는 출발할 때 이미 겹쳐 있는 콜라이더를 찾지 못하므로, 멈출 거리 안에 붙어 있는 적이 진행 방향 앞쪽에 있는지 따로 본다
    private bool IsEnemyCloseAhead(Vector3 origin, Vector3 direction)
    {
        int count = Physics.OverlapSphereNonAlloc(
            origin,
            _characterController.radius + _attackStopDistance,
            _nearbyEnemies,
            EnemyMask,
            QueryTriggerInteraction.Ignore
        );

        for (int i = 0; i < count; i++)
        {
            Collider enemy = _nearbyEnemies[i];

            // 몸 중심이 적 콜라이더 안까지 들어가 있으면 가장 가까운 점이 중심 자신이 되므로 적의 중심으로 방향을 본다
            Vector3 toEnemy = enemy.ClosestPoint(origin) - origin;
            toEnemy.y = 0f;
            if (toEnemy.sqrMagnitude <= Mathf.Epsilon) toEnemy = enemy.bounds.center - origin;
            toEnemy.y = 0f;

            if (Vector3.Dot(toEnemy, direction) > 0f) return true;
        }

        return false;
    }

    private void ApplyGravity()
    {
        if (_characterController.isGrounded && _yVelocity < 0f)
        {
            _yVelocity = _groundedVelocity;
            return;
        }

        _yVelocity += _gravity * Time.deltaTime;
    }

    private void RotateToCameraForward()
    {
        transform.rotation =
            Quaternion.RotateTowards(transform.rotation, _playerCamera.ForwardRotation, _rotationSpeed * Time.deltaTime);
    }

    // 공격 시작 직후 짧은 시간 동안 목표 방향으로 빠르게 회전
    private void RotateToAttackDirection()
    {
        if (_attackRotationRemaining <= 0f) return;

        _attackRotationRemaining -= Time.deltaTime;
        transform.rotation =
            Quaternion.RotateTowards(transform.rotation, _attackTargetRotation, _attackRotationSpeed * Time.deltaTime);
    }

    public void Teleport(Vector3 position, Quaternion rotation)
    {
        _characterController.enabled = false;
        transform.SetPositionAndRotation(position, rotation);
        _characterController.enabled = true;

        _finalPosition = Vector3.zero;
        _verticalMotion = 0f;
        _yVelocity = 0f;
        _attackRotationRemaining = 0f;
        _isMoving = false;
    }
}