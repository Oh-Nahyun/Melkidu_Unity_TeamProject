using UnityEditorInternal;
using UnityEngine;
using UnityEngine.UI;

// 누적 데미지 숫자(UI_DamageCounter)의 글자 꾸밈. 엘리트 · 보스 바(HudPrefabBuilder)와 잡몹 바(EnemyBarSetup)가 함께 쓴다.
// 어두운 1px 테두리(Outline)로 어떤 배경에서도 또렷하게 읽히게 하고, 아래에 옅은 그림자(Shadow)를 남겨 살짝 떠 보이게 한다.
// 테두리가 그림자보다 먼저 적용되도록 컴포넌트 순서를 맞춘다(그림자가 테두리 친 글자 전체를 따라간다).
// 이미 있는 테두리 · 그림자는 새로 만들지 않고 값만 맞춘다.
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
