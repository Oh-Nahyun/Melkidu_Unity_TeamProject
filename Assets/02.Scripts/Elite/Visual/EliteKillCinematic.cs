using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// 처치 화면 연출을 실제 시간으로 재생하고 스스로 사라진다. 엘리트가 디졸브로 꺼져도 끊기지 않게 따로 만든다.
public class EliteKillCinematic : MonoBehaviour
{
    // GameFeelCanvas(100)보다 위에 그린다.
    private const int SortingOrder = 110;

    private EliteKillCinematicSettings _settings;
    private Vector3 _hitPoint;
    private float _sizeScale;

    private Image _flash;
    private RectTransform _barTop;
    private RectTransform _barBottom;

    public static void Play(EliteKillCinematicSettings settings, Vector3 hitPoint, float sizeScale)
    {
        if (settings == null)
            return;

        EliteKillCinematic cinematic = new GameObject(nameof(EliteKillCinematic)).AddComponent<EliteKillCinematic>();
        cinematic._settings = settings;
        cinematic._hitPoint = hitPoint;
        cinematic._sizeScale = sizeScale;
        cinematic.BuildCanvas();
        cinematic.StartCoroutine(cinematic.Run());
    }

    private void BuildCanvas()
    {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;

        _flash = CreateImage("Flash", _settings.FlashColor);
        Stretch(_flash.rectTransform, 0f, 1f);

        _barTop = CreateImage("LetterboxTop", Color.black).rectTransform;
        _barBottom = CreateImage("LetterboxBottom", Color.black).rectTransform;
        ApplyLetterbox(0f);
    }

    private Image CreateImage(string name, Color color)
    {
        var child = new GameObject(name, typeof(RectTransform), typeof(Image));
        child.transform.SetParent(transform, false);

        Image image = child.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private IEnumerator Run()
    {
        float start = Time.unscaledTime;
        float total = _settings.TotalDuration;
        int spawnedWaves = 0;
        bool hasReleased = false;

        while (true)
        {
            float elapsed = Time.unscaledTime - start;

            SetFlash(elapsed);
            ApplyLetterbox(GetLetterbox(elapsed));

            while (spawnedWaves < _settings.ShockwaveCount && elapsed >= spawnedWaves * _settings.ShockwaveInterval)
            {
                SpawnShockwave();
                spawnedWaves++;
            }

            if (!hasReleased && elapsed >= _settings.ReleaseTime)
            {
                hasReleased = true;
                if (_settings.ReleaseShake != null)
                {
                    _settings.ReleaseShake.Play(_hitPoint, _settings.ReleaseShakeStrength);
                }
            }

            if (elapsed >= total)
                break;

            yield return null;
        }

        Destroy(gameObject);
    }

    private void SetFlash(float elapsed)
    {
        float fade = 1f - Mathf.Clamp01(elapsed / _settings.FlashDuration);
        Color color = _settings.FlashColor;
        color.a *= fade * fade;
        _flash.color = color;
    }

    // 0 = 띠 없음, 1 = 다 들어옴. 빠르게 들어왔다가 천천히 걷힌다.
    private float GetLetterbox(float elapsed)
    {
        if (elapsed < _settings.LetterboxHoldUntil)
            return Mathf.Clamp01(elapsed / _settings.LetterboxInDuration);

        float t = Mathf.Clamp01((elapsed - _settings.LetterboxHoldUntil) / _settings.LetterboxOutDuration);
        return 1f - Mathf.SmoothStep(0f, 1f, t);
    }

    private void ApplyLetterbox(float amount)
    {
        float height = _settings.LetterboxRatio * amount;
        Stretch(_barTop, 1f - height, 1f);
        Stretch(_barBottom, 0f, height);
    }

    private static void Stretch(RectTransform rect, float minY, float maxY)
    {
        rect.anchorMin = new Vector2(0f, minY);
        rect.anchorMax = new Vector2(1f, maxY);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private void SpawnShockwave()
    {
        if (_settings.ShockwavePrefab == null)
            return;

        // 파동은 Awake 에서 지름을 정하므로 생성 뒤에 배율을 곱한다.
        EliteRoarShockwave wave = Instantiate(_settings.ShockwavePrefab, _hitPoint, Quaternion.identity);
        wave.transform.localScale *= _settings.ShockwaveScale * _sizeScale;
        wave.ApplyTheme(true);
    }
}
