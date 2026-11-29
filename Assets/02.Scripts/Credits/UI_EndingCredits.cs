using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 엔딩 크레딧. 클리어 화면에서 로딩 씬(그을린 화면)을 거쳐 들어오는 크레딧 씬에 하나 둔다.
// 배경은 로딩 화면과 같은 그을린 화면(Transition_Cool 머티리얼)이라 로딩 씬에서 끊기지 않고 이어진다.
// 1. 게임 로고와 팀 이름 카드가 점화 · 불길 · 훑는 빛 연출로 나타났다 사라진다 (UI_CreditsTitleCard)
// 2. 팀원 소개(마지막은 그림 없는 '그리고 / 당신')가 아래에서 위로 천천히 올라간다. 항목마다 화면 아래쪽 일정 높이를 지날 때 불길이 번지듯 드러난다
// 3. 마무리 카드가 한 장씩 드러났다 사라지고, 마지막 카드(To Be Continued)는 남는다
// 4. 잠시 뒤 안내 문구가 깜빡이고, 아무 키(또는 마우스 버튼)를 누르면 마지막 카드가 사라진 뒤 로딩 씬을 거쳐 타이틀 씬을 불러온다
// 불길이 번지듯 드러나는 모양은 HUD/Ending Reveal 셰이더가 그리고, 묶음마다 머티리얼을 복제해 진행 값만 넣는다(CreditsRevealGroup).
// 앞 씬에서 느려진 게임 속도와 상관없이 흐르도록 실제 시간을 쓰되, 오래 걸린 프레임은 잘라서 센다(CreditsTime).
[RequireComponent(typeof(RectTransform))]
public class UI_EndingCredits : MonoBehaviour
{
    // 드러나는 셰이더(HUD/Ending Reveal)를 쓰는 원본 머티리얼. 묶음마다 복제해 쓴다
    [SerializeField]
    private Material _revealMaterial;

    [Header("타이틀 카드")]
    // 게임 로고와 팀 이름 카드 (점화 · 훑는 빛 · 잔불 빛 연출은 이 컴포넌트가 맡는다)
    [SerializeField]
    private UI_CreditsTitleCard _titleCard;

    [Header("팀원 롤")]
    // 위로 올라가는 묶음. 캔버스 위쪽에 붙이고 기준점(pivot)을 위쪽 가운데로 둔다
    [SerializeField]
    private RectTransform _rollContent;

    // 롤 항목 (팀원: 그림 + 역할 · 부서 · 이름, 마지막: 가운데 '그리고 / 당신'). 위에서부터 순서대로
    [SerializeField]
    private RectTransform[] _rollEntries;

    // 롤 묶음이 화면 아래에서 들어와 위로 다 빠져나갈 때까지 걸리는 시간 (초)
    [SerializeField]
    private float _rollDuration = 31f;

    // 항목 가운데가 화면 아래에서 이 비율 높이를 지나면 드러나기 시작한다
    [SerializeField]
    private float _rollRevealHeight = 0.3f;

    // 항목 하나가 다 드러나는 시간 (초)
    [SerializeField]
    private float _rollEntryRevealDuration = 1.8f;

    [Header("마무리 카드")]
    // 한 장씩 나오는 카드. 마지막 카드는 사라지지 않고 남는다
    [SerializeField]
    private RectTransform[] _closingCards;

    // 마지막이 아닌 카드가 다 드러난 뒤 머무는 시간 (초)
    [SerializeField]
    private float _closingHoldDuration = 2.6f;

    [Header("공통")]
    // 카드가 다 드러나는 시간 (초)
    [SerializeField]
    private float _revealDuration = 1.3f;

    // 카드가 다 사라지는 시간 (초)
    [SerializeField]
    private float _hideDuration = 0.9f;

    // 카드가 사라지고 다음 카드가 나오기까지 비워 두는 시간 (초)
    [SerializeField]
    private float _cardGap = 0.4f;

    // 씬이 켜지고 첫 카드가 시작되기 전에 기다리는 시간 (초)
    [SerializeField]
    private float _startDelay = 0.6f;

    [Header("안내 문구")]
    // "아무 키나 누르세요" 안내 문구
    [SerializeField]
    private CanvasGroup _hint;

    // 마지막 카드가 다 드러난 뒤 안내 문구가 나오기까지 기다리는 시간 (초)
    [SerializeField]
    private float _hintDelay = 2f;

    // 안내 문구가 나타나는 시간 (초)
    [SerializeField]
    private float _hintFadeDuration = 0.6f;

    // 안내 문구가 한 번 깜빡이는 주기 (초)
    [SerializeField]
    private float _hintPulsePeriod = 1.6f;

    // 깜빡일 때 가장 흐린 투명도
    [SerializeField]
    private float _hintMinAlpha = 0.35f;

    // 크레딧이 끝나고 불러올 타이틀 씬 이름. Build Profiles의 씬 목록에 들어 있어야 불러올 수 있다.
    // 지금은 테스트용으로 Test_Title을 넣어 두었다(정식 타이틀 씬이 정해지면 바꾼다)
    [SerializeField]
    private string _titleSceneName = "Test_Title";

    private readonly Dictionary<RectTransform, CreditsRevealGroup> _groups = new Dictionary<RectTransform, CreditsRevealGroup>();
    private RectTransform _rect;
    private Coroutine _playRoutine;

    private void Awake()
    {
        _rect = (RectTransform)transform;

        foreach (RectTransform entry in _rollEntries)
            AddGroup(entry);

        foreach (RectTransform card in _closingCards)
            AddGroup(card);

        HideAll();
    }

    private void OnEnable()
    {
        _playRoutine = StartCoroutine(Play());
    }

    private void OnDisable()
    {
        if (_playRoutine != null)
        {
            StopCoroutine(_playRoutine);
            _playRoutine = null;
        }
    }

    private void OnDestroy()
    {
        foreach (CreditsRevealGroup group in _groups.Values)
            group.Release();

        _groups.Clear();
    }

    private IEnumerator Play()
    {
        HideAll();

        // 씬이 막 켜진 프레임들은 오래 걸리므로 아무것도 보이지 않은 채 잠시 기다린 뒤 시작한다
        yield return WaitRealtime(_startDelay);

        if (_titleCard != null)
            yield return _titleCard.Play();

        yield return WaitRealtime(_cardGap);
        yield return Roll();
        yield return WaitRealtime(_cardGap);

        RectTransform lastCard = null;
        for (int i = 0; i < _closingCards.Length; i++)
        {
            RectTransform card = _closingCards[i];
            yield return Animate(_revealDuration, value => SetReveal(card, value));

            if (i == _closingCards.Length - 1)
            {
                lastCard = card;
                break;
            }

            yield return WaitRealtime(_closingHoldDuration);
            yield return Animate(_hideDuration, value => SetReveal(card, 1f - value));
            yield return WaitRealtime(_cardGap);
        }

        yield return WaitRealtime(_hintDelay);
        yield return WaitForAnyKey();

        SetHintAlpha(0f);
        if (lastCard != null)
            yield return Animate(_hideDuration, value => SetReveal(lastCard, 1f - value));

        _playRoutine = null;
        LoadTitle();
    }

    // 롤 묶음을 화면 아래에서 위로 같은 빠르기로 올리고, 정해 둔 높이를 지난 항목부터 드러낸다
    private IEnumerator Roll()
    {
        if (_rollContent == null)
            yield break;

        // 첫 항목 가운데가 드러나는 높이에서 출발해, 묶음 아래쪽이 화면 위로 다 빠져나갈 때 끝난다
        float screenHeight = _rect.rect.height;
        float startY = -screenHeight;
        SetRollY(startY);
        if (_rollEntries.Length > 0)
            startY += screenHeight * _rollRevealHeight - GetHeightFromBottom(_rollEntries[0]);

        float endY = _rollContent.rect.height;
        float[] revealStartTimes = new float[_rollEntries.Length];
        for (int i = 0; i < revealStartTimes.Length; i++)
            revealStartTimes[i] = -1f;

        float elapsed = 0f;
        while (elapsed < _rollDuration)
        {
            elapsed += CreditsTime.DeltaTime;
            SetRollY(Mathf.Lerp(startY, endY, Mathf.Clamp01(elapsed / _rollDuration)));

            for (int i = 0; i < _rollEntries.Length; i++)
            {
                RectTransform entry = _rollEntries[i];
                if (revealStartTimes[i] < 0f && GetHeightFromBottom(entry) >= screenHeight * _rollRevealHeight)
                    revealStartTimes[i] = elapsed;

                if (revealStartTimes[i] >= 0f)
                    SetReveal(entry, Smooth(elapsed - revealStartTimes[i], _rollEntryRevealDuration));
            }

            yield return null;
        }
    }

    // 안내 문구를 띄우고 깜빡이며 아무 키나 누를 때까지 기다린다 (엔딩 화면과 같은 방식)
    private IEnumerator WaitForAnyKey()
    {
        float elapsed = 0f;
        while (!MenuInput.AnyPressed())
        {
            elapsed += CreditsTime.DeltaTime;
            float appear = Mathf.Clamp01(elapsed / Mathf.Max(_hintFadeDuration, Mathf.Epsilon));
            float wave = 0.5f + 0.5f * Mathf.Cos(elapsed * 2f * Mathf.PI / Mathf.Max(_hintPulsePeriod, Mathf.Epsilon));
            SetHintAlpha(appear * Mathf.Lerp(_hintMinAlpha, 1f, wave));
            yield return null;
        }
    }

    // 연출 매니저가 건너뛰면 남은 크레딧 없이 바로 타이틀로 돌아간다
    public void Skip()
    {
        if (_playRoutine == null) return;

        StopCoroutine(_playRoutine);
        _playRoutine = null;
        LoadTitle();
    }

    private void LoadTitle()
    {
        if (!Application.CanStreamedLevelBeLoaded(_titleSceneName))
        {
            Debug.LogWarning($"[UI_EndingCredits] '{_titleSceneName}' 씬을 불러올 수 없습니다. Build Profiles의 씬 목록에 넣어 주세요.");
            return;
        }

        Time.timeScale = 1f;
        SceneLoader.Load(_titleSceneName);
    }

    private void HideAll()
    {
        foreach (CreditsRevealGroup group in _groups.Values)
            group.SetReveal(0f);

        SetHintAlpha(0f);
    }

    private void AddGroup(RectTransform root)
    {
        if (root != null && !_groups.ContainsKey(root))
            _groups.Add(root, new CreditsRevealGroup(root, _revealMaterial));
    }

    private void SetReveal(RectTransform root, float value)
    {
        if (root != null && _groups.TryGetValue(root, out CreditsRevealGroup group))
            group.SetReveal(value);
    }

    // 롤 묶음 위쪽을 캔버스 위쪽에서 y만큼 올린다 (음수면 아래로)
    private void SetRollY(float y)
    {
        _rollContent.anchoredPosition = new Vector2(_rollContent.anchoredPosition.x, y);
    }

    private void SetHintAlpha(float alpha)
    {
        if (_hint != null)
            _hint.alpha = alpha;
    }

    // 항목 가운데가 화면 아래에서 얼마나 올라왔는지 (캔버스 단위)
    private float GetHeightFromBottom(RectTransform entry)
    {
        Vector3 center = entry.TransformPoint(entry.rect.center);
        return _rect.InverseTransformPoint(center).y - _rect.rect.yMin;
    }

    // elapsed / duration을 0~1로 자르고 부드럽게 만든다
    private static float Smooth(float elapsed, float duration)
    {
        return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / Mathf.Max(duration, Mathf.Epsilon)));
    }

    // 0에서 1까지 부드럽게 올리며 apply에 넣는다
    private static IEnumerator Animate(float duration, Action<float> apply)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += CreditsTime.DeltaTime;
            apply(Smooth(elapsed, duration));
            yield return null;
        }

        apply(1f);
    }

    // 오래 걸린 프레임도 MaxFrameDelta만큼만 센다 (CreditsTime)
    private static IEnumerator WaitRealtime(float seconds)
    {
        float elapsed = 0f;
        while (elapsed < seconds)
        {
            elapsed += CreditsTime.DeltaTime;
            yield return null;
        }
    }
}
