using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 한 줄짜리 Text의 글자 사이를 벌리고, 실제로 그려지는 글자 모양 기준으로 가운데에 맞춘다
[RequireComponent(typeof(Text))]
public class UI_LetterSpacing : BaseMeshEffect
{
    // 정점 스트림에서 글자 하나를 이루는 정점 수 (삼각형 2개)
    private const int StreamVerticesPerGlyph = 6;

    // 복사본과 원본의 위치 차이가 글자 폭의 이 비율보다 작아야 복사본으로 본다
    private const float MaxCopyOffsetRatio = 0.5f;

    // 복사본과 원본의 위치 차이가 글자마다 같은지 볼 때의 허용 오차 (캔버스 단위의 제곱)
    private const float CopyOffsetToleranceSqr = 0.01f;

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

        int glyphCount = _vertices.Count / StreamVerticesPerGlyph;
        int glyphsPerCopy = GetGlyphsPerCopy(glyphCount);
        ApplySpacing(glyphsPerCopy);
        CenterByGlyphBounds(glyphCount, glyphsPerCopy);

        vertexHelper.Clear();
        vertexHelper.AddUIVertexTriangleStream(_vertices);
    }

    // 글자 번호만큼 오른쪽으로 민다
    private void ApplySpacing(int glyphsPerCopy)
    {
        if (Mathf.Approximately(_spacing, 0f) || glyphsPerCopy <= 1)
            return;

        float centerShift = (glyphsPerCopy - 1) * _spacing / 2f;
        for (int i = 0; i < _vertices.Count; i++)
        {
            int glyph = i / StreamVerticesPerGlyph % glyphsPerCopy;
            UIVertex vertex = _vertices[i];
            vertex.position.x += glyph * _spacing - centerShift;
            _vertices[i] = vertex;
        }
    }

    // 원본 글자(마지막 벌)를 감싸는 상자의 가운데를 이 칸(RectTransform)의 가운데로 옮긴다
    private void CenterByGlyphBounds(int glyphCount, int glyphsPerCopy)
    {
        if (!_centerHorizontally && !_centerVertically)
            return;

        int start = (glyphCount - glyphsPerCopy) * StreamVerticesPerGlyph;
        Vector2 min = _vertices[start].position;
        Vector2 max = min;
        for (int i = start; i < _vertices.Count; i++)
        {
            min = Vector2.Min(min, _vertices[i].position);
            max = Vector2.Max(max, _vertices[i].position);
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

    // 한 벌의 글자 수
    private int GetGlyphsPerCopy(int glyphCount)
    {
        for (int perCopy = 1; perCopy < glyphCount; perCopy++)
        {
            if (glyphCount % perCopy == 0 && IsRepeatedCopy(glyphCount, perCopy))
                return perCopy;
        }

        return glyphCount;
    }

    private bool IsRepeatedCopy(int glyphCount, int perCopy)
    {
        int copyCount = glyphCount / perCopy;
        for (int copy = 0; copy + 1 < copyCount; copy++)
        {
            Vector3 offset = Vector3.zero;
            for (int glyph = 0; glyph < perCopy; glyph++)
            {
                int current = (copy * perCopy + glyph) * StreamVerticesPerGlyph;
                int next = current + perCopy * StreamVerticesPerGlyph;
                if (_vertices[current].uv0 != _vertices[next].uv0)
                    return false;

                Vector3 difference = _vertices[next].position - _vertices[current].position;
                if (glyph == 0)
                {
                    offset = difference;
                    if (offset.magnitude >= GetGlyphWidth(current) * MaxCopyOffsetRatio)
                        return false;
                }
                else if ((difference - offset).sqrMagnitude > CopyOffsetToleranceSqr)
                {
                    return false;
                }
            }
        }

        return true;
    }

    private float GetGlyphWidth(int firstVertex)
    {
        float min = _vertices[firstVertex].position.x;
        float max = min;
        for (int i = firstVertex + 1; i < firstVertex + StreamVerticesPerGlyph; i++)
        {
            min = Mathf.Min(min, _vertices[i].position.x);
            max = Mathf.Max(max, _vertices[i].position.x);
        }

        return max - min;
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
