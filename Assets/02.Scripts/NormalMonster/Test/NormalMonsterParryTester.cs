using UnityEngine;
using UnityEngine.InputSystem;

// 테스트 전용: 화면 버튼이나 숫자키로 일반 몬스터의 공격 → 패링 → 그로기 흐름을 확인한다. CommonTestScene에서 쓴다.
// 플레이어 패링 판정 대신 IParryable.OnParried를 직접 호출한다. Animator는 직접 건드리지 않는다.
// 공격은 NormalMonsterAttack으로 시작한다. AI가 스스로 공격 중이면 시작하지 못할 수 있다.
// 1: 공격 | 2: 지금 패링 | 3: 공격 후 패링 구간이 열리는 순간 자동 패링
// 카메라 테스트가 클릭하면 커서를 잠그므로, 버튼은 ESC로 커서를 푼 뒤 누르거나 숫자키를 쓴다.
public class NormalMonsterParryTester : MonoBehaviour
{
    private const float GuiMargin = 10f;
    private const float GuiWidth = 260f;
    private const float GuiLineHeight = 22f;
    private const float GuiButtonHeight = 30f;
    private const string NoResultText = "-";

    [Tooltip("테스트할 일반 몬스터")]
    [SerializeField]
    private NormalMonster _monster;

    [Tooltip("자동 패링 대기 시간(초). 이 시간 안에 패링 구간이 열리지 않으면 대기를 취소한다")]
    [SerializeField, Min(0f)]
    private float _autoParryTimeout = 2f;

    private NormalMonsterAnimation _animation;
    private NormalMonsterAttack _attack;
    private NormalMonsterParry _parry;
    private ParryStack _parryStack;

    private bool _isAutoParryPending;
    private float _autoParryUntil;
    private string _lastResultText = NoResultText;

    private void Start()
    {
        if (_monster == null)
        {
            Debug.LogError($"{nameof(NormalMonsterParryTester)}: {nameof(_monster)}가 비어 있습니다.", this);
            enabled = false;
            return;
        }

        _animation = _monster.GetComponent<NormalMonsterAnimation>();
        _attack = _monster.GetComponent<NormalMonsterAttack>();
        _parry = _monster.GetComponent<NormalMonsterParry>();
        _parryStack = _monster.GetComponent<ParryStack>();
        if (_animation == null || _attack == null || _parry == null || _parryStack == null)
        {
            Debug.LogError($"{nameof(NormalMonsterParryTester)}: 몬스터에 애니메이션·공격·패링·ParryStack 컴포넌트가 없습니다.", this);
            enabled = false;
        }
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.digit1Key.wasPressedThisFrame)
            {
                Attack();
            }

            if (keyboard.digit2Key.wasPressedThisFrame)
            {
                Parry();
            }

            if (keyboard.digit3Key.wasPressedThisFrame)
            {
                AttackWithAutoParry();
            }
        }

        TickAutoParry();
    }

    private void OnGUI()
    {
        if (_parry == null)
            return;

        int line = 0;
        DrawLine(line++, $"State: {_animation.CurrentStateName}");
        DrawLine(line++, $"패링 구간: {(_parry.IsParryableAttackActive ? "열림" : "닫힘")}   자동 대기: {(_isAutoParryPending ? "O" : "X")}");
        DrawLine(line++, $"그로기: {(_parryStack.IsGroggy ? "O" : "X")}   누적: {_parryStack.Current}/{_parryStack.Threshold}");
        DrawLine(line++, $"마지막 패링 결과: {_lastResultText}");

        float y = GuiMargin + line * GuiLineHeight;
        if (DrawButton(ref y, "1: 공격"))
        {
            Attack();
        }

        if (DrawButton(ref y, "2: 지금 패링"))
        {
            Parry();
        }

        if (DrawButton(ref y, "3: 공격 + 자동 패링"))
        {
            AttackWithAutoParry();
        }
    }

    private void Attack()
    {
        if (!_attack.TryBegin())
        {
            _lastResultText = "공격 시작 못 함 (이미 공격 중이거나 Locomotion 아님)";
        }
    }

    // 플레이어가 패링에 성공한 것처럼 OnParried를 호출한다. 구간이 닫혀 있으면 Blocked가 나온다.
    private void Parry()
    {
        _isAutoParryPending = false;
        bool wasActive = _parry.IsParryableAttackActive;
        ParryResult result = _parry.OnParried(new ParryContext(gameObject, _monster.transform.position, false));
        _lastResultText = wasActive ? result.ToString() : $"{result} (구간 아님)";
    }

    private void AttackWithAutoParry()
    {
        if (!_attack.TryBegin())
        {
            _lastResultText = "공격 시작 못 함 (이미 공격 중이거나 Locomotion 아님)";
            return;
        }

        _isAutoParryPending = true;
        _autoParryUntil = Time.time + _autoParryTimeout;
    }

    private void TickAutoParry()
    {
        if (!_isAutoParryPending)
            return;

        if (_parry.IsParryableAttackActive)
        {
            Parry();
            return;
        }

        if (Time.time > _autoParryUntil)
        {
            _isAutoParryPending = false;
            _lastResultText = "자동 패링 취소 (구간이 열리지 않음)";
        }
    }

    private static void DrawLine(int line, string text)
    {
        GUI.Label(new Rect(GuiMargin, GuiMargin + line * GuiLineHeight, GuiWidth, GuiLineHeight), text);
    }

    private static bool DrawButton(ref float y, string text)
    {
        bool clicked = GUI.Button(new Rect(GuiMargin, y, GuiWidth, GuiButtonHeight), text);
        y += GuiButtonHeight;
        return clicked;
    }
}
