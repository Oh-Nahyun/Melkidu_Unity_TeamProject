using UnityEngine;

// 플레이어 상태 클래스들이 함께 쓰는 컴포넌트 참조와 상태 사이에 넘기는 값
public class PlayerStateContext
{
    public PlayerStateMachine StateMachine { get; }
    public PlayerInputReader PlayerInputReader { get; }
    public PlayerMovement PlayerMovement { get; }
    public PlayerCombat PlayerCombat { get; }
    public PlayerDash PlayerDash { get; }
    public PlayerTurn PlayerTurn { get; }
    public PlayerParry PlayerParry { get; }
    public PlayerHealth PlayerHealth { get; }
    public PlayerDualBlade PlayerDualBlade { get; }
    public PlayerHit PlayerHit { get; }
    public PlayerCamera PlayerCamera { get; }
    public PlayerTargeting PlayerTargeting { get; }
    public PlayerStamina PlayerStamina { get; }
    public PlayerAnimation PlayerAnimation { get; }
    public PlayerGameFeel PlayerGameFeel { get; }
    public PlayerSkill PlayerSkill { get; }
    public PlayerOneHandSkill PlayerOneHandSkill { get; }
    public PlayerDualBladeSkill PlayerDualBladeSkill { get; }
    public PlayerSound PlayerSound { get; }

    // 피격·가드 브레이크 상태가 반응 방향을 정할 때 쓰는 마지막 피격 방향
    public Vector3 LastHitDirection { get; set; }

    // 스태미나가 바닥나 패링·가드가 끝났을 때 켠다. 켜져 있으면 가드 키를 누르고 있어도 다시 들어가지 않고, 키를 떼면 꺼진다
    public bool IsGuardHoldBlocked { get; set; }

    public PlayerStateContext(GameObject player, PlayerStateMachine stateMachine)
    {
        StateMachine = stateMachine;
        PlayerInputReader = player.GetComponent<PlayerInputReader>();
        PlayerMovement = player.GetComponent<PlayerMovement>();
        PlayerCombat = player.GetComponent<PlayerCombat>();
        PlayerDash = player.GetComponent<PlayerDash>();
        PlayerTurn = player.GetComponent<PlayerTurn>();
        PlayerParry = player.GetComponent<PlayerParry>();
        PlayerHealth = player.GetComponent<PlayerHealth>();
        PlayerDualBlade = player.GetComponent<PlayerDualBlade>();
        PlayerHit = player.GetComponent<PlayerHit>();
        PlayerCamera = player.GetComponent<PlayerCamera>();
        PlayerTargeting = player.GetComponent<PlayerTargeting>();
        PlayerStamina = player.GetComponent<PlayerStamina>();
        PlayerAnimation = player.GetComponent<PlayerAnimation>();
        PlayerGameFeel = player.GetComponent<PlayerGameFeel>();
        PlayerSkill = player.GetComponent<PlayerSkill>();
        PlayerOneHandSkill = player.GetComponent<PlayerOneHandSkill>();
        PlayerDualBladeSkill = player.GetComponent<PlayerDualBladeSkill>();
        PlayerSound = player.GetComponent<PlayerSound>();
    }
}
