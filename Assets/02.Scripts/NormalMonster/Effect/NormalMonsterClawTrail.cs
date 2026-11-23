using UnityEngine;

// 일반 몬스터가 손톱으로 할퀼 때 손가락 끝을 따라 남는 빛 궤적을 켜고 끈다.
// 켜고 끄는 시점은 Punch2 클립의 애니메이션 이벤트가 NormalMonsterAnimationEventRelay를 거쳐 알려 준다.
// 피격·그로기로 모션이 끊겨 끄는 이벤트가 오지 않아도 _maxEmitDuration이 지나면 스스로 끈다.
public class NormalMonsterClawTrail : MonoBehaviour
{
    [Tooltip("손가락 끝마다 하나씩 둔 궤적. 비어 있으면 아무것도 하지 않는다")]
    [SerializeField]
    private TrailRenderer[] _trails;

    [Tooltip("궤적을 켠 뒤 끄는 이벤트가 오지 않을 때 스스로 끄는 시간(초). 휘두르는 구간보다 조금 길게 둔다")]
    [SerializeField, Min(0f)]
    private float _maxEmitDuration = 0.4f;

    private NormalMonsterParry _parry;
    private bool _isEmitting;
    private float _emitEndTime;

    private void Awake()
    {
        _parry = GetComponent<NormalMonsterParry>();
    }

    // 풀에서 다시 꺼냈을 때 이전 궤적이 남아 있지 않게 한다.
    private void OnEnable()
    {
        if (_parry != null)
        {
            _parry.Parried += OnParried;
        }

        StopAndClear();
    }

    private void OnDisable()
    {
        if (_parry != null)
        {
            _parry.Parried -= OnParried;
        }

        StopAndClear();
    }

    private void Update()
    {
        if (_isEmitting && Time.time >= _emitEndTime)
        {
            End();
        }
    }

    // Punch2 이벤트: 손을 휘두르기 시작할 때. 이전 궤적은 지우고 새로 그린다.
    public void Begin()
    {
        if (_trails == null)
            return;

        foreach (TrailRenderer trail in _trails)
        {
            if (trail == null)
                continue;

            trail.Clear();
            trail.emitting = true;
        }

        _isEmitting = true;
        _emitEndTime = Time.time + _maxEmitDuration;
    }

    // Punch2 이벤트: 휘두르기가 끝날 때. 이미 그린 궤적은 남은 시간 동안 자연스럽게 사라진다.
    public void End()
    {
        _isEmitting = false;
        SetEmitting(false);
    }

    // 패링당하면 모션이 역재생되므로 더 그리지 않는다.
    private void OnParried()
    {
        End();
    }

    private void StopAndClear()
    {
        End();

        if (_trails == null)
            return;

        foreach (TrailRenderer trail in _trails)
        {
            if (trail != null)
            {
                trail.Clear();
            }
        }
    }

    private void SetEmitting(bool isEmitting)
    {
        if (_trails == null)
            return;

        foreach (TrailRenderer trail in _trails)
        {
            if (trail != null)
            {
                trail.emitting = isEmitting;
            }
        }
    }
}
