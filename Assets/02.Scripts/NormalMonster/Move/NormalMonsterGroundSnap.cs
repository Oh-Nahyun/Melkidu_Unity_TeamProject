using UnityEngine;

// 일반 몬스터의 모델(발·그림자)을 실제 바닥 높이에 맞춘다.
// NavMeshAgent는 루트를 NavMesh 높이에 두는데, 지형에서는 NavMesh가 지형 콜라이더보다 몇 cm~10여 cm 떠 있어
// 발과 그림자가 바닥에서 떠 보인다. 사망 후에는 에이전트가 꺼져 루트가 그 높이에 남으므로 쓰러진 몸도 떠 보인다.
// 루트(이동·충돌·NavMesh)는 그대로 두고, 모델만 아래 바닥과의 높이 차이만큼 위아래로 옮긴다.
public class NormalMonsterGroundSnap : MonoBehaviour
{
    // 바닥을 찾는 레이를 루트 위 이 높이부터 쏜다(m). 경사·계단에서 루트가 바닥 아래로 살짝 묻혀도 바닥을 찾게 한다.
    private const float ProbeStartHeight = 0.5f;

    // 바닥으로 볼 레이어: 지형·바닥(Ground)과 계단·다리 같은 구조물(Environment).
    private static readonly int GroundMask = (1 << Layers.Ground) | (1 << Layers.Environment);

    [Tooltip("바닥에 맞출 모델(애니메이터가 있는 자식). 비워 두면 자식 중 Animator가 있는 오브젝트를 쓴다")]
    [SerializeField]
    private Transform _model;

    [Tooltip("모델을 옮길 수 있는 최대 높이(m). 이보다 큰 차이는 바닥을 잘못 찾은 것으로 보고 옮기지 않는다")]
    [SerializeField]
    private float _maxOffset = 0.4f;

    [Tooltip("높이 차이를 따라가는 속도(m/s). 지형 높이가 갑자기 바뀌어도 모델이 튀지 않게 한다")]
    [SerializeField]
    private float _followSpeed = 1.5f;

    private Vector3 _modelBaseLocalPosition;
    private float _offset;
    private bool _hasOffset;

    private void Awake()
    {
        if (_model == null)
        {
            Animator animator = GetComponentInChildren<Animator>(true);

            if (animator != null && animator.transform != transform)
                _model = animator.transform;
        }

        if (_model != null)
            _modelBaseLocalPosition = _model.localPosition;
    }

    // 풀에서 다시 꺼낼 때 이전 자리의 높이 차이로 시작하지 않도록, 새 자리에서 바로 맞춘다.
    private void OnEnable()
    {
        _hasOffset = false;
    }

    // 풀로 돌아갈 때 모델을 원래 자리로 되돌린다.
    private void OnDisable()
    {
        if (_model != null)
            _model.localPosition = _modelBaseLocalPosition;
    }

    // 에이전트가 루트를 옮긴 뒤의 높이로 맞춘다.
    private void LateUpdate()
    {
        if (_model == null)
            return;

        float target = FindGroundOffset();

        if (_hasOffset)
        {
            _offset = Mathf.MoveTowards(_offset, target, _followSpeed * Time.deltaTime);
        }
        else
        {
            _offset = target;
            _hasOffset = true;
        }

        // 루트 스케일과 상관없이 월드 높이 차이만큼 옮기도록 로컬 값으로 바꾼다.
        float scaleY = transform.lossyScale.y;
        float localOffset = scaleY > 0f ? _offset / scaleY : 0f;
        _model.localPosition = _modelBaseLocalPosition + Vector3.up * localOffset;
    }

    // 루트에서 아래 바닥까지의 높이 차이(바닥이 아래면 음수). 바닥을 못 찾거나 너무 멀면 0이다.
    private float FindGroundOffset()
    {
        Vector3 origin = transform.position + Vector3.up * ProbeStartHeight;
        float distance = ProbeStartHeight + _maxOffset;

        if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit, distance, GroundMask,
                QueryTriggerInteraction.Ignore))
        {
            return 0f;
        }

        return Mathf.Clamp(hit.point.y - transform.position.y, -_maxOffset, _maxOffset);
    }

    private void OnValidate()
    {
        _maxOffset = Mathf.Max(0f, _maxOffset);
        _followSpeed = Mathf.Max(0f, _followSpeed);
    }
}
