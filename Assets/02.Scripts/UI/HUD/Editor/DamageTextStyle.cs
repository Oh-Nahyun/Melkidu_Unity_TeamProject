using UnityEditorInternal;
using UnityEngine;
using UnityEngine.UI;

// 누적 데미지 숫자(UI_DamageCounter)의 글자 꾸밈
public static class DamageTextStyle
{
    private static readonly Color OutlineColor = new Color(0.02f, 0.016f, 0.016f, 0.9f);
    private static readonly Vector2 OutlineDistance = new Vector2(1f, 1f);
    private static readonly Color ShadowColor = new Color(0.02f, 0.016f, 0.016f, 0.45f);
    private static readonly Vector2 ShadowDistance = new Vector2(1.5f, -1.5f);

    public static void Apply(Text text)
    {
        if (text == null)
            return;

        GameObject gameObject = text.gameObject;
        Outline outline = gameObject.GetComponent<Outline>();
        if (outline == null)
            outline = gameObject.AddComponent<Outline>();

        outline.effectColor = OutlineColor;
        outline.effectDistance = OutlineDistance;
        outline.useGraphicAlpha = true;

        Shadow shadow = FindPlainShadow(gameObject);
        if (shadow == null)
            shadow = gameObject.AddComponent<Shadow>();

        shadow.effectColor = ShadowColor;
        shadow.effectDistance = ShadowDistance;
        shadow.useGraphicAlpha = true;

        // 테두리를 그림자 위(먼저 적용)로 올린다
        while (IndexOf(gameObject, outline) > IndexOf(gameObject, shadow))
        {
            if (!ComponentUtility.MoveComponentUp(outline))
                break;
        }
    }

    // Outline도 Shadow를 물려받으므로 정확히 Shadow인 것만 찾는다
    private static Shadow FindPlainShadow(GameObject gameObject)
    {
        foreach (Shadow shadow in gameObject.GetComponents<Shadow>())
        {
            if (shadow.GetType() == typeof(Shadow))
                return shadow;
        }

        return null;
    }

    private static int IndexOf(GameObject gameObject, Component component)
    {
        Component[] components = gameObject.GetComponents<Component>();
        return System.Array.IndexOf(components, component);
    }
}
