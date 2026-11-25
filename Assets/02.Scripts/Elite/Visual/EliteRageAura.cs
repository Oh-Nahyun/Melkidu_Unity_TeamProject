using UnityEngine;

// 격노 오라. 공격 모션은 루트 모션 없이 몸만 내딛으므로 오라는 골반 뼈를 수평으로 따라간다.
[RequireComponent(typeof(EliteRig))]
public class EliteRageAura : MonoBehaviour
{
    [Tooltip("격노 중 발밑에 붙일 오라 (VFX_EliteRageAura). 엘리트 자식으로 붙으므로 엘리트 크기를 따라간다.")]
    [SerializeField] private EliteRageAuraVisual _auraPrefab;

    [Tooltip("엘리트 발밑 기준 오라 위치. 따라갈 뼈가 있으면 그 뼈 바로 아래 지면 기준이다.")]
    [SerializeField] private Vector3 _localOffset = Vector3.zero;

    [Tooltip("오라가 수평으로 따라갈 뼈 (root/pelvis). 높이와 회전은 따라가지 않는다. 비우면 엘리트 루트에 고정된다.")]
    [SerializeField] private Transform _followBone;

    [Tooltip("불길을 뿜을 몸 렌더러 (body2). 비우면 오라 프리팹에 저장된 모양에서 뿜는다.")]
    [SerializeField] private SkinnedMeshRenderer _bodyRenderer;

    [Tooltip("윤곽이 불타오를 몸 렌더러들 (body2, tentacles 등)")]
    [SerializeField] private SkinnedMeshRenderer[] _shellRenderers;

    private EliteRig _rig;
    private EliteRageAuraVisual _current;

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

    // appear 는 처음 크기 (0 = 보이지 않음, 1 = 다 자람).
    public void Play(float appear = 1f)
    {
        if (_current != null || _auraPrefab == null)
            return;

        _current = Instantiate(_auraPrefab, transform);
        _current.transform.localPosition = _localOffset;
        _current.Play(appear, _bodyRenderer, _shellRenderers);
        FollowBone();
    }

    // 애니메이터가 뼈대를 움직인 뒤에 따라가야 이번 프레임의 몸 위치에 맞는다.
    private void LateUpdate()
    {
        FollowBone();
    }

    private void FollowBone()
    {
        if (_current == null || _followBone == null)
            return;

        Vector3 boneLocal = transform.InverseTransformPoint(_followBone.position);
        _current.transform.localPosition = new Vector3(
            boneLocal.x + _localOffset.x,
            _localOffset.y,
            boneLocal.z + _localOffset.z
        );
    }

    public void SetAppear(float appear)
    {
        if (_current != null)
        {
            _current.SetAppear(appear);
        }
    }

    // 오라는 남은 불꽃이 꺼질 때까지 서서히 사라진 뒤 스스로 지워진다.
    public void Stop()
    {
        if (_current == null)
            return;

        _current.Stop();
        _current = null;
    }
}
