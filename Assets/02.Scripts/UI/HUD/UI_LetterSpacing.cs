using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 한 줄짜리 Text의 글자 사이를 벌리고, 실제로 그려지는 글자 모양 기준으로 가운데에 맞춘다. 여러 줄 글에는 쓰지 않는다.
// - 기본 Text에는 자간 설정이 없어서 글자 사각형을 옆으로 밀어 자간을 만든다
// - 가운데 맞추기: 글꼴마다 위아래 여백(줄 높이)이 달라 한글 · 영어가 위나 아래로 치우쳐 보이고,
//   끝의 마침표 · 공백 때문에 옆으로도 치우쳐 보인다. 켜 두면 모든 글자를 감싸는 상자를 구해 그 가운데를 칸의 가운데로 옮긴다
//   (기본은 꺼짐. 왼쪽 정렬 글에는 켜지 않는다)
// - 그림자(Shadow) · 테두리(Outline)가 이 컴포넌트보다 위에 있으면 정점에 같은 글자열이 여러 벌(복사본들 + 원본) 들어온다.
//   벌마다 따로 세어 같은 글자는 같은 거리만큼 민다 (한 벌로 세면 원본은 오른쪽, 그림자는 왼쪽으로 밀려 가운데가 어긋난다)
[RequireComponent(typeof(Text))]
public class UI_LetterSpacing : BaseMeshEffect
{
    // 정점 스트림에서 글자 하나를 이루는 정점 수 (삼각형 2개)
    private const int StreamVerticesPerGlyph = 6;

    // 복사본과 원본의 위치 차이가 글자 폭의 이 비율보다 작아야 복사본으로 본다 (같은 글자가 이어진 글과 구분)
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

    // 글자 번호만큼 오른쪽으로 민다 (공백은 정점이 없어 글자로 세지 않는다).
    // 가장 오른쪽 글자가 밀린 거리의 절반만큼 되돌려 가운데 정렬 글의 가운데를 유지한다.
    // 글자 번호는 벌마다 처음부터 센다 (그림자 · 테두리 복사본도 원본과 같은 거리만큼 민다)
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

    // 한 벌의 글자 수. 그림자 · 테두리는 앞에 복사본을 두고 원본을 맨 뒤에 둔다.
    // 벌을 나눴을 때 이웃한 벌의 같은 자리 글자가 같은 모양(UV)이고, 위치 차이가 모든 글자에서 같고 글자 폭보다 충분히 작으면 복사본이다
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
