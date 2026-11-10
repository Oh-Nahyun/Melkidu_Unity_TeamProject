using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

// 임시 플레이어 공격 / 패링 (테스트용).
// 실제 플레이어 전투 스크립트가 나오면 삭제한다.
public class PlayerAttackTest : MonoBehaviour
{
    [Header("공격")]
    [SerializeField] private float _damage = 30f;
    [Tooltip("정면으로 띄우는 판정 중심 거리")]
    [SerializeField] private float _hitDistance = 1.6f;
    [SerializeField] private float _hitRadius = 1.2f;
    [SerializeField] private float _hitHeight = 1f;
    [SerializeField] private float _attackCooldown = 0.35f;

    [Header("패링")]
    [SerializeField] private float _parryRadius = 3.5f;

    [Tooltip("자동 패링을 플레이 중에 켜고 끄는 키")]
    [SerializeField] private Key _autoParryToggleKey = Key.F;

    private static readonly int EnemyMask = 1 << Layers.Enemy;

    private Transform _cameraTransform;
    private float _nextAttackTime;

    // 테스트 편의용. 엘리트의 패링 판정 창이 열리는 순간 자동으로 패링한다.
    // 시작은 OFF 이고 플레이 중 _autoParryToggleKey 로 켜고 끈다.
    private bool _autoParry;

    // HUD 가 자동 패링 상태를 읽어간다.
    public bool IsAutoParryEnabled => _autoParry;

    private void Awake()
    {
        if (Camera.main != null)
        {
            _cameraTransform = Camera.main.transform;
        }
    }

    private void Update()
    {
        ToggleAutoParryByKey();

        if (_autoParry)
        {
            TryParry(false);
        }

        Mouse mouse = Mouse.current;
        if (mouse == null)
        {
            return;
        }

        if (mouse.leftButton.wasPressedThisFrame)
        {
            TryAttack();
        }

        if (mouse.rightButton.wasPressedThisFrame)
        {
            TryParry(true);
        }
    }

    // 테스트 편의용. 자동 패링을 플레이 중에 켜고 끈다.
    private void ToggleAutoParryByKey()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || _autoParryToggleKey == Key.None)
        {
            return;
        }

        KeyControl toggleKey = keyboard[_autoParryToggleKey];
        if (toggleKey == null || !toggleKey.wasPressedThisFrame)
        {
            return;
        }

        _autoParry = !_autoParry;
        Debug.Log($"[PlayerAttackTest] 자동 패링 {(_autoParry ? "ON" : "OFF")}");
    }

    private void TryAttack()
    {
        if (Time.time < _nextAttackTime)
        {
            return;
        }

        _nextAttackTime = Time.time + _attackCooldown;

        Vector3 direction = GetAimDirection();
        Vector3 center = transform.position + Vector3.up * _hitHeight + direction * _hitDistance;

        Collider[] hits = Physics.OverlapSphere(center, _hitRadius, EnemyMask, QueryTriggerInteraction.Ignore);

        bool hitAny = false;

        foreach (Collider hit in hits)
        {
            IDamageable damageable = hit.GetComponentInParent<IDamageable>();
            if (damageable == null)
            {
                continue;
            }

            damageable.TakeDamage(new DamageInfo(_damage, hit.bounds.center, direction, false));

            hitAny = true;
        }

        if (!hitAny)
        {
            Debug.Log("[PlayerAttackTest] 빗나감 (사거리 확인)");
        }
    }

    private bool TryParry(bool logFailure)
    {
        Vector3 center = transform.position + Vector3.up * _hitHeight;

        Collider[] hits = Physics.OverlapSphere(center, _parryRadius, EnemyMask, QueryTriggerInteraction.Ignore);

        foreach (Collider hit in hits)
        {
            IParryable parryable = hit.GetComponentInParent<IParryable>();
            if (parryable == null || !parryable.IsParryableAttackActive)
            {
                continue;
            }

            ParryResult result = parryable.OnParried(new ParryContext(gameObject, hit.bounds.center, false));

            Debug.Log($"[PlayerAttackTest] 패링 성공 → {result}");
            return true;
        }

        if (logFailure)
        {
            Debug.Log("[PlayerAttackTest] 패링 실패 (판정 창이 아님)");
        }

        return false;
    }

    // 서 있는 방향이 아니라 "보고 있는 방향"으로 공격한다.
    private Vector3 GetAimDirection()
    {
        if (_cameraTransform != null)
        {
            var forward = Vector3.ProjectOnPlane(_cameraTransform.forward, Vector3.up);
            if (forward.sqrMagnitude > 0.0001f)
            {
                return forward.normalized;
            }
        }

        var fallback = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        return fallback.sqrMagnitude > 0.0001f ? fallback.normalized : Vector3.forward;
    }
}
