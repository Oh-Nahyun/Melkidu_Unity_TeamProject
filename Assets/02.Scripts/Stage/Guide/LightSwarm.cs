using System;
using UnityEngine;

// 길을 안내하는 빛무리. LightSwarmGuide가 Begin으로 길(GuideRoute)을 넘겨 주면 첫 경유점(또는 플레이어 앞)에서 피어올라 플레이어보다 앞서 난다.
// 흐름: 숨김 → 피어오름(약 1초) → 앞서 날기 ↔ 다가가기 → 흩어짐(약 1초) → 숨김
// - 앞서 날기: 경유점을 따라 플레이어보다 약 7m 앞(길을 따라 잰 거리)에 머문다. 플레이어가 멈추면 그 자리에서 맴돌며 기다리고,
//   플레이어가 앞지르면 빠르게 날아 다시 앞선다. 플레이어가 아직 오지 않았으면(정화 직후 구역 안) 시작 자리에서 기다린다
// - 다가가기: 플레이어가 길에서 벗어나거나(다른 길) 지나온 쪽으로 되돌아가면 플레이어 쪽으로 다가와 기다린다.
//   다른 길이면 길이 있는 쪽에, 되돌아가면 플레이어 바로 앞 길 위에 선다. 길 위에서 다시 앞으로 걸으면 다시 앞선다
// - 경로 끝까지 안내한다 (다음 구역에 들어서도 꺼지지 않는다). 플레이어가 끝점 가까이 오면 흩어진다
// 아무것과도 부딪히지 않는다 (콜라이더가 없다). 빛은 자식 파티클과 점광원이 내고, 이 스크립트는 세기만 조절한다.
public class LightSwarm : MonoBehaviour
{
    private enum Mode
    {
        Hidden,
        Rising,
        Leading,
        Approaching,
        Dispersing
    }

    [Header("움직임")]
    // 땅에서 뜨는 높이 (m)
    [SerializeField] private float _height = 1.5f;

    // 플레이어보다 앞서는 거리 (길을 따라 잰다, m). 기획 6~8m
    [SerializeField] private float _leadDistance = 7f;

    // 나는 속도 (m/s). 플레이어 달리기(5m/s)보다 조금 빠르게
    [SerializeField] private float _speed = 6f;

    // 앞서는 거리를 다시 벌릴 때의 속도 (m/s)
    [SerializeField] private float _catchUpSpeed = 11f;

    // 가야 할 곳보다 이만큼 넘게 뒤처지면 빨라진다 (m)
    [SerializeField] private float _catchUpGap = 3f;

    [Header("다른 길로 갔을 때")]
    // 플레이어가 길에서 이만큼 넘게 벗어나면 다가간다 (m, 위에서 본 거리)
    [SerializeField] private float _offPathDistance = 4.2f;

    // 플레이어가 길에서 이만큼 안으로 돌아오면 다시 앞선다 (m)
    [SerializeField] private float _backOnPathDistance = 2.6f;

    // 플레이어가 빛무리보다 이만큼 넘게 뒤로 돌아가면 다가간다 (길을 따라 잰다, m)
    [SerializeField] private float _backtrackDistance = 12f;

    // 다가가 있는 동안 플레이어가 길 위에서 이만큼 앞으로 걸으면 다시 앞선다 (m)
    [SerializeField] private float _resumeDistance = 1.5f;

    // 다가갔을 때 플레이어와 떨어져 기다리는 거리 (m)
    [SerializeField] private float _approachDistance = 2.5f;

    [Header("끝")]
    // 플레이어가 경로 끝점에서 이만큼 안으로 오면 흩어진다 (길을 따라 잰다, m)
    [SerializeField] private float _arriveDistance = 3f;

    [Header("맴돌기")]
    [SerializeField] private float _hoverRadius = 0.35f;

    // 한 바퀴 도는 빠르기 (rad/s)
    [SerializeField] private float _hoverSpeed = 1.2f;

    [SerializeField] private float _bobHeight = 0.15f;

    [SerializeField] private float _bobSpeed = 1.7f;

    [Header("시간 (초)")]
    [SerializeField] private float _riseDuration = 1f;

    [SerializeField] private float _disperseDuration = 1f;

    // 피어오르기 시작하는 높이 (땅 기준, m)
    [SerializeField] private float _riseStartHeight = 0.1f;

    [Header("빛")]
    // 세기에 맞춰 방출량을 바꾸는 파티클 (빛 알갱이 · 은은한 빛)
    [SerializeField] private ParticleSystem[] _particles;

    // 흩어질 때 한 번에 터뜨리는 파티클 (방출 0으로 둔다)
    [SerializeField] private ParticleSystem _disperseBurst;

    [SerializeField] private int _disperseBurstCount = 40;

    [SerializeField] private Light _light;

    private Mode _mode = Mode.Hidden;
    private float _modeTime;
    private Transform _player;

    // 길: 경유점(높이 포함)과 첫 점부터 각 점까지 길이
    private Vector3[] _path;
    private float[] _distances;
    private float _length;

    // 길 위에서 빛무리가 있는 곳과 가려는 곳 (첫 점부터 잰 길이)
    private float _pathPosition;
    private float _targetPosition;

    // 맴돌기를 더하기 전 위치
    private Vector3 _basePosition;
    private Vector3 _riseStart;
    private Vector3 _riseEnd;

    private float[] _baseRates;
    private float _baseLightIntensity;
    private bool _isInitialized;

    // 플레이어가 한 번이라도 빛무리 가까이 왔는지 (오기 전에는 시작 자리에서 기다린다)
    private bool _hasPlayerJoined;

    // 다가가 있는 동안 플레이어가 가장 뒤로 갔던 곳 (길을 따라 잰 길이)
    private float _approachMinPosition;

    // 흩어지기 시작할 때 보낸다 (끝점 도착 · 전투 시작 등)
    public event Action Dispersed;

    public bool IsVisible => _mode != Mode.Hidden;
    public bool IsDispersing => _mode == Mode.Dispersing;

    private void Awake()
    {
        Initialize();
        Hide();
    }

    // route의 첫 경유점에서 피어오른다. player보다 앞서 난다. 피어오르지 않았으면 false
    // startAheadOfPlayer: 첫 경유점 대신 플레이어보다 앞서는 거리만큼 앞선 길 위에서 피어오른다 (플레이어가 이미 길에 들어선 경우).
    //   시작 자리에서 기다리지 않고 바로 앞서 날고, 플레이어가 길에서 벗어나 있으면 다가간다.
    //   플레이어가 이미 끝점 가까이 와 있으면 안내할 필요가 없으므로 피어오르지 않는다
    public bool Begin(GuideRoute route, Transform player, bool startAheadOfPlayer = false)
    {
        if (route == null || !route.IsValid || player == null)
            return false;

        Initialize();
        BuildPath(route);
        _player = player;
        _pathPosition = 0f;
        _hasPlayerJoined = false;
        if (startAheadOfPlayer)
        {
            float playerPosition = ProjectOnPath(player.position, out float offPath);
            if (playerPosition >= _length - _arriveDistance && offPath <= _offPathDistance)
                return false;

            _pathPosition = Mathf.Min(playerPosition + _leadDistance, _length);
            _hasPlayerJoined = true;
        }

        _targetPosition = _pathPosition;
        _riseEnd = PointAt(_pathPosition);
        _riseStart = _riseEnd + Vector3.up * (_riseStartHeight - _height);
        _basePosition = _riseStart;
        transform.position = _basePosition;

        gameObject.SetActive(true);
        foreach (ParticleSystem particle in _particles)
        {
            if (particle == null)
                continue;

            particle.Clear(true);
            particle.Play(true);
        }

        // 방출 0으로 재생해 두어야 흩어질 때 Emit한 알갱이가 움직인다
        if (_disperseBurst != null)
            _disperseBurst.Play();

        SetIntensity(0f);
        SetMode(Mode.Rising);
        return true;
    }

    // 흩어지며 꺼진다
    public void Disperse()
    {
        if (_mode == Mode.Hidden || _mode == Mode.Dispersing)
            return;

        if (_disperseBurst != null)
            _disperseBurst.Emit(_disperseBurstCount);

        SetMode(Mode.Dispersing);
        Dispersed?.Invoke();
    }

    // 연출이 빛무리를 다른 곳에 데려다 둘 때 부른다 (보스 등장 연출에서 걸어가는 대역 옆 등). groundPosition 위로 뜨는 높이만큼 띄운다.
    // 매 프레임 불러 따라가게 할 수 있고, 그만 부르면 그 자리에서 원래 움직임(앞서 날기 · 흩어짐)을 이어 간다
    public void MoveTo(Vector3 groundPosition)
    {
        if (_mode == Mode.Hidden)
            return;

        _basePosition = groundPosition + Vector3.up * _height;
        transform.position = _basePosition + GetHoverOffset();
    }

    // MoveTo 와 같지만, 원래 자리에 남아 있던 빛 알갱이(흩어지는 알갱이 포함)를 모두 지우고 새 자리에서 다시 뿜는다.
    // 연출이 화면을 가린 동안 멀리 옮길 때 쓴다 (원래 자리에서 사라지는 모습이 보이지 않게)
    public void Teleport(Vector3 groundPosition)
    {
        if (_mode == Mode.Hidden)
            return;

        MoveTo(groundPosition);

        foreach (ParticleSystem particle in _particles)
        {
            if (particle != null)
                particle.Clear(true);
        }

        if (_disperseBurst != null)
            _disperseBurst.Clear(true);
    }

    // 연출 없이 바로 없앤다 (플레이어 사망 등)
    public void Hide()
    {
        SetMode(Mode.Hidden);
        SetIntensity(0f);
        foreach (ParticleSystem particle in _particles)
        {
            if (particle != null)
                particle.Clear(true);
        }

        if (_disperseBurst != null)
            _disperseBurst.Clear(true);

        gameObject.SetActive(false);
    }

    private void Update()
    {
        _modeTime += Time.deltaTime;
        float deltaTime = Time.deltaTime;

        switch (_mode)
        {
            case Mode.Rising:
                UpdateRising();
                break;
            case Mode.Leading:
                UpdateLeading(deltaTime);
                break;
            case Mode.Approaching:
                UpdateApproaching(deltaTime);
                break;
            case Mode.Dispersing:
                UpdateDispersing();
                return;
            default:
                return;
        }

        transform.position = _basePosition + GetHoverOffset();
    }

    private void UpdateRising()
    {
        float t = Progress(_modeTime, _riseDuration);
        _basePosition = Vector3.Lerp(_riseStart, _riseEnd, EaseOut(t));
        SetIntensity(t);

        if (t >= 1f)
            SetMode(Mode.Leading);
    }

    private void UpdateLeading(float deltaTime)
    {
        if (_player == null)
            return;

        float playerPosition = ProjectOnPath(_player.position, out float offPath);

        // 플레이어가 아직 오지 않았으면 시작 자리에서 맴돌며 기다린다
        if (!_hasPlayerJoined)
        {
            if (Vector3.Distance(_player.position, _basePosition) > _leadDistance + 1f)
                return;

            _hasPlayerJoined = true;
        }

        if (playerPosition >= _length - _arriveDistance && offPath <= _offPathDistance)
        {
            Disperse();
            return;
        }

        bool isOffPath = offPath > _offPathDistance;
        bool isBacktracking = _pathPosition - playerPosition > _backtrackDistance;
        if (isOffPath || isBacktracking)
        {
            _approachMinPosition = playerPosition;
            SetMode(Mode.Approaching);
            return;
        }

        // 가려는 곳은 앞으로만 간다. 플레이어가 조금 물러서도 따라가지 않고 기다린다 (많이 물러서면 다가가기)
        _targetPosition = Mathf.Max(_targetPosition, Mathf.Min(playerPosition + _leadDistance, _length));

        bool isBehind = _targetPosition - _pathPosition > _catchUpGap || playerPosition > _pathPosition;
        float speed = isBehind ? _catchUpSpeed : _speed;
        _pathPosition = Mathf.MoveTowards(_pathPosition, _targetPosition, speed * deltaTime);

        // 다가가기에서 돌아올 때도 길 위로 부드럽게 돌아온다
        _basePosition = Vector3.MoveTowards(_basePosition, PointAt(_pathPosition), _catchUpSpeed * deltaTime);
    }

    private void UpdateApproaching(float deltaTime)
    {
        if (_player == null)
            return;

        float playerPosition = ProjectOnPath(_player.position, out float offPath);
        _approachMinPosition = Mathf.Min(_approachMinPosition, playerPosition);

        // 길 위에서 다시 앞으로 걷기 시작하면 다시 앞선다
        bool isOnPath = offPath < _backOnPathDistance;
        if (isOnPath && playerPosition >= _approachMinPosition + _resumeDistance)
        {
            SetMode(Mode.Leading);
            return;
        }

        Vector3 playerPoint = _player.position;
        Vector3 waitPoint;
        if (isOnPath)
        {
            // 되돌아가는 중: 플레이어 바로 앞 길 위 (가야 할 쪽)
            waitPoint = PointAt(Mathf.Min(playerPosition + _approachDistance, _length));
        }
        else
        {
            // 다른 길: 플레이어에서 길 쪽으로 조금 떨어진 곳 (어느 쪽으로 돌아가야 하는지 보이게)
            Vector3 toPath = PointAt(playerPosition) - playerPoint;
            toPath.y = 0f;
            Vector3 direction = toPath.sqrMagnitude > Mathf.Epsilon ? toPath.normalized : Vector3.zero;
            waitPoint = playerPoint + direction * _approachDistance + Vector3.up * _height;
        }

        // 다시 앞설 때 그 자리에서 이어 가도록 길 위 위치를 플레이어 곁으로 옮겨 둔다
        _pathPosition = Mathf.Min(playerPosition + _approachDistance, _length);
        _targetPosition = _pathPosition;

        bool isFar = Vector3.Distance(_basePosition, waitPoint) > _approachDistance + 3f;
        _basePosition = Vector3.MoveTowards(_basePosition, waitPoint, (isFar ? _catchUpSpeed : _speed) * deltaTime);
    }

    private void UpdateDispersing()
    {
        float t = Progress(_modeTime, _disperseDuration);
        SetIntensity(1f - t);

        if (t >= 1f)
            Hide();
    }

    private void SetMode(Mode mode)
    {
        _mode = mode;
        _modeTime = 0f;
    }

    // 파티클 방출량과 불빛 세기를 함께 조절한다 (0~1)
    private void SetIntensity(float intensity)
    {
        if (!_isInitialized)
            return;

        for (int i = 0; i < _particles.Length; i++)
        {
            if (_particles[i] == null)
                continue;

            ParticleSystem.EmissionModule emission = _particles[i].emission;
            emission.rateOverTimeMultiplier = _baseRates[i] * intensity;
        }

        if (_light != null)
        {
            _light.intensity = _baseLightIntensity * intensity;
            _light.enabled = intensity > 0f;
        }
    }

    private Vector3 GetHoverOffset()
    {
        float time = Time.time;
        float angle = time * _hoverSpeed;
        return new Vector3(Mathf.Cos(angle) * _hoverRadius, Mathf.Sin(time * _bobSpeed) * _bobHeight, Mathf.Sin(angle) * _hoverRadius);
    }

    private void Initialize()
    {
        if (_isInitialized)
            return;

        if (_particles == null)
            _particles = new ParticleSystem[0];

        _baseRates = new float[_particles.Length];
        for (int i = 0; i < _particles.Length; i++)
            _baseRates[i] = _particles[i] != null ? _particles[i].emission.rateOverTimeMultiplier : 0f;

        if (_light != null)
            _baseLightIntensity = _light.intensity;

        _isInitialized = true;
    }

    // ---------------- 길 계산 ----------------

    private void BuildPath(GuideRoute route)
    {
        int count = route.PointCount;
        _path = new Vector3[count];
        _distances = new float[count];

        for (int i = 0; i < count; i++)
        {
            _path[i] = route.GetPoint(i) + Vector3.up * _height;
            _distances[i] = i == 0 ? 0f : _distances[i - 1] + Vector3.Distance(_path[i - 1], _path[i]);
        }

        _length = _distances[count - 1];
    }

    // 첫 점부터 distance만큼 간 길 위의 점
    private Vector3 PointAt(float distance)
    {
        if (distance <= 0f)
            return _path[0];

        for (int i = 1; i < _path.Length; i++)
        {
            if (distance > _distances[i])
                continue;

            float segment = _distances[i] - _distances[i - 1];
            float t = segment > 0f ? (distance - _distances[i - 1]) / segment : 0f;
            return Vector3.Lerp(_path[i - 1], _path[i], t);
        }

        return _path[_path.Length - 1];
    }

    // 위에서 봤을 때 position과 가장 가까운 길 위의 점까지 첫 점부터 잰 길이. offPath: 그 점까지의 거리
    private float ProjectOnPath(Vector3 position, out float offPath)
    {
        float bestDistance = 0f;
        float bestSqr = float.MaxValue;

        for (int i = 1; i < _path.Length; i++)
        {
            Vector3 from = _path[i - 1];
            Vector3 to = _path[i];
            var segment = new Vector2(to.x - from.x, to.z - from.z);
            var toPosition = new Vector2(position.x - from.x, position.z - from.z);

            float lengthSqr = segment.sqrMagnitude;
            float t = lengthSqr > 0f ? Mathf.Clamp01(Vector2.Dot(toPosition, segment) / lengthSqr) : 0f;
            float sqr = (toPosition - segment * t).sqrMagnitude;
            if (sqr >= bestSqr)
                continue;

            bestSqr = sqr;
            bestDistance = Mathf.Lerp(_distances[i - 1], _distances[i], t);
        }

        offPath = Mathf.Sqrt(bestSqr);
        return bestDistance;
    }

    private static float Progress(float elapsed, float duration)
    {
        return duration > 0f ? Mathf.Clamp01(elapsed / duration) : 1f;
    }

    private static float EaseOut(float t)
    {
        float inverse = 1f - t;
        return 1f - inverse * inverse * inverse;
    }
}
