using PixPlays.ElementalVFX;
using UnityEngine;

// 격노 중 몸에 두르는 땅 속성 오라 (PixPlays EarthAura).
// 표효가 시작될 때 크기 0 으로 켜고, 표효 진행도에 맞춰 SetAppear 로 서서히 키운다. 격노가 풀리거나 사망하면 끈다.
// 공격 모션은 루트 모션 없이 몸만 앞으로 내딛기 때문에, 오라는 루트가 아니라 골반 뼈를 수평으로 따라간다.
// EliteRageController 가 호출한다.
[RequireComponent(typeof(EliteRig))]
public class EliteRageAura : MonoBehaviour
{
    // 격노 시간이 바뀌어도 효과가 스스로 꺼지지 않도록 넉넉한 시간으로 재생하고, 끌 때는 직접 Stop 한다.
    private const float PersistentDuration = 3600f;

    // 크기 0 인 행렬을 피하기 위한 최소 등장 정도.
    private const float MinAppear = 0.001f;

    [Tooltip("격노 중 몸에 붙일 오라 효과. EarthAura 에서 돌(FlyingRocks)을 끄고 높이를 엘리트 키에 맞춘 Variant(VFX_EliteRageAura)를 쓴다.")]
    [SerializeField] private GameObject _auraPrefab;

    [Tooltip("오라 크기(반경). 효과의 RadiusFactor 와 곱해진다. 엘리트 자식으로 붙으므로 엘리트 스케일이 한 번 더 곱해진다(엘리트가 커지면 오라도 같이 커진다).")]
    [SerializeField] private float _radius = 1f;

    [Tooltip("엘리트 발밑 기준 오라 위치. 따라갈 뼈가 있으면 그 뼈 바로 아래 지면 기준이다.")]
    [SerializeField] private Vector3 _localOffset = Vector3.zero;

    [Tooltip("오라가 수평으로 따라갈 뼈 (root/pelvis). 몸을 앞으로 내딛는 공격에서도 오라가 몸을 감싸게 한다. 높이와 회전은 따라가지 않는다. 비우면 엘리트 루트에 고정된다.")]
    [SerializeField] private Transform _followBone;

    private EliteRig _rig;
    private BaseVfx _current;
    private Transform _currentTransform;
    private Vector3 _fullScale = Vector3.one;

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
    // appear 는 처음 크기(0 = 보이지 않음, 1 = 다 자람). 표효와 함께 서서히 나타나게 할 때 0 으로 켠다.
    public void Play(float appear = 1f)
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

        // 효과가 Play 에서 반경(_radius)에 맞춰 정한 크기를 다 자란 크기로 기억하고, 그 크기에 등장 정도를 곱한다.
        _currentTransform = instance.transform;
        _fullScale = _currentTransform.localScale;
        SetAppear(appear);
        FollowBone();
    }

    // 애니메이터가 뼈대를 움직인 뒤에 따라가야 이번 프레임의 몸 위치에 맞는다.
    private void LateUpdate()
    {
        FollowBone();
    }

    // 오라를 따라갈 뼈 바로 아래 지면(엘리트 발밑 높이)으로 옮긴다. 기울지 않게 수평 위치만 맞춘다.
    private void FollowBone()
    {
        if (_currentTransform == null || _followBone == null)
        {
            return;
        }

        Vector3 boneLocal = transform.InverseTransformPoint(_followBone.position);
        _currentTransform.localPosition = new Vector3(
            boneLocal.x + _localOffset.x,
            _localOffset.y,
            boneLocal.z + _localOffset.z
        );
    }

    // 오라가 나타난 정도. 0 = 보이지 않음, 1 = 다 자람. 오라 파티클이 계층 스케일을 따르므로 중심에서 퍼지며 커진다.
    public void SetAppear(float appear)
    {
        if (_currentTransform == null)
        {
            return;
        }

        _currentTransform.localScale = _fullScale * Mathf.Max(MinAppear, Mathf.Clamp01(appear));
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
        _currentTransform = null;
    }
}
