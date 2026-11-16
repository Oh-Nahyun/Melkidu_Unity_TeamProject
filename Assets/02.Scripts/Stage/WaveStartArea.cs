using System;
using UnityEngine;

// 플레이어가 이 영역에 닿으면 구역의 결계를 닫고 웨이브 시작을 알린다.
// 구역 입구가 아니라 구역 안 싸울 자리(광장 등)에 둔다. 같은 구역의 StageZone은 "들어오면 출입구 닫기"를 끈다.
// 콜라이더는 Is Trigger로, 오브젝트는 Trigger 레이어(플레이어와만 충돌)로 둔다.
[RequireComponent(typeof(Collider))]
[RequireComponent(typeof(Rigidbody))]
public class WaveStartArea : MonoBehaviour
{
    // 웨이브가 시작되면 출입구를 닫을 구역
    [SerializeField] private StageZone _zone;

    // 이 구역의 잡몹 등장 지점. 웨이브 스포너가 이벤트로 받은 영역에서 꺼내 쓴다
    [SerializeField] private MonsterSpawnPoints _spawnPoints;

    [Header("씬 뷰 표시")]
    [SerializeField] private Color _gizmoColor = new Color(0.2f, 1f, 0.5f, 0.25f);

    private Collider _collider;
    private bool _hasStarted;

    public StageZone Zone => _zone;
    public MonsterSpawnPoints SpawnPoints => _spawnPoints;
    public bool HasStarted => _hasStarted;

    // 웨이브를 시작할 때 한 번 보낸다. 웨이브 스포너가 구독한다
    public event Action<WaveStartArea> WaveStartRequested;

    private void Reset()
    {
        gameObject.layer = Layers.Trigger;
        SetupComponents();
    }

    private void Awake()
    {
        SetupComponents();
    }

    // 구역을 처음부터 다시 할 때(실패 후 재시작) 다시 닿으면 웨이브가 시작되게 되돌린다
    public void ResetArea()
    {
        _hasStarted = false;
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
