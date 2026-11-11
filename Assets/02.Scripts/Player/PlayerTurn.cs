using UnityEngine;

public enum TurnType
{
    None = 0,
    Left90 = 1,
    Right90 = 2,
    Left180 = 3,
    Right180 = 4
}

[RequireComponent(typeof(PlayerMovement))]
[RequireComponent(typeof(PlayerAnimation))]
public class PlayerTurn : MonoBehaviour
{
    [Header("Turn 설정값")]
    [SerializeField] private float _turn90Threshold = 60f;      // 이 각도 이상 벌어지면 90도 Turn
    [SerializeField] private float _turn180Threshold = 135f;    // 이 각도 이상 벌어지면 180도 Turn

    private Transform _cameraTransform;
    private PlayerMovement _playerMovement;
    private PlayerAnimation _playerAnimation;
    private PlayerCombat _playerCombat;

    private void Awake()
    {
        _cameraTransform = Camera.main.transform;
        _playerMovement = GetComponent<PlayerMovement>();
        _playerAnimation = GetComponent<PlayerAnimation>();
        _playerCombat = GetComponent<PlayerCombat>();
    }

    private void Update()
    {
        if (_playerMovement.IsMoving)
        {
            _playerAnimation.PlayTurnAnimation(TurnType.None);
            return;
        }

        TurnType turnType = SelectTurnType(GetAngleToCamera());

        _playerAnimation.PlayTurnAnimation(turnType);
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
        return Mathf.DeltaAngle(transform.eulerAngles.y, _cameraTransform.eulerAngles.y);
    }
}
