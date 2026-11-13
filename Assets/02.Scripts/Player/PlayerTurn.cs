using UnityEngine;

public enum TurnType
{
    None = 0,
    Left90 = 1,
    Right90 = 2,
    Left180 = 3,
    Right180 = 4
}

[RequireComponent(typeof(PlayerAnimation))]
[RequireComponent(typeof(PlayerCamera))]
public class PlayerTurn : MonoBehaviour
{
    [Header("Turn 설정값")]
    [SerializeField] private float _turn90Threshold = 60f;      // 이 각도 이상 벌어지면 90도 Turn
    [SerializeField] private float _turn180Threshold = 135f;    // 이 각도 이상 벌어지면 180도 Turn

    private PlayerCamera _playerCamera;
    private PlayerAnimation _playerAnimation;

    private void Awake()
    {
        _playerCamera = GetComponent<PlayerCamera>();
        _playerAnimation = GetComponent<PlayerAnimation>();
    }

    public void UpdateTurn(bool isMoving)
    {
        if (isMoving)
        {
            StopTurn();
            return;
        }

        TurnType turnType = SelectTurnType(GetAngleToCamera());

        _playerAnimation.PlayTurnAnimation(turnType);
    }

    public void StopTurn()
    {
        _playerAnimation.PlayTurnAnimation(TurnType.None);
    }

    private TurnType SelectTurnType(float angle)
    {
        float absAngle = Mathf.Abs(angle);
        bool isRight = angle > 0f;

        // Todo: 카메라 앵글이 10도 이상? 이면서 90도 조건에 안되더라도 해당 방향까지 돌도록 수정해야 함.

        if (absAngle >= _turn180Threshold)
        {
            return isRight ? TurnType.Right180 : TurnType.Left180;
        }

        if (absAngle >= _turn90Threshold)
        {
            return isRight ? TurnType.Right90 : TurnType.Left90;
        }

        return TurnType.None;
    }

    // 몸이 바라보는 방향에서 카메라 방향까지의 각도 (-180 ~ 180, 양수면 오른쪽)
    private float GetAngleToCamera()
    {
        return Mathf.DeltaAngle(transform.eulerAngles.y, _playerCamera.YawAngle);
    }
}
