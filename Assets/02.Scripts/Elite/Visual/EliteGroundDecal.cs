using UnityEngine;

// 지면 투영 데칼(Melkidu/VFX/EliteGroundDecal)을 시간에 따라 드러내고 흐리게 한다. 효과가 켜지는 순간부터 재생한다.
// 상자 크기가 곧 데칼 범위다. 효과 프리팹 루트를 키우면 함께 커진다.
[RequireComponent(typeof(Renderer))]
public class EliteGroundDecal : MonoBehaviour
{
    private static readonly int RevealId = Shader.PropertyToID("_Reveal");
    private static readonly int AlphaId = Shader.PropertyToID("_Alpha");

    [Tooltip("퍼짐 진행도 (가로 = 초). 도착 시간 맵이 이 값보다 작은 곳이 드러난다. 1 이상이면 끝까지 다 보인다.")]
    [SerializeField]
    private AnimationCurve _reveal = new AnimationCurve(
        new Keyframe(0f, 0f),
        new Keyframe(0.1f, 0.5f),
        new Keyframe(0.25f, 0.82f),
        new Keyframe(0.55f, 1.08f)
    );

    [Tooltip("불투명도 (가로 = 초)")]
    [SerializeField]
    private AnimationCurve _alpha = new AnimationCurve(
        new Keyframe(0f, 1f),
        new Keyframe(3.3f, 1f),
        new Keyframe(4.6f, 0f)
    );

    [Tooltip("가로 크기 배율 (가로 = 초). 퍼지며 커지는 자국에 쓴다.")]
    [SerializeField] private AnimationCurve _growth = AnimationCurve.Constant(0f, 1f, 1f);

    [Tooltip("켤 때마다 위 축 기준으로 무작위 회전해 매번 다른 모양으로 보이게 한다.")]
    [SerializeField] private bool _randomRotation = true;

    private Renderer _renderer;
    private MaterialPropertyBlock _block;
    private Vector3 _baseScale;
    private float _startTime;

    private void Awake()
    {
        _renderer = GetComponent<Renderer>();
        _block = new MaterialPropertyBlock();
        _baseScale = transform.localScale;
    }

    private void OnEnable()
    {
        _startTime = Time.time;
        if (_randomRotation)
        {
            transform.localRotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        }

        Apply(0f);
    }

    private void Update()
    {
        Apply(Time.time - _startTime);
    }

    private void Apply(float elapsed)
    {
        float growth = _growth.Evaluate(elapsed);
        transform.localScale = new Vector3(_baseScale.x * growth, _baseScale.y, _baseScale.z * growth);

        _block.SetFloat(RevealId, _reveal.Evaluate(elapsed));
        _block.SetFloat(AlphaId, _alpha.Evaluate(elapsed));
        _renderer.SetPropertyBlock(_block);
    }
}
