using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 한 줄짜리 Text의 글자 사이를 벌리고, 실제로 그려지는 글자 모양 기준으로 가운데에 맞춘다. 여러 줄 글에는 쓰지 않는다.
// - 기본 Text에는 자간 설정이 없어서 글자 사각형을 옆으로 밀어 자간을 만든다
// - 가운데 맞추기: 글꼴마다 위아래 여백(줄 높이)이 달라 한글 · 영어가 위나 아래로 치우쳐 보이고,
//   끝의 마침표 · 공백 때문에 옆으로도 치우쳐 보인다. 켜 두면 모든 글자를 감싸는 상자를 구해 그 가운데를 칸의 가운데로 옮긴다
//   (기본은 꺼짐. 왼쪽 정렬 글에는 켜지 않는다)
[RequireComponent(typeof(Text))]
public class UI_LetterSpacing : BaseMeshEffect
{
    // 정점 스트림에서 글자 하나를 이루는 정점 수 (삼각형 2개)
    private const int StreamVerticesPerGlyph = 6;

    // 글자 사이에 더할 간격 (캔버스 단위)
    [SerializeField]
    private float _spacing = 24f;

    [Tooltip("글자 모양 기준으로 가로 가운데에 맞춘다")]
    [SerializeField]
    private bool _centerHorizontally;

    [Tooltip("글자 모양 기준으로 세로 가운데에 맞춘다 (글꼴마다 다른 위아래 여백을 없앤다)")]
    [SerializeField]
    private bool _centerVertically;

    private readonly List<UIVertex> _vertices = new List<UIVertex>();

    public override void ModifyMesh(VertexHelper vertexHelper)
    {
        if (!IsActive())
            return;

        _vertices.Clear();
        vertexHelper.GetUIVertexStream(_vertices);
        if (_vertices.Count == 0)
            return;

        ApplySpacing();
        CenterByGlyphBounds();

        vertexHelper.Clear();
        vertexHelper.AddUIVertexTriangleStream(_vertices);
    }

    // 글자 번호만큼 오른쪽으로 민다 (공백은 정점이 없어 글자로 세지 않는다).
    // 가장 오른쪽 글자가 밀린 거리의 절반만큼 되돌려 가운데 정렬 글의 가운데를 유지한다
    private void ApplySpacing()
    {
        int glyphCount = _vertices.Count / StreamVerticesPerGlyph;
        if (Mathf.Approximately(_spacing, 0f) || glyphCount <= 1)
            return;

        float centerShift = (glyphCount - 1) * _spacing / 2f;
        for (int i = 0; i < _vertices.Count; i++)
        {
            int glyph = i / StreamVerticesPerGlyph;
            UIVertex vertex = _vertices[i];
            vertex.position.x += glyph * _spacing - centerShift;
            _vertices[i] = vertex;
        }
    }

    // 모든 글자를 감싸는 상자의 가운데를 이 칸(RectTransform)의 가운데로 옮긴다
    private void CenterByGlyphBounds()
    {
        if (!_centerHorizontally && !_centerVertically)
            return;

        Vector2 min = _vertices[0].position;
        Vector2 max = min;
        foreach (UIVertex vertex in _vertices)
        {
            min = Vector2.Min(min, vertex.position);
            max = Vector2.Max(max, vertex.position);
        }

        Vector2 target = ((RectTransform)transform).rect.center;
        Vector2 offset = target - (min + max) / 2f;
        if (!_centerHorizontally)
            offset.x = 0f;

        if (!_centerVertically)
            offset.y = 0f;

        for (int i = 0; i < _vertices.Count; i++)
        {
            UIVertex vertex = _vertices[i];
            vertex.position += (Vector3)offset;
            _vertices[i] = vertex;
        }
    }

#if UNITY_EDITOR
    protected override void OnValidate()
    {
        base.OnValidate();
        if (graphic != null)
            graphic.SetVerticesDirty();
    }
#endif
}
