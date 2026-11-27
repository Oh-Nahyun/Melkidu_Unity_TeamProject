using UnityEngine;

// 강 공격(대시 무적 불가) 예고. 예고가 시작되면 붉은 증기가 몸 둘레를 휘감고, 마지막 타격이 끝나거나 공격이 끊기면 걷어낸다.
// 증기는 연기 프리팹(VFX_EliteHeavySmoke)의 파티클이다. 격노 중에는 예고 동안 격노 오라를 잠시 어둡게 해 붉은 증기를 앞세운다.
[RequireComponent(typeof(EliteRig))]
public class EliteHeavyAura : MonoBehaviour
{
    [Header("증기")]
    [Tooltip("몸 둘레에서 피어오를 연기 프리팹 (VFX_EliteHeavySmoke). 증기·불티 표시는 프리팹의 EliteHeavySmokeVisual 체크박스로 정한다.")]
    [SerializeField] private GameObject _smokePrefab;

    [Tooltip("격노 중 예고 동안 격노 오라를 얼마나 남길지 (1 = 그대로, 0 = 다 가림)")]
    [SerializeField, Range(0f, 1f)] private float _rageDimWhileHeavy = 0.3f;

    [Tooltip("증기 이펙트 강도. 증기·불티 방출량에 곱한다 (0 = 나오지 않음, 1 = 프리팹 기본, 2 = 두 배)")]
    [SerializeField, Range(0f, 2f)] private float _smokeIntensity = 1f;

    [Header("시간")]
    [Tooltip("기운이 다 퍼지는 시간(초)")]
    [SerializeField, Min(0.01f)] private float _fadeInTime = 0.35f;

    [Tooltip("기운이 걷히는 시간(초)")]
    [SerializeField, Min(0.01f)] private float _fadeOutTime = 0.3f;

    private EliteRig _rig;

    // 연기는 엘리트 자식이 아닌 별도 루트에 둔다. 피격 번쩍임·사망 디졸브가 자식 렌더러를 모아 바꾸기 때문이다.
    private GameObject _smokeRoot;
    private Transform _smoke;
    private ParticleSystem[] _smokeParticles = new ParticleSystem[0];
    private float[] _smokeBaseRates = new float[0];
    private bool _isActive;
    private bool _isVisible;
    private float _strength;

    private void Awake()
    {
        _rig = GetComponent<EliteRig>();

        if (_smokePrefab == null)
        {
            Debug.LogWarning("[EliteHeavyAura] 연기 프리팹이 없어 강 공격 기운이 보이지 않습니다.", this);
        }

        CreateSmoke();
    }

    private void OnEnable()
    {
        _rig.Died += Stop;
    }

    private void OnDisable()
    {
        _rig.Died -= Stop;
        _isActive = false;
        _isVisible = false;
        _strength = 0f;
        SetSmokeRate(0f);
        RestoreRageAura();
    }

    private void OnDestroy()
    {
        if (_smokeRoot != null)
        {
            Destroy(_smokeRoot);
        }
    }

    // 이미 켜져 있으면 그대로 둔다.
    public void Play()
    {
        _isActive = true;
    }

    // 바로 끄지 않고 서서히 걷어낸다.
    public void Stop()
    {
        _isActive = false;
    }

    private void Update()
    {
        if (!_isActive && !_isVisible)
            return;

        float duration = _isActive ? _fadeInTime : _fadeOutTime;
        _strength = Mathf.MoveTowards(_strength, _isActive ? 1f : 0f, Time.deltaTime / duration);

        if (!_isActive && _strength <= 0f)
        {
            // 방출만 멈추고 남은 증기는 스스로 흩어지게 둔다.
            _isVisible = false;
            SetSmokeRate(0f);
            RestoreRageAura();
            return;
        }

        _isVisible = true;
        SetSmokeRate(_strength);

        if (_rig.RageAura != null)
        {
            _rig.RageAura.SetDim(Mathf.Lerp(1f, _rageDimWhileHeavy, _strength));
        }
    }

    // 증기는 발밑 둘레(프리팹의 원 모양)에서 피어올라 몸 주위를 감고 올라간다.
    // 파티클은 월드 공간에서 움직이므로 엘리트가 돌진하면 증기가 뒤로 끌려간다. 크기는 Hierarchy 배율로 엘리트 크기를 따른다.
    private void CreateSmoke()
    {
        if (_smokePrefab == null)
            return;

        _smokeRoot = new GameObject(name + "_HeavyAura");
        _smoke = Instantiate(_smokePrefab, _smokeRoot.transform).transform;

        // 프리팹의 체크박스로 끈 부분(증기·불티)은 빼고 쓴다.
        EliteHeavySmokeVisual visual = _smoke.GetComponent<EliteHeavySmokeVisual>();
        _smokeParticles = visual != null
            ? visual.GetActiveParticles()
            : _smoke.GetComponentsInChildren<ParticleSystem>(true);
        _smokeBaseRates = new float[_smokeParticles.Length];

        for (int i = 0; i < _smokeParticles.Length; i++)
        {
            _smokeBaseRates[i] = _smokeParticles[i].emission.rateOverTimeMultiplier;
        }

        SetSmokeRate(0f);
        foreach (ParticleSystem particle in _smokeParticles)
        {
            particle.Play(false);
        }
    }

    private void SetSmokeRate(float strength)
    {
        // 증기가 엘리트 둘레를 돌므로(오비탈) 회전 중심을 엘리트 발밑에 맞춘다.
        if (_smoke != null)
        {
            _smoke.SetPositionAndRotation(transform.position, Quaternion.identity);
            _smoke.localScale = Vector3.one * _rig.SizeScale;
        }

        for (int i = 0; i < _smokeParticles.Length; i++)
        {
            if (_smokeParticles[i] == null)
                continue;

            ParticleSystem.EmissionModule emission = _smokeParticles[i].emission;
            emission.rateOverTimeMultiplier = _smokeBaseRates[i] * strength * _smokeIntensity;
        }
    }

    private void RestoreRageAura()
    {
        if (_rig != null && _rig.RageAura != null)
        {
            _rig.RageAura.SetDim(1f);
        }
    }
}
