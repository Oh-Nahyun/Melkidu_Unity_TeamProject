using UnityEngine;
using UnityEngine.InputSystem;

// 테스트 전용: 이동 속도 블렌드와 목표 바라보기 회전을 키로 확인한다. MonsterTurnTest 씬에서 쓴다.
// Animator는 직접 건드리지 않고 NormalMonsterAnimation의 메서드만 호출한다. 회전은 NormalMonsterFacing이 한다.
// W/S: Speed ±0.1 | A/D: 누르는 동안 목표가 몬스터 주위를 왼쪽/오른쪽으로 공전 | Q/E: 목표를 왼쪽/오른쪽 90° 순간 이동 | R: 초기화
public class NormalMonsterAnimationTester : MonoBehaviour
{
    private const float GuiMargin = 10f;
    private const float GuiWidth = 420f;
    private const float GuiLineHeight = 22f;

    [SerializeField]
    private NormalMonsterAnimation _animation;

    [Tooltip("몬스터가 바라볼 목표(플레이어 대역). NormalMonsterFacing의 Target과 같은 오브젝트를 넣는다")]
    [SerializeField]
    private Transform _target;

    [SerializeField]
    private float _speedStep = 0.1f;

    [Tooltip("A/D를 누르고 있을 때 목표가 공전하는 속도(도/초)")]
    [SerializeField]
    private float _orbitSpeed = 90f;

    [Tooltip("Q/E 한 번에 목표를 옮기는 각도(도)")]
    [SerializeField]
    private float _jumpAngle = 90f;

    private float _speed;
    private Vector3 _initialTargetPosition;

    private void Start()
    {
        if (_animation == null || _target == null)
        {
            Debug.LogError($"{nameof(NormalMonsterAnimationTester)}: {nameof(_animation)} 또는 {nameof(_target)}가 비어 있습니다.", this);
            enabled = false;
            return;
        }

        _initialTargetPosition = _target.position;
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return;

        if (keyboard.wKey.wasPressedThisFrame)
        {
            _speed = Mathf.Clamp01(_speed + _speedStep);
        }

        if (keyboard.sKey.wasPressedThisFrame)
        {
            _speed = Mathf.Clamp01(_speed - _speedStep);
        }

        // 왼쪽은 위에서 봤을 때 반시계 방향(음수 각도)이다.
        float orbitInput = 0f;
        if (keyboard.aKey.isPressed)
        {
            orbitInput -= 1f;
        }

        if (keyboard.dKey.isPressed)
        {
            orbitInput += 1f;
        }

        if (orbitInput != 0f)
        {
            OrbitTarget(orbitInput * _orbitSpeed * Time.deltaTime);
        }

        if (keyboard.qKey.wasPressedThisFrame)
        {
            OrbitTarget(-_jumpAngle);
        }

        if (keyboard.eKey.wasPressedThisFrame)
        {
            OrbitTarget(_jumpAngle);
        }

        if (keyboard.rKey.wasPressedThisFrame)
        {
            ResetTest();
            return;
        }

        _animation.SetSpeed(_speed);
    }

    private void OnGUI()
    {
        if (_animation == null || _target == null)
            return;

        Transform monster = _animation.transform;
        Vector3 toTarget = _target.position - monster.position;
        toTarget.y = 0f;
        float angleToTarget = Vector3.SignedAngle(monster.forward, toTarget, Vector3.up);

        DrawLine(0, $"Speed: {_animation.CurrentSpeed:0.00} (입력 {_speed:0.0})   Turn: {_animation.CurrentTurn:0.00}");
        DrawLine(1, $"State: {_animation.CurrentStateName}");
        DrawLine(2, $"Body Y: {monster.eulerAngles.y:0.0}°   목표까지: {angleToTarget:0.0}°");
        DrawLine(3, $"Position: {monster.position.x:0.00}, {monster.position.z:0.00}");
        DrawLine(4, "W/S Speed | A/D 목표 공전 | Q/E 목표 ±90° | R 초기화");
    }

    // 목표를 몬스터 중심으로 degrees만큼 공전시킨다. 양수면 오른쪽(위에서 봐서 시계 방향)이다.
    private void OrbitTarget(float degrees)
    {
        Vector3 center = _animation.transform.position;
        Vector3 offset = _target.position - center;
        _target.position = center + Quaternion.Euler(0f, degrees, 0f) * offset;
    }

    private void ResetTest()
    {
        _speed = 0f;
        _animation.SetSpeed(0f, 0f);
        _animation.SetTurn(0f, 0f);
        _animation.transform.rotation = Quaternion.identity;
        _target.position = _initialTargetPosition;
    }

    private static void DrawLine(int line, string text)
    {
        GUI.Label(new Rect(GuiMargin, GuiMargin + line * GuiLineHeight, GuiWidth, GuiLineHeight), text);
    }
}
