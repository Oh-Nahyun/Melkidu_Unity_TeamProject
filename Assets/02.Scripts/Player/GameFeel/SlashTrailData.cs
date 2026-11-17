using System;
using UnityEngine;

public enum SlashBlade
{
    Right,
    Left
}

[Serializable]
public struct SlashTrailData
{
    [SerializeField] private string _name;
    [SerializeField] private SlashBlade _blade;
    [SerializeField] private float _emitDuration;
    [SerializeField] private float _lifetime;
    [SerializeField] private float _radius;
    [SerializeField] private float _width;
    [SerializeField] private Vector3 _pivotOffset;

    public SlashBlade Blade => _blade;
    public float EmitDuration => _emitDuration;
    public float Lifetime => _lifetime;
    public float Radius => _radius;
    public float Width => _width;
    public Vector3 PivotOffset => _pivotOffset;

    public SlashTrailData(
        string name,
        SlashBlade blade,
        float emitDuration,
        float lifetime,
        float radius,
        float width,
        Vector3 pivotOffset
    )
    {
        _name = name;
        _blade = blade;
        _emitDuration = emitDuration;
        _lifetime = lifetime;
        _radius = radius;
        _width = width;
        _pivotOffset = pivotOffset;
    }
}
