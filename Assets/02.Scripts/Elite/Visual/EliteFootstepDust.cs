using System;
using UnityEngine;

// 엘리트가 걷거나 뛸 때 발이 땅에 닿는 순간 발밑에 먼지를 일으킨다.
// 발 뼈의 높이로 착지를 판정한다. 발이 들림 높이 위로 올라갔다가 착지 높이 아래로 내려오면 한 걸음이다.
// 파티클 시스템 하나를 엘리트 자식으로 만들어 두고, 걸음마다 그 발 위치로 옮겨 Emit 한다(매 걸음 생성·파괴하지 않는다).
// 파티클은 월드 공간에서 시뮬레이션되므로 엘리트가 지나간 자리에 남아 퍼진다.
[RequireComponent(typeof(EliteRig))]
public class EliteFootstepDust : MonoBehaviour
{
    [Header("먼지")]
    [Tooltip("먼지 파티클 프리팹 (VFX_EliteFootDust). 월드 공간 시뮬레이션, 반복·자동 재생 없이 Emit 으로만 쓰는 설정이어야 한다.")]
    [SerializeField] private ParticleSystem _dustPrefab;

    [Tooltip("한 걸음에 뿜는 먼지 입자 수.")]
    [SerializeField] private int _particlesPerStep = 6;

    [Header("발")]
    [Tooltip("착지를 판정할 발 뼈 (foot_l, foot_r).")]
    [SerializeField] private Transform[] _feet = Array.Empty<Transform>();

    [Tooltip("발이 엘리트 발밑에서 이 높이(m) 아래로 내려오면 착지로 본다. 엘리트 크기 1 기준이며 크기 배율이 곱해진다.")]
    [SerializeField] private float _plantHeight = 0.1f;

    [Tooltip("발이 이 높이(m) 위로 올라가야 다음 착지를 센다. 착지 높이 근처에서 떨려 여러 번 터지는 것을 막는다. 엘리트 크기 1 기준이며 크기 배율이 곱해진다.")]
    [SerializeField] private float _liftHeight = 0.14f;

    [Header("조건")]
    [Tooltip("이 속도(m/s) 이상으로 이동 중일 때만 먼지를 일으킨다. 제자리 공격·회전 중 발 디딤에는 먼지가 나지 않는다.")]
    [SerializeField] private float _minMoveSpeed = 0.5f;

    private EliteRig _rig;
    private ParticleSystem _dust;

    // 발마다 지금 들려 있는지. 들려 있다가 착지 높이 아래로 내려올 때 한 번만 먼지를 일으킨다.
    private bool[] _isLifted;

    private void Awake()
    {
        _rig = GetComponent<EliteRig>();
        _isLifted = new bool[_feet.Length];

        if (_dustPrefab == null)
        {
            Debug.LogWarning("[EliteFootstepDust] 먼지 파티클 프리팹이 비어 있어 발 먼지를 끕니다.", this);
            return;
        }

        _dust = Instantiate(_dustPrefab, transform);
        _dust.name = _dustPrefab.name;
    }

    // 애니메이터가 뼈대를 움직인 뒤에 검사해야 이번 프레임의 발 위치를 읽는다.
    private void LateUpdate()
    {
        if (_dust == null || _rig.IsDead)
        {
            return;
        }

        float sizeScale = _rig.SizeScale;
        float groundY = transform.position.y;
        bool isMoving = IsMoving();

        for (int i = 0; i < _feet.Length; i++)
        {
            Transform foot = _feet[i];
            if (foot == null)
            {
                continue;
            }

            float height = foot.position.y - groundY;

            if (height > _liftHeight * sizeScale)
            {
                _isLifted[i] = true;
                continue;
            }

            if (_isLifted[i] && height < _plantHeight * sizeScale)
            {
                _isLifted[i] = false;

                if (isMoving)
                {
                    Emit(foot.position, groundY);
                }
            }
        }
    }

    private bool IsMoving()
    {
        EliteMotor motor = _rig.Motor;
        if (motor == null || motor.Agent == null)
        {
            return false;
        }

        return motor.Agent.velocity.sqrMagnitude >= _minMoveSpeed * _minMoveSpeed;
    }

    // 발 바로 아래 지면에서 먼지를 뿜는다.
    // 먼지는 엘리트의 자식이고 계층 스케일을 따르므로, 엘리트가 커지면 먼지도 같이 커진다.
    private void Emit(Vector3 footPosition, float groundY)
    {
        _dust.transform.SetPositionAndRotation(
            new Vector3(footPosition.x, groundY, footPosition.z),
            Quaternion.identity
        );
        _dust.Emit(_particlesPerStep);
    }
}
