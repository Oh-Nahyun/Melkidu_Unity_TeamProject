using UnityEngine;

// 엘리트 테마색 이펙트가 쓰는 색 보정. EliteThemeSettings 의 밝기를 곱해 어둡게 만든다.
// 설정 에셋이 없으면 원래 색 그대로 쓴다.
public static class EliteTheme
{
    private const string SettingsPath = "EliteThemeSettings";

    // 시작 색이 이 값 이하로 차이 나면 무채색(흰색·회색)으로 본다. 머티리얼 색을 곱해 쓰는 파티클이라 건드리지 않는다.
    private const float NeutralTolerance = 0.05f;

    private static readonly int CoreColorId = Shader.PropertyToID("_CoreColor");
    private static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
    private static readonly int[] ParticleColorIds = { CoreColorId, GlowColorId };

    private static readonly MaterialPropertyBlock SharedBlock = new MaterialPropertyBlock();

    private static EliteThemeSettings _settings;
    private static bool _isMissingWarned;

    public static float Brightness
    {
        get
        {
            if (_settings == null)
            {
                _settings = Resources.Load<EliteThemeSettings>(SettingsPath);
            }

            if (_settings != null)
                return _settings.Brightness;

            if (!_isMissingWarned)
            {
                _isMissingWarned = true;
                Debug.LogWarning("[EliteTheme] Resources/EliteThemeSettings 에셋이 없어 원래 색을 씁니다.");
            }

            return 1f;
        }
    }

    // 알파는 그대로 두고 색만 어둡게 한다. HDR 색도 같은 비율로 줄어든다.
    public static Color Darken(Color color)
    {
        float brightness = Brightness;
        return new Color(color.r * brightness, color.g * brightness, color.b * brightness, color.a);
    }

    // 머티리얼에 저장된 색을 어둡게 해서 이 렌더러에만 덮어쓴다(공유 머티리얼은 그대로).
    public static void DarkenRenderer(Renderer target, params int[] colorIds)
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

            SharedBlock.SetColor(colorId, Darken(material.GetColor(colorId)));
            changed = true;
        }

        if (changed)
        {
            target.SetPropertyBlock(SharedBlock);
        }
    }

    // 파티클의 시작 색(무채색 제외)과 불티 머티리얼 색(_CoreColor, _GlowColor)을 어둡게 한다.
    public static void DarkenParticle(ParticleSystem particle)
    {
        if (particle == null)
            return;

        ParticleSystem.MainModule main = particle.main;
        main.startColor = DarkenStartColor(main.startColor);

        if (particle.TryGetComponent(out ParticleSystemRenderer particleRenderer))
        {
            DarkenRenderer(particleRenderer, ParticleColorIds);
        }
    }

    private static ParticleSystem.MinMaxGradient DarkenStartColor(ParticleSystem.MinMaxGradient source)
    {
        switch (source.mode)
        {
            case ParticleSystemGradientMode.Color:
                return new ParticleSystem.MinMaxGradient(DarkenTheme(source.color));
            case ParticleSystemGradientMode.TwoColors:
                return new ParticleSystem.MinMaxGradient(DarkenTheme(source.colorMin), DarkenTheme(source.colorMax));
            default:
                return source;
        }
    }

    private static Color DarkenTheme(Color color)
    {
        return IsNeutral(color) ? color : Darken(color);
    }

    private static bool IsNeutral(Color color)
    {
        float max = Mathf.Max(color.r, Mathf.Max(color.g, color.b));
        float min = Mathf.Min(color.r, Mathf.Min(color.g, color.b));
        return max - min <= NeutralTolerance;
    }
}
