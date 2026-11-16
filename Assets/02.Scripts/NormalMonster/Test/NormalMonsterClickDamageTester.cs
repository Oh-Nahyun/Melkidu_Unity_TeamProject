using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

// 테스트 전용: 마우스 왼쪽 클릭 레이캐스트로 몬스터에게 피해를 주고, 입은 피해와 현재 체력을 로그로 남긴다.
// 씬의 빈 오브젝트에 붙여 쓴다. 테스트가 끝나면 Test 폴더째 삭제하면 된다.
public class NormalMonsterClickDamageTester : MonoBehaviour
{
    [SerializeField, Min(0f)] private float _damage = 10f;
    [SerializeField, Min(0f)] private float _maxDistance = 100f;

    // 비워 두면 Camera.main을 쓴다.
    [SerializeField] private Camera _camera;

    private void Start()
    {
        if (_camera == null)
        {
            _camera = Camera.main;
        }

        AddTestColliders();
    }

    private void Update()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null || !mouse.leftButton.wasPressedThisFrame)
        {
            return;
        }

        // 1. 마우스 위치로 레이캐스트한다.
        Ray ray = _camera.ScreenPointToRay(mouse.position.ReadValue());
        if (!Physics.Raycast(ray, out RaycastHit hit, _maxDistance))
        {
            return;
        }

        NormalMonster monster = hit.collider.GetComponentInParent<NormalMonster>();
        IDamageable damageable = hit.collider.GetComponentInParent<IDamageable>();
        if (monster == null || damageable == null)
        {
            return;
        }

        // 2. 피해를 주고, 실제로 줄어든 체력을 입은 피해로 기록한다.
        float healthBefore = monster.Health;
        damageable.TakeDamage(new DamageInfo(_damage, hit.point, ray.direction, false));
        float damageTaken = healthBefore - monster.Health;

        Debug.Log($"[테스트] {monster.name} 입은 피해: {damageTaken} / 현재 체력: {monster.Health}", monster);
    }

    // 몬스터 프리팹에 아직 Collider가 없어서, 테스트 중에만 임시 CapsuleCollider를 붙인다.
    // 씬 시작 시점에 있는 몬스터만 대상이다. 이미 Collider가 있으면 건드리지 않는다.
    private void AddTestColliders()
    {
        NormalMonster[] monsters = FindObjectsByType<NormalMonster>(FindObjectsSortMode.None);
        foreach (NormalMonster monster in monsters)
        {
            if (monster.GetComponentInChildren<Collider>() != null)
            {
                continue;
            }

            Renderer[] renderers = monster.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                continue;
            }

            Bounds bounds = renderers[0].bounds;
            foreach (Renderer meshRenderer in renderers)
            {
                bounds.Encapsulate(meshRenderer.bounds);
            }

            // 높이는 메시 크기에 맞추고, 반지름은 NavMeshAgent(프리팹 0.8)와 같게 해 몸통 축에 세운다.
            // 메시 폭(팔·꼬리 포함)으로 잡으면 공격 거리보다 커져서, 다가온 몬스터가 플레이어를 계속 밀어낸다.
            Transform root = monster.transform;
            float centerHeight = root.InverseTransformPoint(bounds.center).y;
            CapsuleCollider capsule = monster.gameObject.AddComponent<CapsuleCollider>();
            capsule.center = new Vector3(0f, centerHeight, 0f);
            capsule.height = bounds.size.y / root.lossyScale.y;
            capsule.radius = monster.GetComponent<NavMeshAgent>().radius;
        }
    }
}
