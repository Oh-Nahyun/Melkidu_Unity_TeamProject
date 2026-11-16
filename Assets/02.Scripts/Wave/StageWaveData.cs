using System;
using System.Collections.Generic;
using UnityEngine;

// 스테이지 하나의 웨이브 구성. BattleZone이 읽어 웨이브를 진행한다.
// 기획 기준: 노션 「잡몹_작업정리_웨이브_수치」. 수치는 초안이라 모두 인스펙터에서 바꿀 수 있게 둔다.
// 잘못된 조합은 OnValidate에서 경고만 하고 값을 고치지 않는다.
[CreateAssetMenu(fileName = "StageWaveData", menuName = "Wave/StageWaveData")]
public class StageWaveData : ScriptableObject
{
    [Header("웨이브")]

    [Tooltip("웨이브 목록. 웨이브 수 = 목록 길이")]
    [SerializeField]
    private List<WaveSettings> _waves = new List<WaveSettings>();

    [Tooltip("웨이브 사이 휴식 시간 (초). 이 동안 아무도 스폰하지 않는다")]
    [SerializeField, Min(0f)]
    private float _restBetweenWaves = 5f;

    [Header("스폰")]

    [Tooltip("등장 연출 시간 (초). 스폰된 적은 소환 모션이 끝난 뒤에도 이 시간 동안 공격하지 않는다")]
    [SerializeField, Min(0f)]
    private float _spawnIntroDuration = 0.5f;

    [Tooltip("어떤 경우에도 넘지 않는 필드 동시 잡몹 수")]
    [SerializeField, Min(1)]
    private int _absoluteFieldCap = 20;

    public IReadOnlyList<WaveSettings> Waves => _waves;
    public int WaveCount => _waves.Count;
    public float RestBetweenWaves => _restBetweenWaves;
    public float SpawnIntroDuration => _spawnIntroDuration;
    public int AbsoluteFieldCap => _absoluteFieldCap;

    private void OnValidate()
    {
        if (_waves.Count == 0)
        {
            Debug.LogWarning($"[{nameof(StageWaveData)}] {name}: 웨이브가 하나도 없습니다.", this);
            return;
        }

        for (int i = 0; i < _waves.Count; i++)
        {
            WaveSettings wave = _waves[i];
            if (wave == null)
                continue;

            string prefix = $"[{nameof(StageWaveData)}] {name} 웨이브 {i + 1}:";

            if (wave.FirstGroupSize > wave.FieldMax || wave.FieldMax > _absoluteFieldCap)
            {
                Debug.LogWarning($"{prefix} firstGroupSize({wave.FirstGroupSize}) <= fieldMax({wave.FieldMax}) <= absoluteFieldCap({_absoluteFieldCap}) 이어야 합니다.", this);
            }

            if (wave.RefillThreshold >= wave.FieldMax)
            {
                Debug.LogWarning($"{prefix} refillThreshold({wave.RefillThreshold})는 fieldMax({wave.FieldMax})보다 작아야 합니다.", this);
            }

            Vector2Int batch = wave.RefillBatch;
            if (batch.x < 1 || batch.x > batch.y)
            {
                Debug.LogWarning($"{prefix} refillBatch({batch.x}~{batch.y})는 1 이상이고 최소 <= 최대여야 합니다.", this);
            }

            if (wave.FirstGroupSize > wave.TotalMobs)
            {
                Debug.LogWarning($"{prefix} firstGroupSize({wave.FirstGroupSize})는 totalMobs({wave.TotalMobs}) 이하여야 합니다.", this);
            }
        }
    }
}

// 웨이브 하나의 스폰 규칙.
[Serializable]
public class WaveSettings
{
    [Tooltip("이 웨이브에서 내보낼 잡몹 총수 (첫 무리 + 보충)")]
    [SerializeField, Min(1)]
    private int _totalMobs = 14;

    [Tooltip("웨이브 시작 때 한 번에 내보내는 첫 무리 수")]
    [SerializeField, Min(1)]
    private int _firstGroupSize = 10;

    [Tooltip("필드에 동시에 있을 수 있는 잡몹 수")]
    [SerializeField, Min(1)]
    private int _fieldMax = 10;

    [Tooltip("필드 잡몹 수가 이 값 이하로 줄면 보충한다")]
    [SerializeField, Min(0)]
    private int _refillThreshold = 5;

    [Tooltip("한 번 보충할 때 내보내는 수의 범위 (최소~최대, 그 사이에서 무작위)")]
    [SerializeField]
    private Vector2Int _refillBatch = new Vector2Int(4, 5);

    [Tooltip("한 묶음을 나눠 내보낼 스폰 지점 수. 플레이어에게서 먼 지점부터 고른다")]
    [SerializeField, Range(1, 2)]
    private int _spawnPointsPerBatch = 2;

    [Tooltip("마무리 엘리트 설정")]
    [SerializeField]
    private EliteSpawn _elite = new EliteSpawn();

    public int TotalMobs => _totalMobs;
    public int FirstGroupSize => _firstGroupSize;
    public int FieldMax => _fieldMax;
    public int RefillThreshold => _refillThreshold;
    public Vector2Int RefillBatch => _refillBatch;
    public int SpawnPointsPerBatch => _spawnPointsPerBatch;
    public EliteSpawn Elite => _elite;
}

// 웨이브 마무리로 나오는 엘리트 설정. 웨이브당 한 번만 나온다.
[Serializable]
public class EliteSpawn
{
    [Tooltip("이 웨이브에 엘리트를 내보낼지")]
    [SerializeField]
    private bool _enabled;

    [Tooltip("내보낼 엘리트 프리팹")]
    [SerializeField]
    private GameObject _elitePrefab;

    [Tooltip("보충분이 바닥난 뒤 필드 잡몹이 이 수 이하가 되면 엘리트가 나온다")]
    [SerializeField, Min(0)]
    private int _remainingMobsToTrigger = 2;

    public bool Enabled => _enabled;
    public GameObject ElitePrefab => _elitePrefab;
    public int RemainingMobsToTrigger => _remainingMobsToTrigger;
}
