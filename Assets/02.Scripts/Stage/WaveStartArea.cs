using System;
using UnityEngine;

// 플레이어가 이 영역에 닿으면 구역의 결계를 닫고 웨이브 시작을 알린다.
// 구역 입구가 아니라 구역 안 싸울 자리(광장 등)에 둔다. 같은 구역의 StageZone은 "들어오면 출입구 닫기"를 끈다.
// 콜라이더는 Is Trigger로, 오브젝트는 Trigger 레이어(플레이어와만 충돌)로 둔다.
// 웨이브 진행은 같은 오브젝트의 BattleZone(잡몹 담당)이 한다. BattleZone은 StageZone을 비워 두면 이 콜라이더로 시작한다.
// BattleZone이 모든 웨이브를 끝내면 이 영역이 구역 출입구를 다시 연다.
// 이어하기로 이미 정화한 구역이면 StageProgress가 RestoreCleared로 영역을 꺼 둔다.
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
    // 필드에 남은 잡몹은 BattleZone이 풀로 돌려보낸다
    public void ResetArea()
    {
        _hasStarted = false;
        if (_battleZone != null)
            _battleZone.ResetZone();
    }

    // 이어하기: 저장에서 이미 정화한 구역. 다시 닿아도 웨이브가 시작되지 않게 영역(콜라이더)과 웨이브 진행(BattleZone)을 끄고 출입구를 연다.
    // 이벤트(WaveStartRequested · ZoneCleared)는 보내지 않는다 (정화 연출 · 보상 · 빛무리가 다시 나오지 않게)
    public void RestoreCleared()
    {
        _hasStarted = true;
        if (_collider != null)
            _collider.enabled = false;

        if (_battleZone != null)
            _battleZone.enabled = false;

        if (_zone != null)
            _zone.OpenGates();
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
            _zone.OpenGates();

        ZoneCleared?.Invoke(this);
    }

    // 트리거 이벤트를 받으려면 리지드바디가 필요하다. 움직이지 않도록 키네마틱으로 둔다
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
