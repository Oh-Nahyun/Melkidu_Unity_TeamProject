using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// 엔딩 크레딧 첫 카드(게임 로고 + 팀 이름) 연출. UI_EndingCredits가 Play()를 불러 끝날 때까지 기다린다.
// 1. 점화: 화면 가운데에서 불꽃이 한 번 터지고 가로로 빛줄기가 퍼진다
// 2. 그 자리부터 로고가 불길이 번지듯 드러나고(HUD/Ending Reveal 셰이더), 살짝 큰 크기에서 원래 크기로 자리 잡는다
// 3. 다 드러나면 빛줄기 하나가 로고의 칼날 · 글자 위를 비스듬히 훑고 지나간다 (로고 모양 Mask 안에서만 보인다)
// 4. 로고 뒤 주황빛(잔불)이 은은하게 밝아졌다 어두워진다
// 5. 이어서 팀 이름이 따로 드러나고, 머문 뒤 로고 · 팀 이름이 함께 불타듯 사라진다
// 실제 시간으로 흐르되, 오래 걸린 프레임은 잘라서 센다(CreditsTime).
public class UI_CreditsTitleCard : MonoBehaviour
{
    // 드러나는 셰이더(HUD/Ending Reveal)를 쓰는 원본 머티리얼. 묶음마다 복제해 쓴다
    [SerializeField]
    private Material _revealMaterial;

    [Header("점화")]
    // 가운데에서 터지는 불꽃
    [SerializeField]
    private Image _flash;

    // 불꽃과 함께 가로로 퍼지는 빛줄기
    [SerializeField]
    private Image _flashStreak;

    // 불꽃이 다 사라지는 시간 (초)
    [SerializeField]
    private float _flashDuration = 0.65f;

    // 불꽃이 가장 밝아지는 때 (초)
    [SerializeField]
    private float _flashPeakTime = 0.12f;

    // 불꽃 크기 배율 (처음, 끝)
    [SerializeField]
    private Vector2 _flashScale = new Vector2(0.25f, 1.1f);

    [Header("로고")]
    // 크기가 바뀌는 로고 묶음 (로고 · 잔불 빛 · 훑는 빛)
    [SerializeField]
    private RectTransform _logoRoot;

    // 불길이 번지듯 드러나는 로고 그림
    [SerializeField]
    private RectTransform _logo;

    // 점화 뒤 로고가 드러나기 시작하는 때 (초)
    [SerializeField]
    private float _logoRevealDelay = 0.15f;

    // 로고가 다 드러나는 시간 (초)
    [SerializeField]
    private float _logoRevealDuration = 1.3f;

    // 로고가 처음 나타날 때의 크기 배율
    [SerializeField]
    private float _logoStartScale = 1.06f;

    // 로고가 원래 크기로 자리 잡는 시간 (초)
    [SerializeField]
    private float _logoSettleDuration = 3f;

    [Header("훑는 빛")]
    // 로고 위를 비스듬히 지나가는 빛줄기. 로고 모양 Mask의 자식으로 둔다
    [SerializeField]
    private Image _shine;

    // 로고가 다 드러난 뒤 빛이 지나가기 시작하기까지 기다리는 시간 (초)
    [SerializeField]
    private float _shineDelay = 0.1f;

    // 빛이 로고를 다 지나가는 시간 (초)
    [SerializeField]
    private float _shineDuration = 0.9f;

    // 빛이 지나가는 가로 거리 (캔버스 단위, 가운데 기준 양쪽)
    [SerializeField]
    private float _shineTravel = 1900f;

    [Header("잔불 빛")]
    // 로고 뒤에서 은은하게 밝아졌다 어두워지는 주황빛
    [SerializeField]
    private Image _glow;

    // 잔불 빛이 한 번 밝아졌다 어두워지는 주기 (초)
    [SerializeField]
    private float _glowPulsePeriod = 2.4f;

    // 어두워질 때 줄어드는 밝기 비율 (0이면 깜빡이지 않음)
    [SerializeField]
    private float _glowPulseAmount = 0.45f;

    [Header("팀 이름")]
    // 로고 아래에 따로 드러나는 팀 이름
    [SerializeField]
    private RectTransform _team;

    // 카드가 시작되고 팀 이름이 드러나기 시작하는 때 (초)
    [SerializeField]
    private float _teamRevealDelay = 2.4f;

    // 팀 이름이 다 드러나는 시간 (초)
    [SerializeField]
    private float _teamRevealDuration = 1f;

    [Header("마무리")]
    // 팀 이름까지 다 드러난 뒤 머무는 시간 (초)
    [SerializeField]
    private float _holdDuration = 2.4f;

    // 로고 · 팀 이름이 다 사라지는 시간 (초)
    [SerializeField]
    private float _hideDuration = 0.9f;

    private CreditsRevealGroup _logoGroup;
    private CreditsRevealGroup _teamGroup;
    private Color _flashColor;
    private Color _flashStreakColor;
    private Color _shineColor;
    private Color _glowColor;

    private void Awake()
    {
        _logoGroup = new CreditsRevealGroup(_logo, _revealMaterial);
        _teamGroup = new CreditsRevealGroup(_team, _revealMaterial);
        _flashColor = GetColor(_flash);
        _flashStreakColor = GetColor(_flashStreak);
        _shineColor = GetColor(_shine);
        _glowColor = GetColor(_glow);
        HideAll();
    }

    private void OnDestroy()
    {
        _logoGroup?.Release();
        _teamGroup?.Release();
    }

    // 아무것도 보이지 않는 처음 상태로 되돌린다
    public void HideAll()
    {
        _logoGroup?.SetReveal(0f);
        _teamGroup?.SetReveal(0f);
        SetAlpha(_flash, _flashColor, 0f);
        SetAlpha(_flashStreak, _flashStreakColor, 0f);
        SetAlpha(_shine, _shineColor, 0f);
        SetAlpha(_glow, _glowColor, 0f);
        SetLogoScale(0f);
    }

    // 점화부터 사라질 때까지 한 번 보여 준다
    public IEnumerator Play()
    {
        HideAll();

        float showDuration = _teamRevealDelay + _teamRevealDuration + _holdDuration;
        float elapsed = 0f;
        while (elapsed < showDuration)
        {
            elapsed += CreditsTime.DeltaTime;
            float logoTime = elapsed - _logoRevealDelay;
            float logoReveal = Smooth(logoTime, _logoRevealDuration);

            UpdateFlash(elapsed);
            _logoGroup.SetReveal(logoReveal);
            SetLogoScale(Smooth(logoTime, _logoSettleDuration));
            UpdateShine(logoTime - _logoRevealDuration - _shineDelay);
            UpdateGlow(elapsed, logoReveal);
            _teamGroup.SetReveal(Smooth(elapsed - _teamRevealDelay, _teamRevealDuration));
            yield return null;
        }

        float hideElapsed = 0f;
        while (hideElapsed < _hideDuration)
        {
            hideElapsed += CreditsTime.DeltaTime;
            elapsed += CreditsTime.DeltaTime;
            float remain = 1f - Smooth(hideElapsed, _hideDuration);
            _logoGroup.SetReveal(remain);
            _teamGroup.SetReveal(remain);
            UpdateGlow(elapsed, remain);
            yield return null;
        }

        HideAll();
    }

    // 가장 밝은 때까지 빠르게 밝아졌다가 천천히 사라지며, 불꽃은 커지고 빛줄기는 옆으로 퍼진다
    private void UpdateFlash(float time)
    {
        float duration = Mathf.Max(_flashDuration, Mathf.Epsilon);
        float peak = Mathf.Clamp(_flashPeakTime, Mathf.Epsilon, duration);
        float alpha = time < peak
            ? time / peak
            : 1f - Mathf.Clamp01((time - peak) / Mathf.Max(duration - peak, Mathf.Epsilon));

        float spread = 1f - Mathf.Pow(1f - Mathf.Clamp01(time / duration), 3f);
        SetAlpha(_flash, _flashColor, alpha);
        SetAlpha(_flashStreak, _flashStreakColor, alpha);

        if (_flash != null)
            _flash.rectTransform.localScale = Vector3.one * Mathf.Lerp(_flashScale.x, _flashScale.y, spread);

        if (_flashStreak != null)
            _flashStreak.rectTransform.localScale = new Vector3(spread, 1f, 1f);
    }

    // time이 0에서 지나가는 시간까지 빛줄기를 왼쪽에서 오른쪽으로 옮기며, 가운데에서 가장 밝게 한다
    private void UpdateShine(float time)
    {
        if (_shine == null)
            return;

        float progress = time / Mathf.Max(_shineDuration, Mathf.Epsilon);
        bool isPassing = progress > 0f && progress < 1f;
        SetAlpha(_shine, _shineColor, isPassing ? Mathf.Sin(progress * Mathf.PI) : 0f);

        RectTransform shineRect = _shine.rectTransform;
        float x = Mathf.Lerp(-_shineTravel / 2f, _shineTravel / 2f, Mathf.Clamp01(progress));
        shineRect.anchoredPosition = new Vector2(x, shineRect.anchoredPosition.y);
    }

    // appear(0~1)만큼 나타난 잔불 빛을 주기에 맞춰 밝아졌다 어두워지게 한다
    private void UpdateGlow(float time, float appear)
    {
        float wave = 0.5f + 0.5f * Mathf.Cos(time * 2f * Mathf.PI / Mathf.Max(_glowPulsePeriod, Mathf.Epsilon));
        SetAlpha(_glow, _glowColor, appear * (1f - _glowPulseAmount * (1f - wave)));
    }

    // settle: 0이면 처음 크기, 1이면 원래 크기
    private void SetLogoScale(float settle)
    {
        if (_logoRoot != null)
            _logoRoot.localScale = Vector3.one * Mathf.Lerp(_logoStartScale, 1f, settle);
    }

    // 인스펙터에서 정한 색의 투명도에 alpha를 곱해 넣는다
    private static void SetAlpha(Graphic graphic, Color baseColor, float alpha)
    {
        if (graphic == null)
            return;

        Color color = baseColor;
        color.a *= Mathf.Clamp01(alpha);
        graphic.color = color;
    }

    private static Color GetColor(Graphic graphic)
    {
        return graphic != null ? graphic.color : Color.clear;
    }

    // elapsed / duration을 0~1로 자르고 부드럽게 만든다
    private static float Smooth(float elapsed, float duration)
    {
        return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / Mathf.Max(duration, Mathf.Epsilon)));
    }
}
