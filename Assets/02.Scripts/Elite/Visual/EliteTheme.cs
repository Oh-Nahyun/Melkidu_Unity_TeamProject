using UnityEngine;

// 엘리트 테마색 이펙트가 쓰는 색 보정. EliteThemeSettings 의 색조·채도·명도·발광 강도를 적용한다.
// 설정 에셋이 없으면 원래 색 그대로 쓴다.
// 명도는 일반 밝기(최댓값 1 이하) 색에, 발광 강도는 1을 넘는 HDR 색에 따로 곱한다. 어두운 몸통에 밝은 심을 남길 수 있다.
public static class EliteTheme
{
    private const string SettingsPath = "EliteThemeSettings";

    // 원래 녹색 이펙트의 색조(0~1). 다른 색 이펙트를 테마색으로 바꿀 때 기준이 된다.
    private const float ThemeBaseHue = 0.36f;

    // 최댓값이 1에서 이만큼 넘는 동안 명도 배율에서 발광 배율로 서서히 넘어간다.
    private const float HdrBlendRange = 1f;

    private const float MinPeak = 0.0001f;

    // 시작 색이 이 값 이하로 차이 나면 무채색(흰색·회색)으로 본다. 머티리얼 색을 곱해 쓰는 파티클이라 건드리지 않는다.
    private const float NeutralTolerance = 0.05f;

    private static readonly int[] ParticleColorIds =
    {
        Shader.PropertyToID("_CoreColor"),
        Shader.PropertyToID("_GlowColor"),
        Shader.PropertyToID("_MidColor"),
        Shader.PropertyToID("_EdgeColor"),
    };

    private static readonly MaterialPropertyBlock SharedBlock = new MaterialPropertyBlock();

    private static EliteThemeSettings _settings;
    private static bool _isMissingWarned;

    private static EliteThemeSettings Settings
    {
        get
        {
            if (_settings == null)
            {
                _settings = Resources.Load<EliteThemeSettings>(SettingsPath);
            }

            if (_settings == null && !_isMissingWarned)
            {
                _isMissingWarned = true;
                Debug.LogWarning("[EliteTheme] Resources/EliteThemeSettings 에셋이 없어 원래 색을 씁니다.");
            }

            return _settings;
        }
    }

    // 원래 녹색인 색에 테마 설정을 적용한다.
    public static Color Tint(Color color)
    {
        return Convert(color, false);
    }

    // 녹색이 아닌 색(주황·빨강 등)을 테마 색조로 옮긴 뒤 테마 설정을 적용한다.
    public static Color Retheme(Color color)
    {
        return Convert(color, true);
    }

    private static Color Convert(Color color, bool replaceHue)
    {
        EliteThemeSettings settings = Settings;
        if (settings == null)
            return color;

        float peak = Mathf.Max(color.r, Mathf.Max(color.g, color.b));
        if (peak < MinPeak)
            return color;

        // 최댓값을 1로 맞춘 색에서 색조·채도를 바꾸고, 원래 세기는 명도·발광 배율로 다시 곱한다.
        Color.RGBToHSV(new Color(color.r / peak, color.g / peak, color.b / peak), out float hue, out float saturation, out _);

        float hueShift = settings.HueShift / 360f;
        hue = Mathf.Repeat((replaceHue ? ThemeBaseHue : hue) + hueShift, 1f);
        saturation = Mathf.Clamp01(saturation * settings.Saturation);

        var tone = Color.HSVToRGB(hue, saturation, 1f);
        float glowWeight = Mathf.Clamp01((peak - 1f) / HdrBlendRange);
        float scale = peak * Mathf.Lerp(settings.Value, settings.Intensity, glowWeight);

        return new Color(tone.r * scale, tone.g * scale, tone.b * scale, color.a);
    }

    // 머티리얼에 저장된 색을 테마에 맞춰 이 렌더러에만 덮어쓴다(공유 머티리얼은 그대로).
    public static void TintRenderer(Renderer target, int[] colorIds, bool replaceHue = false)
    {
        if (target == null)
            return;

        Material material = target.sharedMaterial;
        if (material == null)
            return;

        target.GetPropertyBlock(SharedBlock);
        bool changed = false;
        foreach (int colorId in colorIds)
        {
            if (!material.HasColor(colorId))
                continue;

            Color source = material.GetColor(colorId);
            SharedBlock.SetColor(colorId, replaceHue ? Retheme(source) : Tint(source));
            changed = true;
        }

        if (changed)
        {
            target.SetPropertyBlock(SharedBlock);
        }
    }

    // 파티클의 시작 색(무채색 제외)과 불티 머티리얼 색을 테마에 맞춘다.
    // replaceHue: 녹색이 아닌 이펙트를 테마 색조로 옮길 때. includeStartColor: 시작 색까지 바꿀지(이미 녹색이면 끈다)
    public static void TintParticle(ParticleSystem particle, bool replaceHue = false, bool includeStartColor = true)
    {
        if (particle == null)
            return;

        if (includeStartColor)
        {
            ParticleSystem.MainModule main = particle.main;
            main.startColor = TintStartColor(main.startColor, replaceHue);
        }

        if (particle.TryGetComponent(out ParticleSystemRenderer particleRenderer))
        {
            TintRenderer(particleRenderer, ParticleColorIds, replaceHue);
        }
    }

    private static ParticleSystem.MinMaxGradient TintStartColor(ParticleSystem.MinMaxGradient source, bool replaceHue)
    {
        switch (source.mode)
        {
            case ParticleSystemGradientMode.Color:
                return new ParticleSystem.MinMaxGradient(TintNonNeutral(source.color, replaceHue));
            case ParticleSystemGradientMode.TwoColors:
                return new ParticleSystem.MinMaxGradient(
                    TintNonNeutral(source.colorMin, replaceHue),
                    TintNonNeutral(source.colorMax, replaceHue)
                );
            default:
                return source;
        }
    }

    private static Color TintNonNeutral(Color color, bool replaceHue)
    {
        if (IsNeutral(color))
            return color;

        return replaceHue ? Retheme(color) : Tint(color);
    }

    private static bool IsNeutral(Color color)
    {
        float max = Mathf.Max(color.r, Mathf.Max(color.g, color.b));
        float min = Mathf.Min(color.r, Mathf.Min(color.g, color.b));
        return max - min <= NeutralTolerance;
    }
}
