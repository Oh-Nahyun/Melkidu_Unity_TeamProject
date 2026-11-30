using System;
using UnityEngine;

// 플레이어가 이 영역에 닿으면 구역의 결계를 닫고 웨이브 시작을 알린다.
[RequireComponent(typeof(Collider))]
[RequireComponent(typeof(Rigidbody))]
public class WaveStartArea : MonoBehaviour
{
    // 웨이브가 시작되면 출입구를 닫고, 끝나면 여는 구역
    [SerializeField] private StageZone _zone;

    [Header("씬 뷰 표시")]
    [SerializeField] private Color _gizmoColor = new Color(0.2f, 1f, 0.5f, 0.25f);

    private Collider _collider;
    private BattleZone _battleZone;
    private bool _hasStarted;

    public StageZone Zone => _zone;
    public bool HasStarted => _hasStarted;

    // 웨이브를 시작할 때 한 번 보낸다
    public event Action<WaveStartArea> WaveStartRequested;

    // 구역의 모든 웨이브가 끝났을 때 보낸다
    public event Action<WaveStartArea> ZoneCleared;

    private void Reset()
    {
        gameObject.layer = Layers.Trigger;
        SetupComponents();
    }

    // 보스 시작 영역처럼 웨이브가 없는 영역에는 BattleZone이 없다
    private void Awake()
    {
        SetupComponents();
        _battleZone = GetComponent<BattleZone>();
    }

    private void OnEnable()
    {
        if (_battleZone != null)
            _battleZone.OnZoneCleared += HandleZoneCleared;
    }

    private void OnDisable()
    {
        if (_battleZone != null)
            _battleZone.OnZoneCleared -= HandleZoneCleared;
    }

    // 구역을 처음부터 다시 할 때(실패 후 재시작) 다시 닿으면 웨이브가 시작되게 되돌린다.
    public void ResetArea()
    {
        _hasStarted = false;
        if (_battleZone != null)
            _battleZone.ResetZone();
    }

    // 이어하기: 저장에서 이미 정화한 구역
    public void RestoreCleared()
    {
        _hasStarted = true;
        if (_collider != null)
            _collider.enabled = false;

        if (_battleZone != null)
            _battleZone.enabled = false;

        if (_zone != null)
        {
            _zone.MarkCleared();
            _zone.OpenGates();
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.gameObject.layer != Layers.Player || _hasStarted)
            return;

        _hasStarted = true;
        if (_zone != null)
            _zone.CloseGates();

        WaveStartRequested?.Invoke(this);
    }

    private void HandleZoneCleared()
    {
        if (_zone != null)
        {
            _zone.MarkCleared();
            _zone.OpenGates();
        }

        ZoneCleared?.Invoke(this);
    }

    // 트리거 이벤트를 받으려면 리지드바디가 필요하다
    private void SetupComponents()
    {
        Rigidbody body = GetComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;

        _collider = GetComponent<Collider>();
        _collider.isTrigger = true;
    }

    private void OnDrawGizmos()
    {
        Collider area = _collider != null ? _collider : GetComponent<Collider>();
        if (area == null)
            return;

        Gizmos.color = _gizmoColor;
        Gizmos.DrawCube(area.bounds.center, area.bounds.size);
    }
}
