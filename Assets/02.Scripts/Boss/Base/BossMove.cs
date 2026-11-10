using UnityEngine;

public class BossMove : MonoBehaviour
{
    [Header("추적 대상")]
    [SerializeField] private Transform _player;

    [Header("이동 속도")]
    [SerializeField] private float _moveSpeed = 1.8f;

    [Header("회전 속도")]
    [SerializeField] private float _rotationSpeed = 10f;

    [Header("회전 궤도 반지름")]
    [SerializeField] private float _orbitRadius = 5f;

    [Header("회전 방향")]
    [SerializeField] private bool _clockwise = true;

    public bool Clockwise => _clockwise;

    // private void Awake()
    // {
    //     _player = FindAnyObjectByType<Player>();
    // }

    public void Move()
    {
        if (_player == null) return;

        MoveAroundPlayer();
        LookAtPlayer();
    }

    private void MoveAroundPlayer()
    {
        Vector3 direction = transform.position - _player.position;
        direction.y = 0f;

        if (direction.sqrMagnitude < 0.001f) return;

        var tangent = Vector3.Cross(Vector3.up, direction.normalized);
        tangent = (_clockwise) ? tangent : -tangent;

        float distance = direction.magnitude;
        Vector3 radialDirection = -direction.normalized * (distance - _orbitRadius);
        Vector3 moveDirection = tangent + radialDirection;

        transform.position += moveDirection * _moveSpeed * Time.deltaTime;
    }

    private void LookAtPlayer()
    {
        Vector3 direction = _player.position - transform.position;
        direction.y = 0f;

        if (direction.sqrMagnitude < 0.001f) return;

        var targetRotation = Quaternion.LookRotation(direction);

        transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, _rotationSpeed * Time.deltaTime);
    }
}