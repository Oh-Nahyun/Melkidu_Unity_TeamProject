using System;
using UnityEngine;

// 엘리트를 처치한 마지막 타격 연출. 화면 전체 반응은 GameFeelDirector로 내고,
// 그 반응이 나갔을 때만 계단식 슬로모션 풀림·줌 펀치·처치 화면 연출(EliteKillCinematic)을 더한다.
[RequireComponent(typeof(EliteRig))]
public class EliteKillFeedback : MonoBehaviour
{
    // 슬로모션이 풀리는 한 계단. 처치 순간부터 Until초(실제 시간)까지 Scale 이하로 유지한다.
    [Serializable]
    private struct SlowStep
    {
        [Range(0f, 1f)] public float Scale;
        [Min(0f)] public float Until;
    }

    [Tooltip("처치 반응 (FB_EliteKill). 그로기 반응보다 우선순위를 높게 둔다")]
    [SerializeField] private FeedbackPreset _killPreset;

    [Tooltip("반응의 슬로모션이 끝난 뒤 시간이 단계적으로 돌아오게 덧붙이는 계단")]
    [SerializeField]
    private SlowStep[] _slowSteps = new SlowStep[]
    {
        new SlowStep { Scale = 0.25f, Until = 1.5f },
        new SlowStep { Scale = 0.5f, Until = 3f },
    };

    [Tooltip("플레이어 카메라 줌 펀치 세기. 그로기 패링(0.6)보다 크게 둔다. 0이면 쓰지 않는다")]
    [SerializeField, Min(0f)] private float _zoomPunch = 0.9f;

    [SerializeField] private EliteKillCinematicSettings _cinematic = new EliteKillCinematicSettings();

    private EliteRig _rig;
    private Vector3 _lastHitPoint;
    private bool _hasLastHit;

    private void Awake()
    {
        _rig = GetComponent<EliteRig>();
    }

    private void OnEnable()
    {
        _rig.Died += OnDied;

        if (_rig.Damageable != null)
        {
            _rig.Damageable.Damaged += OnDamaged;
        }
    }

    private void OnDisable()
    {
        _rig.Died -= OnDied;

        if (_rig.Damageable != null)
        {
            _rig.Damageable.Damaged -= OnDamaged;
        }
    }

    // 사망 처리 전에 오는 피격에서 마지막 타격 위치를 기억한다.
    private void OnDamaged(DamageInfo damageInfo)
    {
        _lastHitPoint = damageInfo.HitPoint;
        _hasLastHit = true;
    }

    private void OnDied()
    {
        if (_killPreset == null || GameFeelDirector.Instance == null)
            return;

        Vector3 position = _hasLastHit ? _lastHitPoint : transform.position;

        // 더 높은 반응에 밀렸으면 화면 연출을 덧붙이지 않는다.
        if (!GameFeelDirector.Instance.Play(_killPreset, position))
            return;

        PlaySlowSteps();
        PlayZoomPunch();
        EliteKillCinematic.Play(_cinematic, position, _rig.SizeScale);
    }

    private void PlaySlowSteps()
    {
        GameTimeController time = GameTimeController.Instance;
        if (time == null)
            return;

        foreach (SlowStep step in _slowSteps)
        {
            time.SlowMotion(step.Scale, step.Until);
        }
    }

    private void PlayZoomPunch()
    {
        if (_zoomPunch <= 0f)
            return;

        // 처치 순간 한 번만 찾는다.
        PlayerCamera playerCamera = FindAnyObjectByType<PlayerCamera>();
        if (playerCamera != null)
        {
            playerCamera.PlayZoomPunch(_zoomPunch);
        }
    }
}
