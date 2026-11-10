using System;
using System.Collections.Generic;
using UnityEngine;

// 부서지는 소품 하나를 미리 잘라 둔 조각 모음. 에디터의 "소품 부서짐 설정" 창이 프리팹마다 만든다.
// 조각 위치는 소품 루트 기준 로컬 좌표다.
public class BreakChunkSet : ScriptableObject
{
    [Serializable]
    public class Chunk
    {
        public Mesh Mesh;
        public Material[] Materials;
        public Vector3 LocalPosition;
    }

    [SerializeField] private List<Chunk> _chunks = new List<Chunk>();

    public IReadOnlyList<Chunk> Chunks => _chunks;

    public void SetChunks(List<Chunk> chunks)
    {
        _chunks = chunks;
    }
}
