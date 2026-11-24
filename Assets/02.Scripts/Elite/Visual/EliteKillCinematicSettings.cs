using System;
using UnityEngine;

// 처치 화면 연출(섬광·레터박스·파동·시간 복귀 흔들림) 설정. 시간은 모두 실제 시간(초)이다.
[Serializable]
public class EliteKillCinematicSettings
{
    [Header("섬광")]
    public Color FlashColor = new Color(1f, 0.95f, 0.85f, 0.9f);

    [Min(0.01f)] public float FlashDuration = 0.18f;

    [Header("레터박스")]
    [Tooltip("위·아래 띠 하나의 높이 (화면 높이 비율)")]
    [Range(0f, 0.5f)] public float LetterboxRatio = 0.1f;

    [Min(0.01f)] public float LetterboxInDuration = 0.1f;

    [Tooltip("이 시각부터 띠가 걷히기 시작한다")]
    [Min(0f)] public float LetterboxHoldUntil = 2.9f;

    [Min(0.01f)] public float LetterboxOutDuration = 0.5f;

    [Header("파동")]
    public EliteRoarShockwave ShockwavePrefab;

    [Min(0)] public int ShockwaveCount = 2;

    [Min(0f)] public float ShockwaveInterval = 0.08f;

    [Tooltip("파동 크기 배율. 엘리트 크기 배율이 한 번 더 곱해진다")]
    [Min(0f)] public float ShockwaveScale = 2.5f;

    [Header("시간 복귀")]
    [Tooltip("슬로모션이 풀리는 순간 다시 흔들어 시간이 돌아온 느낌을 낸다. 비우면 흔들지 않는다")]
    public CameraShakePreset ReleaseShake;

    [Min(0f)] public float ReleaseShakeStrength = 1f;

    [Tooltip("다시 흔드는 시각")]
    [Min(0f)] public float ReleaseTime = 3f;

    public float TotalDuration => Mathf.Max(LetterboxHoldUntil + LetterboxOutDuration, ReleaseTime);
}
