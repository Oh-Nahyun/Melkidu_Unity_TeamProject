using System;
using UnityEngine;

public enum SlashBlade
{
    Right,
    Left
}

public enum SlashShape
{
    FollowBlade,
    FixedArc
}

[Serializable]
public struct SlashTrailData
{
    [SerializeField] private string _name;
    [SerializeField] private SlashShape _shape;
    [SerializeField] private SlashBlade _blade;
    [SerializeField] private float _emitDuration;
    [SerializeField] private float _lifetime;
    [SerializeField] private float _radius;
    [SerializeField] private float _width;
    [SerializeField] private Vector3 _pivotOffset;

    [Header("고정 호")]
    [SerializeField] private float _startAngle;
    [SerializeField] private float _endAngle;
    [SerializeField] private float _tilt;
    [SerializeField] private float _pitch;

    public SlashShape Shape => _shape;
    public SlashBlade Blade => _blade;
    public float EmitDuration => _emitDuration;
    public float Lifetime => _lifetime;
    public float Radius => _radius;
    public float Width => _width;
    public Vector3 PivotOffset => _pivotOffset;
    public float StartAngle => _startAngle;
    public float EndAngle => _endAngle;
    public float Tilt => _tilt;
    public float Pitch => _pitch;

    public SlashTrailData(
        string name,
        SlashShape shape,
        SlashBlade blade,
        float emitDuration,
        float lifetime,
        float radius,
        float width,
        Vector3 pivotOffset,
        float startAngle,
        float endAngle,
        float tilt,
        float pitch
    )
    {
        _name = name;
        _shape = shape;
        _blade = blade;
        _emitDuration = emitDuration;
        _lifetime = lifetime;
        _radius = radius;
        _width = width;
        _pivotOffset = pivotOffset;
        _startAngle = startAngle;
        _endAngle = endAngle;
        _tilt = tilt;
        _pitch = pitch;
    }

    public static SlashTrailData FollowBlade(
        string name,
        SlashBlade blade,
        float emitDuration,
        float lifetime,
        float radius,
        float width,
        Vector3 pivotOffset
    )
    {
        return new SlashTrailData(name, SlashShape.FollowBlade, blade, emitDuration, lifetime, radius, width, pivotOffset, 0f, 0f, 0f, 0f);
    }

    public static SlashTrailData FixedArc(
        string name,
        float emitDuration,
        float lifetime,
        float radius,
        float width,
        Vector3 pivotOffset,
        float startAngle,
        float endAngle,
        float tilt,
        float pitch
    )
    {
        return new SlashTrailData(name, SlashShape.FixedArc, SlashBlade.Right, emitDuration, lifetime, radius, width, pivotOffset, startAngle, endAngle, tilt, pitch);
    }
}
