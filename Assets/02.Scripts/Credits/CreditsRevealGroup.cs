using UnityEngine;
using UnityEngine.UI;

// 크레딧에서 함께 드러나고 사라지는 그림 · 글자 묶음.
// 묶음 안의 Graphic에 드러나는 셰이더(HUD/Ending Reveal) 머티리얼 복제본을 끼우고, 드러난 정도(_Reveal)를 넣는다.
// 원본 머티리얼 에셋은 바뀌지 않는다. 다 쓰면 Release로 복제본을 지운다.
public class CreditsRevealGroup
{
    private static readonly int RevealId = Shader.PropertyToID("_Reveal");

    private readonly Material _material;

    public CreditsRevealGroup(Transform root, Material source)
    {
        if (root == null || source == null)
            return;

        _material = new Material(source);
        foreach (Graphic graphic in root.GetComponentsInChildren<Graphic>(true))
            graphic.material = _material;
    }

    // 0이면 보이지 않고, 1이면 다 드러난다
    public void SetReveal(float value)
    {
        if (_material != null)
            _material.SetFloat(RevealId, value);
    }

    public void Release()
    {
        if (_material != null)
            Object.Destroy(_material);
    }
}
