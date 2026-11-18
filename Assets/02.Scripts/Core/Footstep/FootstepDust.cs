using System;
using System.Collections.Generic;
using UnityEngine;

// 걷거나 뛸 때 발이 땅에 닿는 순간 발 뒤쪽으로 흙먼지를 일으키는 공용 컴포넌트. 플레이어·잡몹·엘리트·보스 누구나 붙여 쓴다.
// - 이동 속도는 실제 위치 변화로 잰다. CharacterController, NavMeshAgent(agent.Move 포함), 루트 모션 어느 것으로 움직여도 된다.
// - 내딛던 발이 땅 높이에서 멈추는 순간을 한 걸음으로 본다. 발이 바닥보다 조금 낮게 내려가거나 미끄러지는 애니메이션이 있어서,
//   높이 대신 몸 이동 속도에 대한 발 속도의 배율로 걸음을 센다 (내딛는 발은 몸의 약 2배, 딛은 발은 1배 미만).
// - 먼지 모양·양·걸음 판정 기준은 FootstepDustProfile 에셋이 정하고, 이 컴포넌트는 캐릭터별 빈도·강도·크기 배율만 정한다.
// - 같은 프로필을 쓰는 캐릭터는 파티클 하나를 함께 쓴다 (캐릭터마다 파티클을 만들지 않는다).
// 캐릭터 루트(움직이는 오브젝트)에 붙인다. 프로필 값에는 캐릭터 스케일(lossyScale.y)이 곱해진다.
public class FootstepDust : MonoBehaviour
{
    // 바닥 확인 레이 대상 레이어. 테스트 씬 바닥처럼 Default 레이어인 바닥도 포함한다.
    private static readonly int GroundLayerMask = (1 << Layers.Ground) | (1 << Layers.Environment) | 1;

    // 프로필마다 하나씩 만든 공용 먼지 파티클. 씬이 바뀌어 파괴되면 다음에 쓸 때 다시 만든다.
    private static readonly Dictionary<FootstepDustProfile, ParticleSystem> SharedDust =
        new Dictionary<FootstepDustProfile, ParticleSystem>();

    // 바닥 확인 레이를 쏘기 시작하는 발밑 위 높이 (m, 캐릭터 크기 1 기준).
    private const float GroundCheckStartHeight = 0.3f;

    [Tooltip("발 먼지 설정 (FDP_Default 등). 비우면 먼지를 내지 않는다.")]
    [SerializeField] private FootstepDustProfile _profile;

    [Tooltip("걸음을 판정할 발 뼈. 비우면 휴머노이드 아바타에서 왼발·오른발을 자동으로 찾는다. 휴머노이드가 아니면 직접 넣는다.")]
    [SerializeField] private Transform[] _feet = Array.Empty<Transform>();

    [Tooltip("빈도. 한 걸음마다 먼지를 낼 확률 (1 = 매 걸음, 0.5 = 두 걸음에 한 번꼴).")]
    [SerializeField, Range(0f, 1f)] private float _stepChance = 1f;

    [Tooltip("강도. 한 걸음에 내는 먼지 수와 퍼지는 속도에 곱한다.")]
    [SerializeField, Min(0f)] private float _intensity = 1f;

    [Tooltip("먼지 크기 배율. 캐릭터 스케일과 별도로 먼지만 키우거나 줄인다.")]
    [SerializeField, Min(0f)] private float _sizeMultiplier = 1f;

    private ParticleSystem _dust;

    // 이동 속도를 재기 위한 직전 위치.
    private Vector3 _previousPosition;
    private bool _hasPreviousPosition;

    // 발마다 직전 위치와, 내딛는 중이라 다음에 멈추면 한 걸음으로 셀지.
    private Vector3[] _previousFeet = Array.Empty<Vector3>();
    private bool[] _isSwinging = Array.Empty<bool>();

    // 도메인 리로드를 끈 채 플레이를 다시 시작하면 지난 플레이의 파티클 참조가 남으므로 비운다.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSharedDust()
    {
        SharedDust.Clear();
    }

    private void Awake()
    {
        if (_feet.Length == 0)
        {
            _feet = FindHumanoidFeet();
        }

        if (_feet.Length == 0)
        {
            Debug.LogWarning("[FootstepDust] 발 뼈를 찾지 못했습니다. 휴머노이드가 아니면 Feet 에 발 뼈를 직접 넣으세요.", this);
        }

        _previousFeet = new Vector3[_feet.Length];
        _isSwinging = new bool[_feet.Length];
    }

    private void OnEnable()
    {
        _hasPreviousPosition = false;
    }

    // 애니메이터가 뼈대를 움직인 뒤에 검사해야 이번 프레임의 발 위치를 읽는다.
    private void LateUpdate()
    {
        if (_profile == null || _profile.DustPrefab == null)
            return;

        float scale = transform.lossyScale.y;
        bool hadPrevious = _hasPreviousPosition;
        Vector3 velocity = GetVelocity();

        bool isAirborne = Mathf.Abs(velocity.y) > _profile.AirborneVerticalSpeed * scale || !IsNearGround(scale);
        velocity.y = 0f;
        bool isMoving = !isAirborne && velocity.magnitude >= _profile.MinMoveSpeed * scale;

        for (int i = 0; i < _feet.Length; i++)
        {
            Transform foot = _feet[i];
            if (foot == null)
                continue;

            if (hadPrevious && Time.deltaTime > 0f)
            {
                CheckStep(i, foot, isMoving, velocity, scale);
            }

            _previousFeet[i] = foot.position;
        }
    }

    private Transform[] FindHumanoidFeet()
    {
        Animator animator = GetComponentInChildren<Animator>();
        if (animator == null || !animator.isHuman)
            return Array.Empty<Transform>();

        Transform left = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
        Transform right = animator.GetBoneTransform(HumanBodyBones.RightFoot);
        if (left == null || right == null)
            return Array.Empty<Transform>();

        return new[] { left, right };
    }

    // 점프처럼 발밑이 바닥에서 떨어져 있으면 땅이 아니다.
    private bool IsNearGround(float scale)
    {
        float startHeight = GroundCheckStartHeight * scale;
        Vector3 origin = transform.position + Vector3.up * startHeight;
        float distance = startHeight + _profile.MaxGroundGap * scale;

        return Physics.Raycast(origin, Vector3.down, distance, GroundLayerMask, QueryTriggerInteraction.Ignore);
    }

    private Vector3 GetVelocity()
    {
        Vector3 position = transform.position;
        Vector3 velocity = Vector3.zero;
        float deltaTime = Time.deltaTime;

        if (_hasPreviousPosition && deltaTime > 0f)
        {
            velocity = (position - _previousPosition) / deltaTime;
        }

        _previousPosition = position;
        _hasPreviousPosition = true;

        return velocity;
    }

    private void CheckStep(int index, Transform foot, bool isMoving, Vector3 velocity, float scale)
    {
        if (!isMoving)
        {
            _isSwinging[index] = false;
            return;
        }

        float footSpeed = Vector3.Distance(foot.position, _previousFeet[index]) / Time.deltaTime;
        float speedRatio = footSpeed / velocity.magnitude;

        if (speedRatio > _profile.SwingSpeedRatio)
        {
            _isSwinging[index] = true;
            return;
        }

        if (!_isSwinging[index] || speedRatio > _profile.PlantSpeedRatio)
            return;

        _isSwinging[index] = false;

        float height = foot.position.y - transform.position.y;
        if (height <= _profile.MaxPlantHeight * scale && UnityEngine.Random.value <= _stepChance)
        {
            EmitDust(foot.position, velocity, scale);
        }
    }

    // 이동 반대 방향(발 뒤쪽)으로 낮게 퍼지는 흙먼지를 낸다. 옆으로 움직이면 옆으로 퍼진다.
    private void EmitDust(Vector3 footPosition, Vector3 velocity, float scale)
    {
        ParticleSystem dust = GetSharedDust();
        if (dust == null)
            return;

        float speed = velocity.magnitude;
        Vector3 backward = -velocity / speed;
        float amount = _profile.DustPerStep * _intensity * (1f + speed / (_profile.DoubleDustSpeed * scale));
        int count = Mathf.RoundToInt(amount);

        float behindOffset = _profile.BehindOffset * scale;
        Vector3 position = footPosition + backward * behindOffset;
        position.y = transform.position.y;

        float speedScale = scale * _intensity;
        float sizeScale = scale * _sizeMultiplier;
        Vector2 sizeRange = _profile.SizeRange;

        for (int i = 0; i < count; i++)
        {
            Vector3 dustVelocity = backward * _profile.BackwardSpeed
                + Vector3.up * _profile.UpwardSpeed
                + UnityEngine.Random.insideUnitSphere * _profile.Spread;

            var emitParams = new ParticleSystem.EmitParams
            {
                position = position + UnityEngine.Random.insideUnitSphere * _profile.Spread * behindOffset,
                velocity = dustVelocity * speedScale,
                startSize = UnityEngine.Random.Range(sizeRange.x, sizeRange.y) * sizeScale,
                applyShapeToPosition = false,
            };

            dust.Emit(emitParams, 1);
        }
    }

    private ParticleSystem GetSharedDust()
    {
        if (SharedDust.TryGetValue(_profile, out ParticleSystem dust) && dust != null)
            return dust;

        dust = Instantiate(_profile.DustPrefab);
        dust.name = $"{_profile.DustPrefab.name} (Shared)";
        SharedDust[_profile] = dust;
        return dust;
    }
}
