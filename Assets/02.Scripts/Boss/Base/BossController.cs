using System;
using UnityEngine;

public class BossController : MonoBehaviour
{
    /// <summary>
    /// 보스 상태 목록
    /// </summary>
    private enum BossState
    {
        Idle,
        Chase,
        Combat,
        Dead
    }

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

    private void Awake()
    {
        _bossMove = GetComponent<BossMove>();
        _animator = GetComponent<Animator>();
    }

    private void Start()
    {
        _currentState = BossState.Chase;
    }

    private void Update()
    {
        ChangeState();
    }

    private void ChangeState()
    {
        switch (_currentState)
        {
            case BossState.Idle:
                {
                    break;
                }
            case BossState.Chase:
                {
                    Chase();
                    break;
                }
            case BossState.Combat:
                {
                    break;
                }
            case BossState.Dead:
                {
                    break;
                }
        }
    }

    private void Chase()
    {
        _bossMove.Move();
        _animator.SetBool("CanChase", true);

        if (_bossMove.Clockwise)
        {
            _animator.SetBool("IsMoveClockwise", true);
        }
        else
        {
            _animator.SetBool("IsMoveClockwise", false);
        }
    }
}