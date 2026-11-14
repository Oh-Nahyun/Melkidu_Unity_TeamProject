using System;
using UnityEngine;

public class PlayerDualBlade : MonoBehaviour
{
    [Header("쌍검 게이지 설정값")]
    [SerializeField] private float _maxGauge = 100f;
    [SerializeField] private float _parryGaugeReward = 10f;
    [SerializeField] private float _hitGaugePenalty = 10f;

    private float _gauge;

    public float Gauge => _gauge;
    public float MaxGauge => _maxGauge;
    public bool IsGaugeFull => _gauge >= _maxGauge;

    public event Action<float, float> GaugeChangedEvent;

    public void ApplyParryReward()
    {
        ChangeGauge(_parryGaugeReward);
    }

    public void ApplyHitPenalty()
    {
        ChangeGauge(-_hitGaugePenalty);
    }

    private void ChangeGauge(float amount)
    {
        float previous = _gauge;
        _gauge = Mathf.Clamp(_gauge + amount, 0f, _maxGauge);

        if (Mathf.Approximately(previous, _gauge)) return;

        GaugeChangedEvent?.Invoke(_gauge, _maxGauge);
        Debug.Log($"[PlayerDualBlade] 게이지 {amount:+0;-0} → {_gauge:0}/{_maxGauge:0}");
    }
}
