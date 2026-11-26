using UnityEngine;

// 켜진 뒤 시간에 따라 크기를 곡선대로 바꾼다. 시전 효과에서 손 위에 돌이 자라났다가 던지는 순간 사라지게 할 때 쓴다.
public class EliteVfxScaleCurve : MonoBehaviour
{
    [Tooltip("크기 배율 (가로 = 초). 저장된 크기에 곱한다.")]
    [SerializeField] private AnimationCurve _scale = AnimationCurve.Linear(0f, 0f, 0.5f, 1f);

    private Vector3 _baseScale;
    private float _startTime;

    private void Awake()
    {
        _baseScale = transform.localScale;
    }

    private void OnEnable()
    {
        _startTime = Time.time;
        Apply(0f);
    }

    private void Update()
    {
        Apply(Time.time - _startTime);
    }

    private void Apply(float elapsed)
    {
        transform.localScale = _baseScale * Mathf.Max(0f, _scale.Evaluate(elapsed));
    }
}
