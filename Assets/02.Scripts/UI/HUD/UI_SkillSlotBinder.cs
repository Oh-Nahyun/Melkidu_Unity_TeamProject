using UnityEngine;

// 플레이어 스킬 상태를 스킬 칸(UI_SkillSlot)에 연결한다. 플레이어 코드는 읽기만 한다.
// - 한손검 스킬(PlayerSkill): 남은 쿨타임을 알려주지 않아, 사용 가능 → 불가로 바뀐 순간부터 _oneHandCooldown 초를 센다.
//   PlayerSkill이 다시 사용 가능해지면 센 값과 상관없이 바로 사용 가능으로 바꾼다
// - 쌍검 스킬(PlayerDualBladeSkill): 쌍검 모드마다 한 번 쓸 수 있어, 쿨타임 대신 이번에 썼는지만 보여 준다
// - 무기 전환은 알리는 이벤트가 없어 PlayerDualBlade 상태를 매 프레임 확인한다 (UI_PlayerHudBinder와 같은 방식)
// - 봉인(보스 기술)은 SetSealed로 켜고 끈다. 실제로 스킬을 막는 처리는 이 스크립트가 하지 않는다
public class UI_SkillSlotBinder : MonoBehaviour
{
    // 센 쿨타임이 끝났는데 PlayerSkill이 아직 사용 불가일 때 보여 줄 최소 남은 초
    private const float MinShownSeconds = 0.1f;

    [SerializeField]
    private UI_SkillSlot _slot;

    [Tooltip("비워 두면 씬에서 찾는다")]
    [SerializeField]
    private PlayerSkill _playerSkill;

    [Tooltip("비워 두면 PlayerSkill과 같은 오브젝트에서 찾는다")]
    [SerializeField]
    private PlayerDualBladeSkill _dualBladeSkill;

    [Tooltip("비워 두면 PlayerSkill과 같은 오브젝트에서 찾는다")]
    [SerializeField]
    private PlayerDualBlade _playerDualBlade;

    [Tooltip("한손검 스킬 쿨타임 (초). PlayerSkill의 쿨타임과 맞춘다")]
    [SerializeField]
    private float _oneHandCooldown = 8f;

    private bool _isDual;
    private bool _wasOneHandReady = true;
    private float _oneHandReadyTime;

    private void Awake()
    {
        if (_slot == null)
            _slot = GetComponent<UI_SkillSlot>();
    }

    private void Start()
    {
        if (_playerSkill == null)
            _playerSkill = FindAnyObjectByType<PlayerSkill>();

        if (_playerSkill != null)
        {
            if (_dualBladeSkill == null)
                _dualBladeSkill = _playerSkill.GetComponent<PlayerDualBladeSkill>();

            if (_playerDualBlade == null)
                _playerDualBlade = _playerSkill.GetComponent<PlayerDualBlade>();
        }

        if (_slot == null)
            return;

        _isDual = _playerDualBlade != null && _playerDualBlade.IsDualBladeMode;
        _slot.SetMode(_isDual);
        _slot.SetReady();
    }

    private void Update()
    {
        if (_slot == null || _playerSkill == null)
            return;

        TrackOneHandCooldown();

        bool isDual = _playerDualBlade != null && _playerDualBlade.IsDualBladeMode;
        if (isDual != _isDual)
        {
            _isDual = isDual;
            _slot.SetMode(isDual);
        }

        if (isDual)
            ShowDualBlade();
        else
            ShowOneHand();
    }

    // 봉인(보스 기술). 보스 쪽에서 봉인을 걸 때 켜고 풀 때 끈다
    public void SetSealed(bool isSealed)
    {
        if (_slot != null)
            _slot.SetSealed(isSealed);
    }

    // 쌍검 모드 동안에도 한손검 쿨타임은 흐르므로 모드와 상관없이 센다
    private void TrackOneHandCooldown()
    {
        bool isReady = _playerSkill.IsReady;
        if (_wasOneHandReady && !isReady)
            _oneHandReadyTime = Time.time + _oneHandCooldown;

        _wasOneHandReady = isReady;
    }

    private void ShowOneHand()
    {
        if (_playerSkill.IsReady)
        {
            _slot.SetReady();
            return;
        }

        float remaining = Mathf.Max(MinShownSeconds, _oneHandReadyTime - Time.time);
        float ratio = _oneHandCooldown > 0f ? remaining / _oneHandCooldown : 0f;
        _slot.SetCooldown(ratio, remaining);
    }

    private void ShowDualBlade()
    {
        if (_dualBladeSkill == null || _dualBladeSkill.CanUse)
            _slot.SetReady();
        else
            _slot.SetSpent();
    }

    [ContextMenu("테스트/봉인 켜기")]
    private void TestSealOn()
    {
        SetSealed(true);
    }

    [ContextMenu("테스트/봉인 끄기")]
    private void TestSealOff()
    {
        SetSealed(false);
    }
}
