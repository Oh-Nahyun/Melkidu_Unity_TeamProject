using System;
using System.Collections;
using UnityEngine;

// 훈련장 튜토리얼. 훈련장에서 조작을 한 단계씩 익힌다.
// 이동 → 달리기 → 대쉬 → 공격 → 스킬 → 가드 → 패링 → 빨간 공격 → 쌍검 전환 → 타깃 고정
// - 전투 시스템 단계(가드 · 패링 · 빨간 공격 · 쌍검 전환 · 타깃 고정)는 처음에 팝업(UI_TutorialPopup)으로 게임을 멈추고 설명한다
// - 모든 단계는 화면 왼쪽 안내(UI_TutorialPrompt)에 할 일과 진행도를 띄우고, 해내면 다음 단계로 넘어간다
// - 더미(TrainingDummy) 행동을 단계에 맞춘다: 가드 · 패링 = 일반 공격, 빨간 공격 = 빨간 공격, 나머지 = 맞기만 함
// - 타깃 고정은 엘리트 · 보스만 잡을 수 있어 더미로는 연습할 수 없다. 팝업으로 설명하고 고정 키를 한 번 누르면 넘어간다
// - 쌍검 전환 단계에 들어가면 쌍검 게이지를 바로 가득 채운다 (그 전까지 모은 양과 상관없이 바로 연습할 수 있게)
// - 훈련장을 나가면 언제든 튜토리얼이 끝난다 (빛무리가 스테이지 1로 안내한다)
// - 훈련장을 처음 나갈 때 한 번만 체력을 가득 채운다 (튜토리얼에서 깎인 체력으로 스테이지 1을 시작하지 않게).
//   다시 들어갔다 나와도 또 채우지 않는다
// - 이어하기로 시작하면 StageProgress가 End()를 불러 시작하지 않고 건너뛴다 (나갈 때 회복도 주지 않는다)
// 플레이어 코드는 바꾸지 않고, 입력 · 패링 · 체력 이벤트를 받아 진행도를 센다.
public class TrainingTutorial : MonoBehaviour
{
    public enum Step
    {
        Move,
        Run,
        Dash,
        Attack,
        Skill,
        Guard,
        Parry,
        RedAttack,
        WeaponSwitch,
        LockOn,
        Done
    }

    [Serializable]
    public class StepSetting
    {
        public string Title;

        [Tooltip("<color=#E9C97E>키</color>처럼 리치 텍스트로 강조할 수 있다")]
        [TextArea] public string Task;

        [Tooltip("키캡으로 보여 줄 조작 키. \"+\", \"/\"는 키캡 없이 기호로 보인다")]
        public string[] Keys;

        [Tooltip("해내야 하는 양. 이동은 거리(m), 달리기는 시간(초), 나머지는 횟수")]
        [Min(1f)] public float Goal = 1f;

        [Tooltip("켜면 단계 시작 때 게임을 멈추고 팝업으로 설명한다")]
        public bool ShowPopup;

        public string PopupTitle;

        [TextArea(3, 8)] public string PopupBody;

        public Sprite PopupPicture;
    }

    // 스킬을 누른 뒤 이 시간 안에 더미가 맞으면 스킬로 맞힌 것으로 본다 (초)
    private const float SkillHitWindow = 3f;

    // 쌍검 게이지를 채울 때 최대 시도 횟수 (보상 값이 작게 바뀌어도 멈추지 않게)
    private const int MaxGaugeFillTries = 10;

    private const string BasicCategory = "기본 조작";
    private const string CombatCategory = "전투 기술";
    private const string DoneCategory = "훈련장";

    [Header("연결")]
    [Tooltip("비워 두면 Player 태그로 찾는다")]
    [SerializeField] private Transform _player;

    [Tooltip("훈련장 구역. 플레이어가 나가면 튜토리얼을 끝낸다")]
    [SerializeField] private StageZone _trainingZone;

    [SerializeField] private TrainingDummy _dummy;
    [SerializeField] private UI_TutorialPrompt _prompt;
    [SerializeField] private UI_TutorialPopup _popup;

    [Header("진행")]
    [Tooltip("씬이 시작되고 첫 안내를 띄울 때까지 기다리는 시간 (실제 시간, 초). 화면 전환 연출이 끝난 뒤에 뜨게 한다")]
    [SerializeField, Min(0f)] private float _startDelay = 3f;

    [Tooltip("단계를 해낸 뒤 다음 단계로 넘어가기까지 (실제 시간, 초)")]
    [SerializeField, Min(0f)] private float _nextStepDelay = 1.2f;

    [Tooltip("모두 끝낸 뒤 완료 안내를 띄워 두는 시간 (실제 시간, 초)")]
    [SerializeField, Min(0f)] private float _doneMessageTime = 5f;

    // 단계별 문구 · 조작 키 · 목표 (Step 순서대로: 이동, 달리기, 대쉬, 공격, 스킬, 가드, 패링, 빨간 공격, 쌍검 전환, 타깃 고정, 완료).
    // 씬에 저장하지 않고 늘 아래 CreateDefaultSteps의 값을 쓴다. 문구를 고치면 씬마다 다시 맞출 필요 없이 모든 씬에 바로 반영된다
    private readonly StepSetting[] _steps = CreateDefaultSteps();

    private PlayerInputReader _input;
    private PlayerParry _parry;
    private PlayerDualBlade _dualBlade;
    private PlayerHealth _health;

    private Step _currentStep;
    private float _progress;
    private bool _isRunning;
    private bool _isEnded;
    private bool _isWaitingNext;
    private bool _isStepActive;
    private Vector3 _lastPlayerPosition;
    private float _skillPressedTime = float.NegativeInfinity;
    private bool _waitingDualBlade;
    private bool _modeBeforeSwitch;
    private bool _isExitHealUsed;

    public bool IsRunning => _isRunning;
    public Step CurrentStep => _currentStep;

    private void Awake()
    {
        if (_player == null)
        {
            var player = GameObject.FindWithTag("Player");
            if (player != null)
                _player = player.transform;
        }

        if (_player == null)
        {
            Debug.LogWarning($"{nameof(TrainingTutorial)}: 플레이어를 찾지 못해 튜토리얼을 시작하지 않습니다.", this);
            return;
        }

        _input = _player.GetComponentInParent<PlayerInputReader>();
        _parry = _player.GetComponentInParent<PlayerParry>();
        _dualBlade = _player.GetComponentInParent<PlayerDualBlade>();
        _health = _player.GetComponentInParent<PlayerHealth>();
    }

    private void OnEnable()
    {
        if (_input != null)
        {
            _input.DashDownEvent += HandleDashDown;
            _input.SkillDownEvent += HandleSkillDown;
            _input.WeaponSwitchDownEvent += HandleWeaponSwitchDown;
            _input.CameraFocusDownEvent += HandleCameraFocusDown;
        }

        if (_parry != null)
        {
            _parry.GuardHitEvent += HandleGuardHit;
            _parry.ParriedEvent += HandleParried;
        }

        if (_dummy != null)
        {
            _dummy.Damaged += HandleDummyDamaged;
            _dummy.AttackParried += HandleDummyAttackParried;
        }

        if (_trainingZone != null)
            _trainingZone.PlayerExited += HandleTrainingZoneExited;
    }

    private void OnDisable()
    {
        if (_input != null)
        {
            _input.DashDownEvent -= HandleDashDown;
            _input.SkillDownEvent -= HandleSkillDown;
            _input.WeaponSwitchDownEvent -= HandleWeaponSwitchDown;
            _input.CameraFocusDownEvent -= HandleCameraFocusDown;
        }

        if (_parry != null)
        {
            _parry.GuardHitEvent -= HandleGuardHit;
            _parry.ParriedEvent -= HandleParried;
        }

        if (_dummy != null)
        {
            _dummy.Damaged -= HandleDummyDamaged;
            _dummy.AttackParried -= HandleDummyAttackParried;
        }

        if (_trainingZone != null)
            _trainingZone.PlayerExited -= HandleTrainingZoneExited;
    }

    private void Start()
    {
        if (_player == null)
            return;

        StartCoroutine(BeginRoutine());
    }

    private IEnumerator BeginRoutine()
    {
        yield return new WaitForSecondsRealtime(_startDelay);

        // 기다리는 동안 끝냈거나(이어하기) 훈련장을 이미 나갔으면 시작하지 않는다
        if (_isEnded || (_trainingZone != null && !_trainingZone.Contains(_player.position)))
            yield break;

        _isRunning = true;
        EnterStep(Step.Move);
    }

    // ---------------- 단계 ----------------

    private void EnterStep(Step step)
    {
        _currentStep = step;
        _progress = 0f;
        _isWaitingNext = false;
        _isStepActive = false;
        _waitingDualBlade = false;
        _lastPlayerPosition = _player.position;

        ApplyDummyBehaviour(step);

        if (step == Step.WeaponSwitch)
            FillDualBladeGauge();

        StepSetting setting = GetSetting(step);
        if (step == Step.Done)
        {
            ShowDone(setting);
            return;
        }

        if (setting != null && setting.ShowPopup && _popup != null)
        {
            if (_prompt != null)
                _prompt.Hide();

            _popup.Show(CombatCategory, setting.PopupTitle, setting.PopupBody, setting.Keys, setting.PopupPicture, _input, BeginStepPrompt);
            return;
        }

        BeginStepPrompt();
    }

    private void BeginStepPrompt()
    {
        if (!_isRunning)
            return;

        StepSetting setting = GetSetting(_currentStep);
        _lastPlayerPosition = _player.position;
        _isStepActive = true;

        if (_prompt != null && setting != null)
        {
            _prompt.Show(GetCategory(_currentStep), setting.Title, setting.Task, setting.Keys, (int)_currentStep, (int)Step.Done);
            UpdateProgressText();
        }
    }

    private static string GetCategory(Step step)
    {
        if (step == Step.Done)
            return DoneCategory;

        return step < Step.Guard ? BasicCategory : CombatCategory;
    }

    // 플레이어 코드에 게이지를 정하는 함수가 없어, 공격 적중 보상(공개 함수)을 남은 양만큼 준다
    private void FillDualBladeGauge()
    {
        if (_dualBlade == null)
            return;

        for (int i = 0; i < MaxGaugeFillTries && !_dualBlade.IsGaugeFull; i++)
            _dualBlade.ApplyAttackHitReward(Mathf.CeilToInt(_dualBlade.MaxGauge - _dualBlade.Gauge));
    }

    private void ApplyDummyBehaviour(Step step)
    {
        if (_dummy == null)
            return;

        switch (step)
        {
            case Step.Guard:
            case Step.Parry:
                _dummy.SetBehaviour(TrainingDummy.DummyBehaviour.NormalAttack);
                break;
            case Step.RedAttack:
                _dummy.SetBehaviour(TrainingDummy.DummyBehaviour.RedAttack);
                break;
            default:
                _dummy.SetBehaviour(TrainingDummy.DummyBehaviour.Passive);
                break;
        }
    }

    private void AddProgress(Step step, float amount)
    {
        if (!_isRunning || !_isStepActive || _isWaitingNext || _currentStep != step)
            return;

        StepSetting setting = GetSetting(step);
        float goal = setting != null ? setting.Goal : 1f;
        _progress = Mathf.Min(goal, _progress + amount);
        UpdateProgressText();

        if (_progress >= goal)
            CompleteStep();
    }

    private void CompleteStep()
    {
        _isWaitingNext = true;
        if (_prompt != null)
            _prompt.ShowComplete();

        StartCoroutine(NextStepRoutine());
    }

    private IEnumerator NextStepRoutine()
    {
        yield return new WaitForSecondsRealtime(_nextStepDelay);

        if (!_isRunning)
            yield break;

        EnterStep(_currentStep + 1);
    }

    private void ShowDone(StepSetting setting)
    {
        if (_prompt != null && setting != null)
        {
            _prompt.Show(GetCategory(Step.Done), setting.Title, setting.Task, setting.Keys, (int)Step.Done, (int)Step.Done);
            _prompt.SetProgress("모든 훈련을 마쳤습니다", 1f);
        }

        if (_dummy != null)
            _dummy.SetBehaviour(TrainingDummy.DummyBehaviour.Passive);

        StartCoroutine(HideDoneRoutine());
    }

    private IEnumerator HideDoneRoutine()
    {
        yield return new WaitForSecondsRealtime(_doneMessageTime);

        _isRunning = false;
        if (_prompt != null)
            _prompt.Hide();
    }

    // 훈련장을 나가면 어느 단계든 튜토리얼을 끝낸다. 처음 나갈 때만 체력을 가득 채운다
    private void HandleTrainingZoneExited(StageZone zone)
    {
        HealOnFirstExit();

        if (_isRunning)
            Finish();
    }

    // 훈련장을 처음 나갈 때 한 번만 체력을 채운다 (드나들며 회복하는 악용을 막는다)
    private void HealOnFirstExit()
    {
        if (_isExitHealUsed)
            return;

        _isExitHealUsed = true;
        if (_health != null && !_health.IsDead)
            _health.Revive();
    }

    // 이어하기로 건너뛸 때 StageProgress가 부른다. 훈련장을 나갈 때의 회복은 이미 쓴 것으로 처리한다
    public void End()
    {
        _isExitHealUsed = true;
        Finish();
    }

    // 튜토리얼을 끝낸다. 아직 시작 전이면 시작하지 않는다
    private void Finish()
    {
        _isEnded = true;
        _isRunning = false;
        _isStepActive = false;
        StopAllCoroutines();

        if (_popup != null)
            _popup.ForceClose();

        if (_prompt != null)
            _prompt.Hide();

        if (_dummy != null)
            _dummy.SetBehaviour(TrainingDummy.DummyBehaviour.Passive);
    }

    private void UpdateProgressText()
    {
        if (_prompt == null)
            return;

        StepSetting setting = GetSetting(_currentStep);
        float goal = setting != null ? setting.Goal : 1f;
        string text;

        switch (_currentStep)
        {
            case Step.Move:
                text = $"{Mathf.FloorToInt(_progress)} / {Mathf.RoundToInt(goal)} m";
                break;
            case Step.Run:
                text = $"{_progress:0.0} / {goal:0} 초";
                break;
            default:
                text = $"{Mathf.FloorToInt(_progress)} / {Mathf.RoundToInt(goal)}";
                break;
        }

        _prompt.SetProgress(text, goal > 0f ? _progress / goal : 1f);
    }

    private StepSetting GetSetting(Step step)
    {
        int index = (int)step;
        return _steps != null && index < _steps.Length ? _steps[index] : null;
    }

    // ---------------- 진행도 세기 ----------------

    private void Update()
    {
        if (!_isRunning || !_isStepActive || _isWaitingNext || _input == null)
            return;

        Vector3 position = _player.position;
        Vector3 moved = position - _lastPlayerPosition;
        moved.y = 0f;
        _lastPlayerPosition = position;

        bool isMoving = _input.MoveInput.sqrMagnitude > 0.01f;

        switch (_currentStep)
        {
            case Step.Move:
                if (isMoving && !_input.IsRunHeld)
                    AddProgress(Step.Move, moved.magnitude);
                break;
            case Step.Run:
                if (isMoving && _input.IsRunHeld)
                    AddProgress(Step.Run, Time.deltaTime);
                break;
            case Step.WeaponSwitch:
                // 이미 쌍검이었다면 한손검으로 돌아가도 전환한 것으로 본다
                if (_waitingDualBlade && _dualBlade != null && _dualBlade.IsDualBladeMode != _modeBeforeSwitch)
                    AddProgress(Step.WeaponSwitch, 1f);
                break;
        }
    }

    private void HandleDashDown()
    {
        if (_input != null && _input.MoveInput.sqrMagnitude > 0.01f)
            AddProgress(Step.Dash, 1f);
    }

    private void HandleSkillDown()
    {
        _skillPressedTime = Time.unscaledTime;
    }

    private void HandleWeaponSwitchDown()
    {
        if (_currentStep != Step.WeaponSwitch || _waitingDualBlade || _dualBlade == null)
            return;

        _waitingDualBlade = true;
        _modeBeforeSwitch = _dualBlade.IsDualBladeMode;
    }

    private void HandleCameraFocusDown()
    {
        AddProgress(Step.LockOn, 1f);
    }

    private void HandleGuardHit(Vector3 toAttacker)
    {
        AddProgress(Step.Guard, 1f);
    }

    private void HandleParried(ParryResult result, Vector3 hitPoint)
    {
        if (result == ParryResult.Blocked)
            return;

        AddProgress(Step.Parry, 1f);
    }

    private void HandleDummyAttackParried(bool isRed)
    {
        if (isRed)
            AddProgress(Step.RedAttack, 1f);
    }

    private void HandleDummyDamaged(DamageInfo damageInfo)
    {
        if (_currentStep == Step.Attack)
        {
            AddProgress(Step.Attack, 1f);
            return;
        }

        if (_currentStep == Step.Skill && Time.unscaledTime - _skillPressedTime <= SkillHitWindow)
            AddProgress(Step.Skill, 1f);
    }

    // ---------------- 기본 문구 ----------------

    // 문구 안 강조 (조작 키 · 핵심 낱말)
    private static string Key(string text)
    {
        return $"<color=#E9C97E>{text}</color>";
    }

    private static StepSetting[] CreateDefaultSteps()
    {
        return new[]
        {
            new StepSetting
            {
                Title = "이동",
                Task = $"{Key("W A S D")}로 천천히 걸어 보세요.",
                Keys = new[] { "W", "A", "S", "D" },
                Goal = 8f,
            },
            new StepSetting
            {
                Title = "달리기",
                Task = $"이동하면서 {Key("Shift")}를 누르고 있으면 달립니다.",
                Keys = new[] { "W A S D", "+", "Shift" },
                Goal = 2f,
            },
            new StepSetting
            {
                Title = "대쉬",
                Task = $"이동하면서 {Key("Space")}로 대쉬하세요.\n대쉬하는 순간에는 공격을 피할 수 있습니다.",
                Keys = new[] { "W A S D", "+", "Space" },
                Goal = 2f,
            },
            new StepSetting
            {
                Title = "공격",
                Task = $"{Key("좌클릭")}으로 더미를 베어 보세요.\n길게 누르면 {Key("강공격")}이 나갑니다.",
                Keys = new[] { "좌클릭" },
                Goal = 3f,
            },
            new StepSetting
            {
                Title = "스킬",
                Task = $"{Key("R")}로 스킬을 써서 더미를 맞히세요.\n{Key("패링")}에 성공하면 스킬 쿨타임이 줄어듭니다.",
                Keys = new[] { "R" },
                Goal = 1f,
            },
            new StepSetting
            {
                Title = "가드",
                Task = $"{Key("우클릭")}을 누르고 있으면 가드합니다.\n더미의 공격을 막아 보세요.",
                Keys = new[] { "우클릭 유지" },
                Goal = 2f,
                ShowPopup = true,
                PopupTitle = "가드와 회색 체력",
                PopupBody = $"{Key("우클릭")}을 누르고 있으면 가드합니다.\n\n" +
                            $"가드로 막아도 체력이 조금 깎이고, 깎인 만큼은 {Key("회색")}으로 남습니다.\n" +
                            "회색 체력은 패링에 성공하면 되찾을 수 있습니다.\n\n" +
                            "가드할 때마다 스테미나가 줄고, 다 떨어지면 가드가 깨집니다.",
            },
            new StepSetting
            {
                Title = "패링",
                Task = $"공격이 닿는 순간 {Key("우클릭")}을 짧게 눌러 받아치세요.",
                Keys = new[] { "우클릭" },
                Goal = 2f,
                ShowPopup = true,
                PopupTitle = "패링",
                PopupBody = $"적의 공격이 닿는 순간에 맞춰 {Key("우클릭")}을 짧게 누르면 패링합니다.\n\n" +
                            $"패링에 성공하면 회색 체력을 되찾고, {Key("쌍검 게이지")}가 크게 오릅니다.\n" +
                            $"{Key("스킬 쿨타임")}도 줄어듭니다.\n\n" +
                            "위험을 감수하고 받아칠수록 강해집니다.",
            },
            new StepSetting
            {
                Title = "빨간 공격",
                Task = $"{Key("붉게 빛나는 공격")}을 패링하세요.",
                Keys = new[] { "우클릭" },
                Goal = 2f,
                ShowPopup = true,
                PopupTitle = "빨간 공격",
                PopupBody = "<color=#E0503C>붉은 기운</color>이 일렁이는 공격은 강한 공격입니다.\n\n" +
                            "가드로 막으면 스테미나가 크게 줄어 가드가 쉽게 깨집니다.\n" +
                            $"붉은 예고를 보면 {Key("패링")}으로 받아치세요.",
            },
            new StepSetting
            {
                Title = "쌍검 전환",
                Task = $"쌍검 게이지를 채워 두었습니다.\n{Key("Tab")}으로 쌍검을 꺼내 보세요.",
                Keys = new[] { "Tab" },
                Goal = 1f,
                ShowPopup = true,
                PopupTitle = "쌍검",
                PopupBody = $"공격을 맞히고 패링할수록 {Key("쌍검 게이지")}가 찹니다.\n\n" +
                            $"게이지가 차면 {Key("Tab")}으로 쌍검을 꺼낼 수 있습니다.\n" +
                            "쌍검은 정해진 시간 동안 더 빠르고 날카롭게 공격합니다.\n\n" +
                            "이번에는 게이지를 가득 채워 두었습니다.",
            },
            new StepSetting
            {
                Title = "타깃 고정",
                Task = $"{Key("T")}를 눌러 보세요.\n엘리트나 보스 앞에서 누르면 시점이 고정됩니다.",
                Keys = new[] { "T" },
                Goal = 1f,
                ShowPopup = true,
                PopupTitle = "타깃 고정",
                PopupBody = $"{Key("T")}를 누르면 바라보는 쪽의 {Key("엘리트")}나 {Key("보스")}에게 시점을 고정합니다.\n\n" +
                            "고정하면 카메라가 상대를 따라가 움직임을 놓치지 않습니다.\n" +
                            $"다시 {Key("T")}를 누르면 고정이 풀립니다.\n\n" +
                            "일반 몬스터와 훈련 더미는 고정할 수 없습니다.",
            },
            new StepSetting
            {
                Title = "훈련 완료",
                Task = $"훈련장을 나가면 빛무리가 길을 안내합니다.\n처음 나갈 때 한 번만 {Key("체력")}이 모두 회복됩니다.",
                Goal = 1f,
            },
        };
    }
}
