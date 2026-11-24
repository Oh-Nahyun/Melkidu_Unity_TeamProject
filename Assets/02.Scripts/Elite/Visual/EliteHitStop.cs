using UnityEngine;

// 피격 순간 엘리트 애니메이션만 잠깐 멈춰 칼이 박히는 손맛을 낸다. 화면 전체는 멈추지 않는다.
[RequireComponent(typeof(EliteRig))]
public class EliteHitStop : MonoBehaviour
{
    [Tooltip("일반 피격 때 멈추는 시간(초)")]
    [SerializeField, Min(0f)] private float _duration = 0.05f;

    [Tooltip("쌍검 피격 때 멈추는 시간(초)")]
    [SerializeField, Min(0f)] private float _dualBladeDuration = 0.08f;

    [Tooltip("그로기 중 피격 때 멈춤 시간 배율")]
    [SerializeField, Min(1f)] private float _groggyMultiplier = 1.5f;

    private EliteRig _rig;
    private bool _isStopped;
    private float _savedSpeed;
    private float _resumeTime;

    private void Awake()
    {
        _rig = GetComponent<EliteRig>();
    }

    private void OnEnable()
    {
        if (_rig.Damageable != null)
        {
            _rig.Damageable.Damaged += OnDamaged;
        }
    }

    private void OnDisable()
    {
        if (_rig.Damageable != null)
        {
            _rig.Damageable.Damaged -= OnDamaged;
        }

        Resume();
    }

    private void Update()
    {
        if (_isStopped && Time.time >= _resumeTime)
        {
            Resume();
        }
    }

    private void OnDamaged(DamageInfo damageInfo)
    {
        // 멈춘 동안 들어온 타격은 멈춤을 늘리지 않는다. 연타로 엘리트가 계속 굳는 것을 막는다.
        if (_isStopped || _rig.Animator == null)
            return;

        float duration = damageInfo.IsDualBlade ? _dualBladeDuration : _duration;
        if (_rig.ParryStack != null && _rig.ParryStack.IsGroggy)
        {
            duration *= _groggyMultiplier;
        }

        if (duration <= 0f)
            return;

        _savedSpeed = _rig.Animator.speed;
        _rig.Animator.speed = 0f;
        _resumeTime = Time.time + duration;
        _isStopped = true;
    }

    private void Resume()
    {
        if (!_isStopped)
            return;

        _isStopped = false;

        if (_rig.Animator != null)
        {
            _rig.Animator.speed = _savedSpeed;
        }
    }
}
