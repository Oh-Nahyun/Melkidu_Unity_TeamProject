using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// HUD 묶음(엘리트 바 등)이 불타서 사라지는 연출. _progress(0~1)는 애니메이션 클립(처치 클립)이 움직인다.
// 실행 중 자식 Graphic들의 머티리얼을 복제해 이 묶음만 타게 한다. 원본 머티리얼과 다른 HUD는 그대로다.
// 타는 모양은 HUD 셰이더(HUD_Burn.cginc)가 그린다: 오른쪽 끝부터 노이즈를 따라 타 들어가고, 불꽃 테두리가 빛나며 그 앞이 그을린다.
public class UI_BurnAway : MonoBehaviour
{
    private static readonly int BurnProgressId = Shader.PropertyToID("_BurnProgress");
    private static readonly int BurnRectId = Shader.PropertyToID("_BurnRect");
    private static readonly int BurnNoiseId = Shader.PropertyToID("_BurnNoise");
    private static readonly int BurnNoiseScaleId = Shader.PropertyToID("_BurnNoiseScale");
    private static readonly int BurnWidthId = Shader.PropertyToID("_BurnWidth");
    private static readonly int BurnEdgeColorId = Shader.PropertyToID("_BurnEdgeColor");

    [Tooltip("타는 범위. 비우면 이 오브젝트")]
    [SerializeField]
    private RectTransform _burnArea;

    [Tooltip("이 아래 Graphic은 타지 않는다(불꽃 위로 튀는 불티 등)")]
    [SerializeField]
    private Transform _exclude;

    [SerializeField]
    private Texture2D _noise;

    [Tooltip("노이즈 한 칸 크기(화면 픽셀). 작을수록 가장자리가 잘게 찢어진다")]
    [SerializeField]
    private float _noiseScale = 90f;

    [Tooltip("불꽃 테두리 폭(타는 비율 단위)")]
    [Range(0.01f, 0.3f)]
    [SerializeField]
    private float _edgeWidth = 0.07f;

    [SerializeField]
    private Color _edgeColor = new Color(1f, 0.5f, 0.15f);

    [Tooltip("0 = 그대로, 1 = 다 탐. 처치 클립이 움직인다")]
    [Range(0f, 1f)]
    [SerializeField]
    private float _progress;

    private readonly List<Material> _instances = new List<Material>();
    private readonly Vector3[] _corners = new Vector3[4];
    private Canvas _canvas;

    private void Awake()
    {
        _canvas = GetComponentInParent<Canvas>();
        var copies = new Dictionary<Material, Material>();
        foreach (Graphic graphic in GetComponentsInChildren<Graphic>(true))
        {
            if (_exclude != null && graphic.transform.IsChildOf(_exclude))
                continue;

            Material source = graphic.material;
            if (source == null || !source.HasProperty(BurnProgressId))
                continue;

            if (!copies.TryGetValue(source, out Material copy))
            {
                copy = new Material(source) { name = $"{source.name} (Burn)" };
                copy.SetTexture(BurnNoiseId, _noise);
                copy.SetFloat(BurnNoiseScaleId, _noiseScale);
                copy.SetFloat(BurnWidthId, _edgeWidth);
                copy.SetColor(BurnEdgeColorId, _edgeColor);
                copies.Add(source, copy);
                _instances.Add(copy);
            }

            graphic.material = copy;
        }
    }

    private void LateUpdate()
    {
        RectTransform area = _burnArea != null ? _burnArea : (RectTransform)transform;
        Vector4 rect = ScreenRect(area, _canvas, _corners);
        foreach (Material instance in _instances)
        {
            instance.SetFloat(BurnProgressId, _progress);
            instance.SetVector(BurnRectId, rect);
        }
    }

    private void OnDestroy()
    {
        foreach (Material instance in _instances)
            Destroy(instance);

        _instances.Clear();
    }

    // 타는 영역의 화면 픽셀 사각형(x, y, 너비, 높이). HUD_Burn.cginc의 _BurnRect에 넣는다 (웨이브 점 불 UI_WaveFire도 쓴다)
    public static Vector4 ScreenRect(RectTransform area, Canvas canvas, Vector3[] corners)
    {
        area.GetWorldCorners(corners);
        Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        Vector2 min = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
        Vector2 max = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
        return new Vector4(min.x, min.y, max.x - min.x, max.y - min.y);
    }
}
