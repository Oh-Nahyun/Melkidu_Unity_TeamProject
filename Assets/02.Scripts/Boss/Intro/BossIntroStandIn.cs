using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

// 보스 등장 연출에서 진짜 플레이어 대신 걷는 대역.
// 플레이어 모델(Animator 가 있는 오브젝트)을 복제하고 스크립트는 모두 떼어 낸 뒤, 걷기·대기 클립을 섞어 직접 재생한다.
// 플레이어 코드와 애니메이터 컨트롤러는 건드리지 않는다
public class BossIntroStandIn
{
    private const string ObjectName = "BossIntroStandIn";

    /// <summary>
    /// 걷기 ↔ 대기 클립을 섞는 속도 (초당 가중치 변화량)
    /// </summary>
    private const float BlendSpeed = 4f;

    /// <summary>
    /// 바닥 높이를 찾는 레이를 쏘기 시작하는 높이와 거리 (m)
    /// </summary>
    private const float GroundRayStartHeight = 2f;

    private const float GroundRayDistance = 6f;

    /// <summary>
    /// 이 거리(m)보다 가까우면 도착한 것으로 본다
    /// </summary>
    private const float ArriveDistance = 0.05f;

    private const int WalkInput = 0;
    private const int IdleInput = 1;

    private static readonly int GroundMask = (1 << Layers.Ground) | (1 << Layers.Environment);

    private readonly GameObject _root;
    private PlayableGraph _graph;
    private AnimationMixerPlayable _mixer;
    private float _walkWeight;

    public Vector3 Position => _root.transform.position;
    public Quaternion Rotation => _root.transform.rotation;

    private BossIntroStandIn(GameObject root, AnimationClip walkClip, AnimationClip idleClip, System.Action<float> onFootstep)
    {
        _root = root;

        Animator animator = root.GetComponent<Animator>();
        animator.runtimeAnimatorController = null;
        animator.applyRootMotion = false;

        // 플레이어 걷기 클립의 발소리 이벤트는 대역용 받는 스크립트로 받는다. 받을 곳이 없으면 이벤트를 끈다
        if (onFootstep != null)
        {
            root.AddComponent<BossCinematicStandInEvents>().Stepped += onFootstep;
        }

        animator.fireEvents = onFootstep != null;

        _graph = PlayableGraph.Create(ObjectName);
        _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);

        var output = AnimationPlayableOutput.Create(_graph, ObjectName, animator);
        _mixer = AnimationMixerPlayable.Create(_graph, 2);
        output.SetSourcePlayable(_mixer);

        _graph.Connect(AnimationClipPlayable.Create(_graph, walkClip), 0, _mixer, WalkInput);
        _graph.Connect(AnimationClipPlayable.Create(_graph, idleClip), 0, _mixer, IdleInput);
        ApplyWeights();

        _graph.Play();
    }

    // 플레이어 모델을 복제한다. 비활성 부모 아래에서 복제해 스크립트의 Awake 가 돌기 전에 떼어 낸다.
    // onFootstep 이 있으면 걷기 클립의 발이 땅에 닿을 때마다 부른다 (걷기 클립이 섞인 비율 0~1)
    public static BossIntroStandIn Create(Animator source, AnimationClip walkClip, AnimationClip idleClip,
        Vector3 position, Quaternion rotation, System.Action<float> onFootstep = null)
    {
        if (source == null || walkClip == null || idleClip == null) return null;

        var holder = new GameObject(ObjectName + "Holder");
        holder.SetActive(false);

        GameObject copy = Object.Instantiate(source.gameObject, holder.transform);
        copy.name = ObjectName;

        foreach (MonoBehaviour behaviour in copy.GetComponentsInChildren<MonoBehaviour>(true))
        {
            Object.DestroyImmediate(behaviour);
        }

        copy.transform.SetParent(null, false);
        copy.transform.SetPositionAndRotation(position, rotation);
        copy.transform.localScale = source.transform.lossyScale;
        Object.Destroy(holder);

        copy.SetActive(true);

        return new BossIntroStandIn(copy, walkClip, idleClip, onFootstep);
    }

    // target 까지 바닥을 따라 걷는다. 도착하면 제자리에 서서 대기 자세로 바뀐다
    public void WalkTo(Vector3 target, float speed, float deltaTime)
    {
        Transform transform = _root.transform;
        Vector3 toTarget = target - transform.position;
        toTarget.y = 0f;

        bool isWalking = toTarget.magnitude > ArriveDistance;

        if (isWalking)
        {
            var step = Vector3.ClampMagnitude(toTarget, speed * deltaTime);
            transform.position = SnapToGround(transform.position + step);
        }

        _walkWeight = Mathf.MoveTowards(_walkWeight, isWalking ? 1f : 0f, BlendSpeed * deltaTime);
        ApplyWeights();
    }

    // 발소리 이벤트를 끈다 (걸어가는 장면이 끝난 뒤 화면 밖에서 제자리걸음 소리가 나지 않게)
    public void StopFootsteps()
    {
        if (_root != null)
            _root.GetComponent<Animator>().fireEvents = false;
    }

    public void Destroy()
    {
        if (_graph.IsValid())
            _graph.Destroy();

        if (_root != null)
            Object.Destroy(_root);
    }

    public static Vector3 SnapToGround(Vector3 position)
    {
        Vector3 origin = position + Vector3.up * GroundRayStartHeight;

        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, GroundRayDistance, GroundMask,
                QueryTriggerInteraction.Ignore))
        {
            position.y = hit.point.y;
        }

        return position;
    }

    private void ApplyWeights()
    {
        _mixer.SetInputWeight(WalkInput, _walkWeight);
        _mixer.SetInputWeight(IdleInput, 1f - _walkWeight);
    }
}
