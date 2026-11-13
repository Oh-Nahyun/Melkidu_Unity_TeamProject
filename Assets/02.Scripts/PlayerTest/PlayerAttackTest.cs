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

    [Tooltip("패링 입력을 기억하는 시간(초). 예고를 보고 미리 눌러도 판정 창에서 성공한다.")]
    [SerializeField] private float _parryBuffer = 0.25f;

    [Tooltip("모든 강 공격(빨간 예고)에도 패링 버퍼를 적용할지. 끄면 강 공격은 판정 창이 열린 뒤에 누른 패링만 성공한다.")]
    [SerializeField] private bool _bufferHeavyAttacks;

    [Tooltip("자동 패링을 플레이 중에 켜고 끄는 키")]
    [SerializeField] private Key _autoParryToggleKey = Key.F;

    private static readonly int EnemyMask = 1 << Layers.Enemy;

    private Transform _cameraTransform;
    private PlayerScreenFlashTest _screenFlash;
    private float _nextAttackTime;

    private bool _parryBuffered;
    private float _parryRequestTime;

    // 테스트 편의용. 엘리트의 패링 판정 창이 열리는 순간 자동으로 패링한다.
    // 시작은 OFF 이고 플레이 중 _autoParryToggleKey 로 켜고 끈다.
    private bool _autoParry;

    // HUD 가 자동 패링 상태를 읽어간다.
    public bool IsAutoParryEnabled => _autoParry;

    private void Awake()
    {
        _screenFlash = GetComponent<PlayerScreenFlashTest>();

        if (Camera.main != null)
        {
            _cameraTransform = Camera.main.transform;
        }
    }

    private void Update()
    {
        ToggleAutoParryByKey();

        if (_autoParry && TryParry(false))
        {
            _parryBuffered = false;
        }

        Mouse mouse = Mouse.current;
        if (mouse != null)
        {
            if (mouse.leftButton.wasPressedThisFrame)
            {
                TryAttack();
            }

            if (mouse.rightButton.wasPressedThisFrame)
            {
                RequestParry();
            }
        }

        TickParryBuffer();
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
        // Debug.Log($"[PlayerAttackTest] 자동 패링 {(_autoParry ? "ON" : "OFF")}");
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
            // Debug.Log("[PlayerAttackTest] 빗나감 (사거리 확인)");
        }
    }

    // fromBuffer: 판정 창이 열리기 전에 눌러 둔 패링(패링 버퍼)인지. 강 공격은 _bufferHeavyAttacks 가 꺼져 있으면 버퍼로 패링되지 않는다.
    private bool TryParry(bool fromBuffer)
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

            if (fromBuffer && !_bufferHeavyAttacks && parryable.IsHeavyAttackActive)
            {
                continue;
            }

            ParryResult result = parryable.OnParried(new ParryContext(gameObject, hit.bounds.center, false));

            // Debug.Log($"[PlayerAttackTest] 패링 성공 → {result}");

            if (_screenFlash != null)
            {
                _screenFlash.FlashParry();
            }

            return true;
        }

        return false;
    }

    // 예고를 보고 누른 패링을 바로 판정하지 않고 _parryBuffer 동안 기억한다.
    // 판정 창이 1~3프레임뿐이라 사람이 정확히 맞추기 어렵기 때문.
    // 누른 순간 판정 창이 열려 있으면 바로 패링한다(강 공격도 성공). 아니면 버퍼에 넣는다.
    private void RequestParry()
    {
        if (TryParry(false))
        {
            _parryBuffered = false;
            return;
        }

        _parryBuffered = true;
        _parryRequestTime = Time.time;
    }

    private void TickParryBuffer()
    {
        if (!_parryBuffered)
        {
            return;
        }

        if (TryParry(true))
        {
            _parryBuffered = false;
            return;
        }

        if (Time.time - _parryRequestTime <= _parryBuffer)
        {
            return;
        }

        _parryBuffered = false;
        // Debug.Log("[PlayerAttackTest] 패링 실패 (판정 창이 아님)");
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
