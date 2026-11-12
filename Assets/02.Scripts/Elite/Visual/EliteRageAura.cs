using PixPlays.ElementalVFX;
using UnityEngine;

// 격노 중 몸에 두르는 땅 속성 오라 (PixPlays EarthAura).
// 표효가 끝나 격노가 시작되면 켜고, 격노가 풀리거나 사망하면 끈다. EliteRageController 가 호출한다.
[RequireComponent(typeof(EliteRig))]
public class EliteRageAura : MonoBehaviour
{
    // 격노 시간이 바뀌어도 효과가 스스로 꺼지지 않도록 넉넉한 시간으로 재생하고, 끌 때는 직접 Stop 한다.
    private const float PersistentDuration = 3600f;

    [Tooltip("격노 중 몸에 붙일 오라 효과 (EarthAura)")]
    [SerializeField] private GameObject _auraPrefab;

    [Tooltip("오라 크기(반경). 효과의 RadiusFactor 와 곱해진다. 엘리트 자식으로 붙으므로 엘리트 스케일(3배)이 한 번 더 곱해진다.")]
    [SerializeField] private float _radius = 1f;

    [Tooltip("엘리트 발밑 기준 오라 위치")]
    [SerializeField] private Vector3 _localOffset = Vector3.zero;

    private EliteRig _rig;
    private BaseVfx _current;

    private void Awake()
    {
        _rig = GetComponent<EliteRig>();
    }

    private void OnEnable()
    {
        _rig.Died += Stop;
    }

    private void OnDisable()
    {
        _rig.Died -= Stop;
        Stop();
    }

    // 오라를 켠다. 이미 켜져 있으면 무시한다. 엘리트의 자식으로 붙여 따라다니게 한다.
    public void Play()
    {
        if (_current != null || _auraPrefab == null)
        {
            return;
        }

        GameObject instance = Instantiate(_auraPrefab, transform);
        instance.transform.localPosition = _localOffset;

        if (!instance.TryGetComponent(out _current))
        {
            Debug.LogWarning("[EliteRageAura] 오라 프리팹에 PixPlays 효과(BaseVfx)가 없습니다.", this);
            Destroy(instance);
            return;
        }

        Vector3 position = instance.transform.position;
        _current.Play(new VfxData(position, position + transform.forward, PersistentDuration, _radius));
    }

    // 오라를 끈다. 효과가 서서히 사라진 뒤 스스로 지워진다.
    public void Stop()
    {
        if (_current == null)
        {
            return;
        }

        _current.Stop();
        _current = null;
    }
}
