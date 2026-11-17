using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 한 줄짜리 Text의 글자 사이를 벌린다. 기본 Text에는 자간 설정이 없어서 글자 사각형을 옆으로 밀어 만든다.
// 가운데 정렬 기준으로, 벌어진 만큼 전체를 반대로 밀어 가운데를 유지한다. 여러 줄 글에는 쓰지 않는다.
[RequireComponent(typeof(Text))]
public class UI_LetterSpacing : BaseMeshEffect
{
    // 정점 스트림에서 글자 하나를 이루는 정점 수 (삼각형 2개)
    private const int StreamVerticesPerGlyph = 6;

    // 글자 사이에 더할 간격 (캔버스 단위)
    [SerializeField]
    private float _spacing = 24f;

    private readonly List<UIVertex> _vertices = new List<UIVertex>();

    public override void ModifyMesh(VertexHelper vertexHelper)
    {
        if (!IsActive() || Mathf.Approximately(_spacing, 0f))
            return;

        _vertices.Clear();
        vertexHelper.GetUIVertexStream(_vertices);

        int glyphCount = _vertices.Count / StreamVerticesPerGlyph;
        if (glyphCount <= 1)
            return;

        // 가장 오른쪽 글자가 밀린 거리의 절반만큼 되돌려 가운데를 맞춘다
        float centerShift = (glyphCount - 1) * _spacing / 2f;
        for (int i = 0; i < _vertices.Count; i++)
        {
            int glyph = i / StreamVerticesPerGlyph;
            UIVertex vertex = _vertices[i];
            vertex.position.x += glyph * _spacing - centerShift;
            _vertices[i] = vertex;
        }

        vertexHelper.Clear();
        vertexHelper.AddUIVertexTriangleStream(_vertices);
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
