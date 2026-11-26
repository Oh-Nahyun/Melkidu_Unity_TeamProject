using System;
using UnityEngine;

// 일반 몬스터의 상태 패턴 AI. 상태 머신과 9개 상태를 소유하고, 외부와 각 상태의 전환 요청을 검사한다.
// 상태 머신은 공개하지 않는다. 모든 전환은 ChangeState(NormalMonsterStateType)를 거쳐야 아래 검사를 우회하지 못한다.
// 실제 이동은 NormalMonsterMove, 회전은 NormalMonsterFacing, 공격은 NormalMonsterAttack, Animator 제어는 NormalMonsterAnimation이 담당한다.
// 사망 뒤 풀 반환은 기존 흐름(사망 애니메이션 이벤트 → EnemyDissolve → MonsterPool)을 그대로 쓴다.
[RequireComponent(typeof(NormalMonster))]
[RequireComponent(typeof(NormalMonsterAnimation))]
[RequireComponent(typeof(NormalMonsterMove))]
[RequireComponent(typeof(NormalMonsterFacing))]
[RequireComponent(typeof(NormalMonsterAttack))]
[RequireComponent(typeof(ParryStack))]
public class NormalMonsterAI : MonoBehaviour
{
    // 활성화할 때마다 처음 들어가는 상태. 씬에 직접 배치한 몬스터도 소환 모션부터 시작한다.
    private const NormalMonsterStateType InitialStateType = NormalMonsterStateType.Spawn;

    // 타깃으로 삼을 레이어. 플레이어만 찾는다.
    private const int TargetLayerMask = 1 << Layers.Player;

    // 넉백 방향 벡터가 이보다 짧으면 방향을 알 수 없는 것으로 본다.
    private const float MinDirectionSqrMagnitude = 0.0001f;

    // 플레이어는 한 명이므로 탐지 결과는 하나만 받는다.
    private const int DetectBufferSize = 1;

    // 탐지할 때마다 배열을 새로 만들지 않도록 재사용한다.
    private readonly Collider[] _detectBuffer = new Collider[DetectBufferSize];

    private NormalMonster _monster;
    private NormalMonsterAnimation _animation;
    private NormalMonsterMove _move;
    private NormalMonsterFacing _facing;
    private NormalMonsterAttack _attack;
    private ParryStack _parryStack;

    // 웨이브에 사망을 알리는 컴포넌트. 웨이브 밖(테스트 씬 배치 등)에서 쓰면 없을 수 있다.
    private WaveMember _waveMember;

    // 사망음을 내는 컴포넌트. 없으면 소리 없이 죽는다.
    private NormalMonsterDeathSound _deathSound;

    // 넉백 소리를 내는 컴포넌트. 없으면 소리 없이 밀려난다.
    private NormalMonsterKnockbackSound _knockbackSound;

    // 넉백 연출(몸 섬광·흙먼지)을 내는 컴포넌트. 없으면 연출 없이 밀려난다.
    private NormalMonsterKnockbackEffect _knockbackEffect;

    // 소환 지점에서 청록 빛기둥을 솟게 하는 컴포넌트. 없으면 기둥 없이 등장한다.
    private NormalMonsterSpawnPillar _spawnPillar;

    // 밀쳐내기 파형이 이 몬스터에 닿을 때까지 기다리는 밀쳐내기. NotifyPushed가 넣고 Update가 시각이 되면 넉백한다.
    private bool _hasPendingPush;
    private Vector3 _pendingPushDirection;
    private float _pendingPushDistance;
    private float _pendingPushTime;

    // 소환 모션이 끝난 뒤 공격하지 않고 기다리는 시간(초). 스폰한 쪽(BattleZone)이 넣는다. 기본 0.
    private float _postSpawnAttackDelay;

    // 이 시각 전에는 공격을 시작하지 않는다.
    private float _attackBlockedUntil;

    // 공격 차례·포위 슬롯·밀쳐내기를 나눠 주는 씬 관리자. 켜질 때 등록하고 꺼질 때 해제한다.
    // 씬에 없으면 null이고, 그때는 토큰 없이 바로 공격한다(예전 동작).
    private AttackManager _attackManager;

    // 추적·공격 대상. TryFindTarget이 찾아 넣고, 비활성화될 때 비운다.
    private Transform _target;

    private NormalMonsterStateMachine _stateMachine;

    private NormalMonsterIdleState _idleState;
    private NormalMonsterChaseState _chaseState;
    private NormalMonsterSurroundState _surroundState;
    private NormalMonsterAttackState _attackState;
    private NormalMonsterHitState _hitState;
    private NormalMonsterGroggyState _groggyState;
    private NormalMonsterKnockbackState _knockbackState;
    private NormalMonsterDeadState _deadState;
    private NormalMonsterSpawnState _spawnState;

    private NormalMonsterStateType _currentStateType;

    // 피격 경직 시간과 무한 경직 방지(연속 경직 → 경직 면역)를 관리한다.
    private NormalMonsterStagger _stagger;

    // OnEnable에서 켜고 첫 Update에서 초기 상태로 들어간다.
    // 그 전에 유효한 전환이 성공하면 끈다. 예약된 초기 상태가 그 전환을 덮어쓰지 않게 하기 위해서다.
    private bool _isInitialStatePending;

    // 현재 상태가 있으면 true. 첫 Update 전이거나 비활성화된 뒤에는 false다.
    public bool HasCurrentState => _stateMachine != null && _stateMachine.CurrentState != null;

    // 현재 상태 종류. HasCurrentState가 true일 때만 의미가 있다.
    public NormalMonsterStateType CurrentStateType => _currentStateType;

    // 아래 프로퍼티는 상태 클래스가 쓴다. 상태는 애니메이션·이동·회전·공격 컴포넌트와 타깃, 기획 수치를 이 클래스를 통해서만 얻는다.
    public NormalMonsterAnimation Animation => _animation;
    public NormalMonsterMove Move => _move;
    public NormalMonsterFacing Facing => _facing;
    public NormalMonsterAttack Attack => _attack;
    public NormalMonsterStagger Stagger => _stagger;
    public NormalMonsterStat Stat => _monster.Stat;
    public Transform Target => _target;

    // 타깃이 있고 씬에서 활성 상태면 true. 타깃이 파괴되거나 꺼지면 false다.
    public bool HasTarget => _target != null && _target.gameObject.activeInHierarchy;

    // 타깃이 탐지 거리 안에 있으면 true. 높이 차이는 빼고 수평 거리로 잰다.
    // Chase 상태가 걸어서 다가갈지(밖) 달려서 쫓을지(안) 정하는 데 쓴다.
    public bool IsTargetInDetectionRange
    {
        get
        {
            if (!HasTarget)
                return false;

            Vector3 toTarget = _target.position - transform.position;
            toTarget.y = 0f;

            float detectionRange = _monster.Stat.DetectionRange;
            return toTarget.sqrMagnitude <= detectionRange * detectionRange;
        }
    }

    // 패링 누적으로 그로기 중이면 true. 남은 시간은 ParryStack이 관리한다.
    public bool IsGroggy => _parryStack.IsGroggy;

    // 공격 금지 시간(소환 직후·넉백 직후) 중이면 true. Chase·Surround 상태가 공격으로 넘어가기 전에 확인한다.
    public bool IsAttackBlocked => Time.time < _attackBlockedUntil;

    // 소환 모션이 끝난 뒤 공격하지 않을 시간(초)을 정한다. 풀에서 꺼낸 직후 스폰한 쪽이 호출한다.
    // 풀에서 다시 꺼내면 OnEnable에서 0으로 돌아가므로 매번 넣어야 한다.
    public void SetPostSpawnAttackDelay(float seconds)
    {
        _postSpawnAttackDelay = Mathf.Max(0f, seconds);
    }

    // 소환 모션이 끝났을 때 Spawn 상태가 호출한다. 이때부터 공격 금지 시간을 센다.
    public void BeginPostSpawnAttackDelay()
    {
        _attackBlockedUntil = Time.time + _postSpawnAttackDelay;
    }

    // 지금부터 seconds(초) 동안 공격을 시작하지 않는다. 이미 더 긴 공격 금지 시간이 남아 있으면 그대로 둔다.
    // 넉백이 끝났을 때 Knockback 상태가 호출한다.
    public void BlockAttackFor(float seconds)
    {
        _attackBlockedUntil = Mathf.Max(_attackBlockedUntil, Time.time + seconds);
    }

    // 공격 토큰을 가지고 있으면 true. AttackManager가 없으면 늘 공격할 수 있으므로 true다.
    public bool HasAttackToken => _attackManager == null || _attackManager.HasToken(this);

    // 공격 토큰을 요청한다. 받으면(또는 이미 있으면) true. 못 받으면 AttackManager의 대기열에 선다.
    public bool TryAcquireAttackToken()
    {
        return _attackManager == null || _attackManager.RequestAttack(this);
    }

    // 공격 토큰을 반납하고 대기열에서도 빠진다. 이미 반납했으면 아무 일도 없다.
    // Attack 상태 Exit와, Chase·Attack이 아닌 상태로 바뀔 때(ChangeState) 호출된다.
    public void ReleaseAttackToken()
    {
        if (_attackManager != null)
        {
            _attackManager.ReleaseAttack(this);
        }
    }

    // 대기열에서만 빠진다. 토큰은 그대로 둔다. Surround 상태를 나갈 때 호출한다.
    public void WithdrawAttackRequest()
    {
        if (_attackManager != null)
        {
            _attackManager.WithdrawRequest(this);
        }
    }

    // 이 몬스터가 맴돌 포위 슬롯 위치. AttackManager가 없으면 지금 위치(제자리)다.
    public Vector3 GetSurroundPosition()
    {
        return _attackManager != null ? _attackManager.GetSurroundPosition(this) : transform.position;
    }

    // 포위 슬롯을 돌려준다. Surround 상태를 나갈 때 호출한다.
    public void LeaveSurround()
    {
        if (_attackManager != null)
        {
            _attackManager.LeaveSurround(this);
        }
    }

    // 타깃이 수평 거리 distance(m) 안에 있으면 true. 타깃이 없으면 false.
    public bool IsTargetWithin(float distance)
    {
        if (!HasTarget)
            return false;

        Vector3 toTarget = _target.position - transform.position;
        toTarget.y = 0f;
        return toTarget.sqrMagnitude <= distance * distance;
    }

    // 사망한 순간 발생한다. Dead 상태에 들어갈 때(ReportDeathToWave) 한 생애에 한 번 호출된다.
    // 처치 알림(KillBroadcaster)처럼 웨이브 밖에서 잡몹 사망을 받아야 하는 쪽이 구독한다.
    public event Action Died;

    // 사망을 알린다. Dead 상태가 들어갈 때 호출한다. 웨이브에는 WaveMember가 한 번만 알리게 막는다.
    public void ReportDeathToWave()
    {
        Died?.Invoke();

        if (_waveMember != null)
        {
            _waveMember.NotifyDied();
        }
    }

    // 사망음을 낸다. Dead 상태가 들어갈 때 호출한다.
    public void PlayDeathSound()
    {
        if (_deathSound != null)
        {
            _deathSound.Play();
        }
    }

    // 넉백 소리를 낸다. Knockback 상태가 밀려나기를 (다시) 시작할 때 호출한다.
    public void PlayKnockbackSound()
    {
        if (_knockbackSound != null)
        {
            _knockbackSound.Play();
        }
    }

    // 넉백 연출을 시작한다. Knockback 상태가 direction 쪽으로 밀려나기를 (다시) 시작할 때 호출한다.
    public void PlayKnockbackEffect(Vector3 direction)
    {
        if (_knockbackEffect != null)
        {
            _knockbackEffect.Play(direction);
        }
    }

    // 소환 지점에서 빛기둥을 솟게 한다. Spawn 상태가 들어갈 때 호출한다.
    public void PlaySpawnPillar()
    {
        if (_spawnPillar != null)
        {
            _spawnPillar.Play();
        }
    }

    private void Awake()
    {
        _monster = GetComponent<NormalMonster>();
        _animation = GetComponent<NormalMonsterAnimation>();
        _move = GetComponent<NormalMonsterMove>();
        _facing = GetComponent<NormalMonsterFacing>();
        _attack = GetComponent<NormalMonsterAttack>();
        _parryStack = GetComponent<ParryStack>();
        _waveMember = GetComponent<WaveMember>();
        _deathSound = GetComponent<NormalMonsterDeathSound>();
        _knockbackSound = GetComponent<NormalMonsterKnockbackSound>();
        _knockbackEffect = GetComponent<NormalMonsterKnockbackEffect>();
        _spawnPillar = GetComponent<NormalMonsterSpawnPillar>();

        // 상태 인스턴스는 여기서 한 번만 만들고, 풀에서 다시 꺼내도 재사용한다.
        _stateMachine = new NormalMonsterStateMachine();

        _idleState = new NormalMonsterIdleState(this);
        _chaseState = new NormalMonsterChaseState(this);
        _surroundState = new NormalMonsterSurroundState(this);
        _attackState = new NormalMonsterAttackState(this);
        _hitState = new NormalMonsterHitState(this);
        _groggyState = new NormalMonsterGroggyState(this);
        _knockbackState = new NormalMonsterKnockbackState(this);
        _deadState = new NormalMonsterDeadState(this);
        _spawnState = new NormalMonsterSpawnState(this);

        _stagger = new NormalMonsterStagger(_monster.Stat);
    }

    // 풀에서 다시 꺼낼 때도 호출된다. 이전 Dead 상태는 OnDisable에서 이미 비웠으므로 초기 상태로 다시 시작한다.
    // 다른 컴포넌트의 Awake·OnEnable이 먼저 실행될지 나중에 실행될지 모르므로 여기서는 예약만 한다.
    private void OnEnable()
    {
        _isInitialStatePending = true;

        // 이전 생애의 연속 경직 기록과 경직 면역이 남지 않게 한다.
        _stagger.Reset();

        // 이전 생애의 공격 금지 설정이 남지 않게 한다. 스폰한 쪽이 꺼낸 뒤 다시 넣는다.
        _postSpawnAttackDelay = 0f;
        _attackBlockedUntil = 0f;
        _hasPendingPush = false;

        TryRegisterToAttackManager();
    }

    private void OnDisable()
    {
        _isInitialStatePending = false;
        _hasPendingPush = false;
        _stateMachine.Clear();

        // 풀로 돌아가면 토큰·대기열·슬롯을 모두 반납한다. 관리자가 먼저 파괴됐으면 할 일이 없다.
        if (_attackManager != null)
        {
            _attackManager.Unregister(this);
            _attackManager = null;
        }

        // 풀에서 다시 꺼냈을 때 이전 타깃을 그대로 쫓지 않고 다시 찾게 한다.
        _target = null;
    }

    private void Update()
    {
        // 씬에 직접 배치한 몬스터는 AttackManager보다 먼저 켜질 수 있어 등록될 때까지 다시 시도한다.
        if (_attackManager == null)
        {
            TryRegisterToAttackManager();
        }

        if (_isInitialStatePending)
        {
            // ChangeState가 성공하면 예약 플래그도 끈다.
            ChangeState(InitialStateType);
        }

        ApplyForcedTransitions();
        UpdatePendingPush();
        _stateMachine.Tick(Time.deltaTime);
    }

    // 거리와 상관없이 플레이어를 찾아 타깃으로 삼는다. 찾으면 true를 돌려준다.
    // 탐지 거리는 여기서 보지 않는다. 멀리 있어도 다가가야 하므로, 탐지 거리는 걷기·달리기를 가르는 데만 쓴다.
    // 물리 탐색이므로 매 프레임 부르지 않는다. Idle 상태가 일정 간격으로 호출한다.
    public bool TryFindTarget()
    {
        int count = Physics.OverlapSphereNonAlloc(
            transform.position,
            Mathf.Infinity,
            _detectBuffer,
            TargetLayerMask,
            QueryTriggerInteraction.Ignore
        );
        if (count == 0)
            return false;

        _target = _detectBuffer[0].transform;
        return true;
    }

    // 소환 중이면 true. 소환 모션 동안에는 피해를 받지 않는다(NormalMonsterHealth가 확인).
    // 켜진 뒤 첫 Update 전에도 초기 상태가 Spawn으로 예약되어 있으면 소환 중으로 본다.
    public bool IsSpawning =>
        IsInState(NormalMonsterStateType.Spawn)
        || (_isInitialStatePending && InitialStateType == NormalMonsterStateType.Spawn);

    // 소환 연출을 바로 시작한다. MonsterPool이 몬스터를 꺼내 켠 직후에 호출한다.
    // 소환 모션이 끝날 때까지 Spawn 상태에 머물고, 끝나면 Idle로 가서 평소처럼 움직인다.
    // 초기 상태가 Spawn이라 호출하지 않아도 첫 Update에서 소환이 시작되지만,
    // 풀에서 꺼낸 프레임에 바로 땅속 포즈가 보이도록 풀은 즉시 호출한다.
    public void BeginSpawn()
    {
        ChangeState(NormalMonsterStateType.Spawn);
    }

    // 피해를 받았다고 알린다. NormalMonsterHealth가 체력을 깎은 직후에 호출한다.
    // 반응 우선순위는 사망 > 소환 > 그로기 > 넉백 > 경직이다. 피해는 어느 경우든 이미 들어갔다.
    // - 죽었으면 Dead, 소환·그로기 중이면 반응하지 않는다. 그로기 중에는 넉백도 되지 않고 제자리에서 맞는다.
    // - 공격 예고·판정 중이면 무기가 공격을 끊는 종류(쌍검)일 때만 반응한다. 한손검이면 버티고 공격을 이어 간다.
    // - 넉백 공격이면 Knockback, 아니면 경직(Hit)한다. 넉백 중에 일반 공격을 맞으면 넉백을 그대로 이어 간다.
    public void NotifyDamaged(in DamageInfo damageInfo)
    {
        if (ApplyForcedTransitions())
            return;

        if (_attack.IsStriking && !_monster.Stat.ShouldInterruptTelegraph(damageInfo))
            return;

        if (damageInfo.Knockback != KnockbackType.None)
        {
            BeginKnockback(damageInfo);
            return;
        }

        if (IsInState(NormalMonsterStateType.Knockback))
            return;

        BeginStagger();
    }

    // 상태 전환을 요청한다. 전환에 성공하면 true를 돌려준다.
    // 다음 경우에는 거부한다.
    // - 이 컴포넌트가 활성 상태가 아닐 때
    // - 이미 Dead 상태일 때 (풀 재사용은 OnDisable·OnEnable로 다시 시작한다)
    // - Spawn 상태에서 Idle·Dead가 아닌 상태로 가려 할 때 (소환 모션 중에는 다른 행동을 하지 못한다)
    // - 지금과 같은 상태이거나 상태의 Enter·Exit 안에서 요청했을 때 (NormalMonsterStateMachine이 거부)
    public bool ChangeState(NormalMonsterStateType nextStateType)
    {
        if (!isActiveAndEnabled || _stateMachine == null)
            return false;

        if (IsInState(NormalMonsterStateType.Dead))
            return false;

        // 소환이 끝나면 Spawn 상태가 Idle로 보내고, 소환 중에 죽으면 Dead로 간다. 그 밖의 전환은 막는다.
        if (IsInState(NormalMonsterStateType.Spawn)
            && nextStateType != NormalMonsterStateType.Idle
            && nextStateType != NormalMonsterStateType.Dead)
        {
            return false;
        }

        INormalMonsterState nextState = GetState(nextStateType);
        if (nextState == null)
            return false;

        // 새 상태의 Enter에서 값을 읽어도 맞도록 종류를 먼저 바꾸고, 실패하면 되돌린다.
        NormalMonsterStateType previousStateType = _currentStateType;
        _currentStateType = nextStateType;

        if (!_stateMachine.ChangeState(nextState))
        {
            _currentStateType = previousStateType;
            return false;
        }

        _isInitialStatePending = false;

        // 토큰은 다가가 공격하는 동안(Chase·Attack)만 가진다. 피격·그로기·넉백·사망 등으로 빠지면 바로 반납한다.
        // 공격이 끝나 Idle로 가는 경우는 Attack 상태 Exit에서도 반납한다.
        if (nextStateType != NormalMonsterStateType.Chase && nextStateType != NormalMonsterStateType.Attack)
        {
            ReleaseAttackToken();
        }

        // 공격하러 나간 동안 비워 둔 포위 슬롯은 공격을 마치고 돌아오는 흐름(Idle → Chase → Surround)에서만 유지한다.
        // 피격·그로기·넉백·사망으로 빠지면 슬롯을 돌려줘 남은 몬스터가 그 자리를 메우게 한다.
        if (nextStateType == NormalMonsterStateType.Hit
            || nextStateType == NormalMonsterStateType.Groggy
            || nextStateType == NormalMonsterStateType.Knockback
            || nextStateType == NormalMonsterStateType.Dead)
        {
            LeaveSurround();
        }

        return true;
    }

    // 다른 잡몹이 패링당해 주변으로 밀려났다고 알린다. AttackManager.PushAround가 호출한다.
    // delay(초) 뒤, 밀쳐내기 파형이 이 몬스터에 닿는 순간 기존 Knockback 상태로 direction 쪽으로 distance(m)만큼 밀려난다. 피해는 없다.
    // 사망·소환·그로기 중이면 밀리지 않는다(NotifyDamaged와 같은 우선순위). 기다리는 사이 그렇게 되어도 밀리지 않는다.
    // 기다리는 중에 또 밀쳐지면 새 밀쳐내기로 바꾼다.
    public void NotifyPushed(Vector3 direction, float distance, float delay)
    {
        if (ApplyForcedTransitions())
            return;

        if (delay <= 0f)
        {
            _hasPendingPush = false;
            StartKnockback(direction, distance);
            return;
        }

        _hasPendingPush = true;
        _pendingPushDirection = direction;
        _pendingPushDistance = distance;
        _pendingPushTime = Time.time + delay;
    }

    // 기다리던 밀쳐내기의 시각이 되면 넉백한다. 그사이 사망·소환·그로기가 되었으면 버린다.
    private void UpdatePendingPush()
    {
        if (!_hasPendingPush || Time.time < _pendingPushTime)
            return;

        _hasPendingPush = false;
        if (ApplyForcedTransitions())
            return;

        StartKnockback(_pendingPushDirection, _pendingPushDistance);
    }

    private void TryRegisterToAttackManager()
    {
        AttackManager manager = AttackManager.Instance;
        if (manager == null || !manager.isActiveAndEnabled)
            return;

        _attackManager = manager;
        _attackManager.Register(this);
    }

    // 넉백 공격에 맞았을 때 공격 방향으로 밀려난다. 거리는 넉백 종류에 따라 NormalMonsterStat에서 정한다.
    // 경직 면역과 상관없이 넉백된다. 넉백 중에 또 넉백 공격을 맞으면 처음부터 다시 밀려난다.
    private void BeginKnockback(in DamageInfo damageInfo)
    {
        StartKnockback(damageInfo.HitDirection, _monster.Stat.GetKnockbackDistance(damageInfo.Knockback));
    }

    // Knockback 상태로 direction 쪽(수평)으로 distance(m)만큼 밀려난다. 이미 넉백 중이면 처음부터 다시 밀려난다.
    private void StartKnockback(Vector3 direction, float distance)
    {
        // 방향을 알 수 없으면 몬스터가 보는 반대쪽(뒤)으로 민다.
        direction.y = 0f;
        if (direction.sqrMagnitude < MinDirectionSqrMagnitude)
        {
            direction = -transform.forward;
        }

        _knockbackState.Prepare(direction, distance);
        if (!ChangeState(NormalMonsterStateType.Knockback) && IsInState(NormalMonsterStateType.Knockback))
        {
            _knockbackState.Restart();
        }
    }

    // 피격 경직을 시작한다. 경직 면역 중이면 피해만 받고 하던 행동을 이어 간다.
    // 이미 Hit 상태면 전환이 거부되므로 경직 시간을 다시 세고 피격 모션만 다시 재생한다.
    private void BeginStagger()
    {
        if (!_stagger.TryBegin(Time.time))
            return;

        if (ChangeState(NormalMonsterStateType.Hit))
            return;

        if (IsInState(NormalMonsterStateType.Hit))
        {
            _hitState.Restart();
            return;
        }

        // Hit 상태로 들어가지 못했으면 경직 기록만 남지 않게 바로 끝낸다.
        _stagger.End(Time.time);
    }

    // 어떤 상태에 있든 끊고 들어가는 전환을 처리한다. 우선순위는 사망 > 소환 > 그로기다.
    // 사망·소환·그로기에 해당하면 true를 돌려준다. 이때는 넉백·경직 같은 더 낮은 우선순위의 반응을 하지 않는다.
    // 이미 그 상태면 ChangeState가 거부하므로 매 프레임 불러도 다시 들어가지 않는다.
    private bool ApplyForcedTransitions()
    {
        if (_monster.IsDead)
        {
            ChangeState(NormalMonsterStateType.Dead);
            return true;
        }

        // 소환 모션 중에는 사망 말고는 끼어들지 못한다. 소환 상태로는 초기 상태와 BeginSpawn으로만 들어간다.
        if (IsInState(NormalMonsterStateType.Spawn))
            return true;

        if (_parryStack.IsGroggy)
        {
            ChangeState(NormalMonsterStateType.Groggy);
            return true;
        }

        return false;
    }

    // 지금 그 상태에 있으면 true. 첫 Update 전이거나 비활성화된 뒤에는 어떤 상태도 아니다.
    private bool IsInState(NormalMonsterStateType stateType)
    {
        return HasCurrentState && _currentStateType == stateType;
    }

    private INormalMonsterState GetState(NormalMonsterStateType stateType)
    {
        switch (stateType)
        {
            case NormalMonsterStateType.Spawn:
                return _spawnState;
            case NormalMonsterStateType.Idle:
                return _idleState;
            case NormalMonsterStateType.Chase:
                return _chaseState;
            case NormalMonsterStateType.Surround:
                return _surroundState;
            case NormalMonsterStateType.Attack:
                return _attackState;
            case NormalMonsterStateType.Hit:
                return _hitState;
            case NormalMonsterStateType.Groggy:
                return _groggyState;
            case NormalMonsterStateType.Knockback:
                return _knockbackState;
            case NormalMonsterStateType.Dead:
                return _deadState;
            default:
                Debug.LogError($"{nameof(NormalMonsterAI)}: 처리하지 않는 상태 종류입니다. ({stateType})", this);
                return null;
        }
    }
}
