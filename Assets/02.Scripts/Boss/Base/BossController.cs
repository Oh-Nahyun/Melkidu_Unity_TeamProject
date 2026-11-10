using System;
using System.Collections;
using UnityEngine;
using Random = UnityEngine.Random;

public class BossController : MonoBehaviour
{
    [Header("스폰 후 대기 시간")]
    [SerializeField] private float _afterSpawnWaitTime = 5f;

    /// <summary>
    /// 보스 현재 상태
    /// </summary>
    private BossState _currentState;

    /// <summary>
    /// 보스 이동 클래스
    /// </summary>
    private BossMove _bossMove;

    /// <summary>
    /// 보스 애니메이터
    /// </summary>
    private Animator _animator;

    /// <summary>
    /// 보스 스폰 시 실행되는 코루틴
    /// </summary>
    private Coroutine _spawnCoroutine;

    /// <summary>
    /// 보스 애니메이터 파라미터
    /// </summary>
    private static readonly int CanChaseHash = Animator.StringToHash("CanChase");

    private static readonly int IsMoveClockwiseHash = Animator.StringToHash("IsMoveClockwise");

    private static readonly int UseDashHash = Animator.StringToHash("UseDash");

    private void Awake()
    {
        _bossMove = GetComponent<BossMove>();
        _animator = GetComponent<Animator>();
    }

    private void Start()
    {
        _currentState = BossState.Spawn;
        Spawn();
    }

    private void Update()
    {
        ChangeState();
    }

    private void ChangeState()
    {
        switch (_currentState)
        {
            case BossState.Spawn:
                {
                    break;
                }
            case BossState.Combat:
                {
                    Combat();
                    break;
                }
            case BossState.Groggy:
                {
                    break;
                }
            case BossState.PhaseTransition:
                {
                    break;
                }
            case BossState.Dead:
                {
                    break;
                }
        }
    }

    private void Spawn()
    {
        // TODO : 등장 연출

        if (_spawnCoroutine != null)
        {
            StopCoroutine(_spawnCoroutine);
        }

        _spawnCoroutine = StartCoroutine(WaitSecondsCoroutine());
    }

    private IEnumerator WaitSecondsCoroutine()
    {
        yield return new WaitForSeconds(_afterSpawnWaitTime);

        _currentState = BossState.Combat;
        _spawnCoroutine = null;
    }

    private void Combat()
    {
        Chase(); // TODO : 테스트용이므로 추후 삭제
        // TODO : 패턴 선택 및 실행
    }

    private void Chase()
    {
        _bossMove.Walk();
        _animator.SetBool(CanChaseHash, true);
        _animator.SetBool(IsMoveClockwiseHash, _bossMove.Clockwise);
    }

    // private void Dash()
    // {
    //     _bossMove.Dash();
    //     _animator.SetTrigger(UseDashHash);
    // }
}