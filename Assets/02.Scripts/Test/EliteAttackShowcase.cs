using System.Collections;
using UnityEngine;

// 엘리트 공격 시연 씬 전용. AI 를 끄고 지정한 공격 하나만 "예고 → 공격 → 대기"로 계속 반복한다.
// 공격 모션, 판정 범위(예고 표시), 땅 속성 효과를 공격별로 나란히 확인할 때 쓴다.
// 플레이어가 없으므로 데미지는 들어가지 않는다.
[RequireComponent(typeof(EliteRig))]
public class EliteAttackShowcase : MonoBehaviour
{
    private static readonly int LocomotionHash = Animator.StringToHash("Locomotion");

    // 머리 위 이름표 크기(픽셀).
    private const float LabelWidth = 220f;
    private const float LabelHeight = 24f;

    [Tooltip("반복할 공격. EliteAttack 공격 목록의 번호 (0 = Attack01)")]
    [SerializeField] private int _attackIndex;

    [Tooltip("공격 전에 예고를 보여주는 시간(초)")]
    [SerializeField] private float _telegraphDuration = 0.4f;

    [Tooltip("공격이 끝나고 다음 예고까지 기다리는 시간(초). 시연 카메라의 공통 간격을 켜면 그 값을 쓴다.")]
    [SerializeField] private float _interval = 1.5f;

    [Tooltip("공격 상태로 들어가지 못하면 이 시간 뒤에 다음 반복으로 넘어간다(초)")]
    [SerializeField] private float _entryTimeout = 2f;

    [Tooltip("격노 모습(세트4 색 + 땅 속성 오라)으로 보여줄지. 격노 전용 공격에 켠다.")]
    [SerializeField] private bool _showRageVisual;

    [Tooltip("머리 위에 공격 이름을 띄울지")]
    [SerializeField] private bool _showLabel = true;

    [Tooltip("이름표를 띄울 높이 (엘리트 발밑 기준, m). 엘리트 크기 1 기준이며 크기 배율이 곱해진다.")]
    [SerializeField] private float _labelHeight = 2.3f;

    private EliteRig _rig;
    private Coroutine _loopRoutine;
    private WaitForSeconds _telegraphWait;
    private WaitForSeconds _intervalWait;
    private GUIStyle _labelStyle;
    private string _label = string.Empty;

    // 시연 카메라(EliteShowcaseCamera)가 순서를 정하고 이름을 띄울 때 읽는다.
    public int AttackIndex => _attackIndex;
    public string Label => _label;

    // 시연 카메라가 바라보는 높이와 거리를 엘리트 크기에 맞출 때 읽는다.
    public float SizeScale => _rig.SizeScale;

    private void Awake()
    {
        _rig = GetComponent<EliteRig>();
        _telegraphWait = new WaitForSeconds(Mathf.Max(0f, _telegraphDuration));
        _intervalWait = new WaitForSeconds(Mathf.Max(0f, _interval));

        // AI 가 플레이어를 찾아 움직이거나 다른 공격을 고르지 않도록 끈다. Start 전에 꺼서 AI 초기화도 건너뛴다.
        if (TryGetComponent(out EliteMonsterAI ai))
        {
            ai.enabled = false;
        }
    }

    private void OnEnable()
    {
        _loopRoutine = StartCoroutine(ShowcaseLoop());
    }

    // 시연 카메라가 모든 엘리트에 같은 간격을 줄 때 부른다. use 가 false 면 이 엘리트의 간격으로 돌아간다.
    public void SetIntervalOverride(bool use, float seconds)
    {
        _intervalWait = new WaitForSeconds(Mathf.Max(0f, use ? seconds : _interval));
    }

    private void OnDisable()
    {
        if (_loopRoutine != null)
        {
            StopCoroutine(_loopRoutine);
            _loopRoutine = null;
        }
    }

    private IEnumerator ShowcaseLoop()
    {
        // 다른 컴포넌트(공격 목록, 머티리얼 교체 등)의 초기화가 끝난 뒤 시작한다.
        yield return null;

        EliteAttackData attack = _rig.Attack != null ? _rig.Attack.GetAttack(_attackIndex) : null;
        if (attack == null)
        {
            Debug.LogError($"[EliteAttackShowcase] {_attackIndex}번 공격 데이터가 없습니다.", this);
            yield break;
        }

        _label = $"{_attackIndex + 1:00}. {attack.name}";
        int stateHash = _rig.Attack.GetStateHash(_attackIndex);

        if (_showRageVisual)
        {
            ShowRageVisual();
        }

        // 강 공격은 AI 와 같이 공격 데이터의 예고 시간을 쓴다.
        WaitForSeconds telegraphWait = attack.TryGetHeavyTelegraphDuration(out float heavyDuration)
            ? new WaitForSeconds(heavyDuration)
            : _telegraphWait;

        while (true)
        {
            BeginTelegraph(attack);
            yield return telegraphWait;

            _rig.Attack.BeginAttack();
            _rig.Animator.SetTrigger(stateHash);
            yield return WaitForAttackEnd();

            _rig.EndEffects();
            yield return _intervalWait;
        }
    }

    // AI 가 공격을 고를 때와 같은 예고 연출(바닥 예고, 경고음, 강 공격의 붉은 기운)을 보여준다.
    // 타격 직전의 무기 번쩍임은 BeginAttack 뒤에 EliteAttack 이 알아서 재생한다.
    private void BeginTelegraph(EliteAttackData attack)
    {
        if (_rig.Sound != null)
        {
            _rig.Sound.PlayAttackWarning(attack);
        }

        if (attack.IsHeavy && _rig.HeavyAura != null)
        {
            _rig.HeavyAura.Play();
        }
    }

    // 공격 상태로 들어갔다가 Locomotion 으로 돌아올 때까지 기다린다.
    private IEnumerator WaitForAttackEnd()
    {
        float startTime = Time.time;
        bool entered = false;

        while (true)
        {
            AnimatorStateInfo state = _rig.Animator.GetCurrentAnimatorStateInfo(0);

            if (!entered)
            {
                if (state.shortNameHash != LocomotionHash)
                {
                    entered = true;
                }
                else if (Time.time - startTime >= _entryTimeout)
                {
                    Debug.LogWarning($"[EliteAttackShowcase] {_label} 공격 상태로 들어가지 못했습니다.", this);
                    yield break;
                }
            }
            else if (state.shortNameHash == LocomotionHash && !_rig.Animator.IsInTransition(0))
            {
                yield break;
            }

            yield return null;
        }
    }

    // 격노 공격은 격노 모습으로 보여준다. 표효 없이 바로 세트4 색과 오라를 켠다.
    private void ShowRageVisual()
    {
        if (_rig.MaterialSwapper != null)
        {
            _rig.MaterialSwapper.CompleteSet4Transition();
        }

        if (_rig.RageAura != null)
        {
            _rig.RageAura.Play();
        }
    }

    private void OnGUI()
    {
        if (!_showLabel || string.IsNullOrEmpty(_label))
            return;

        Camera view = Camera.main;
        if (view == null)
            return;

        Vector3 screen = view.WorldToScreenPoint(transform.position + Vector3.up * (_labelHeight * _rig.SizeScale));
        if (screen.z <= 0f)
            return;

        _labelStyle ??= new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontStyle = FontStyle.Bold,
            normal = { textColor = Color.white },
        };

        var rect = new Rect(screen.x - LabelWidth * 0.5f, Screen.height - screen.y - LabelHeight * 0.5f, LabelWidth, LabelHeight);
        GUI.Label(rect, _label, _labelStyle);
    }
}
