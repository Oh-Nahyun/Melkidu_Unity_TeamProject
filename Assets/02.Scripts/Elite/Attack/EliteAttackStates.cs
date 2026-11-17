using System;
using System.Collections.Generic;
using UnityEngine;

// 공격 데이터와 애니메이터 공격 상태(트리거)를 잇고, 지금 재생 중인 공격을 찾는다.
public class EliteAttackStates
{
    private readonly Animator _animator;
    private readonly int[] _stateHashes;
    private readonly Dictionary<int, EliteAttackData> _attackByState = new Dictionary<int, EliteAttackData>();

    public EliteAttackStates(EliteAttackData[] attacks, Animator animator)
    {
        _animator = animator;
        _stateHashes = attacks != null ? new int[attacks.Length] : Array.Empty<int>();

        for (int i = 0; i < _stateHashes.Length; i++)
        {
            EliteAttackData attack = attacks[i];
            if (attack == null || string.IsNullOrEmpty(attack.StateName))
            {
                continue;
            }

            _stateHashes[i] = Animator.StringToHash(attack.StateName);
            _attackByState[_stateHashes[i]] = attack;
        }
    }

    public int GetStateHash(int index)
    {
        return index >= 0 && index < _stateHashes.Length ? _stateHashes[index] : 0;
    }

    // 전환 중이면 다음 상태도 본다. 공격 상태가 아니면 null.
    public EliteAttackData Resolve(out int stateHash)
    {
        stateHash = 0;
        if (_animator == null)
        {
            return null;
        }

        AnimatorStateInfo current = _animator.GetCurrentAnimatorStateInfo(0);
        if (_attackByState.TryGetValue(current.shortNameHash, out EliteAttackData attack))
        {
            stateHash = current.shortNameHash;
            return attack;
        }

        if (_animator.IsInTransition(0))
        {
            AnimatorStateInfo next = _animator.GetNextAnimatorStateInfo(0);
            if (_attackByState.TryGetValue(next.shortNameHash, out attack))
            {
                stateHash = next.shortNameHash;
                return attack;
            }
        }

        return null;
    }

    // 판정 창이 열린 공격 상태에서 벗어났는지. 전환 중에는 판단하지 않는다.
    public bool HasLeftState(int stateHash)
    {
        if (_animator == null || _animator.IsInTransition(0))
        {
            return false;
        }

        return _animator.GetCurrentAnimatorStateInfo(0).shortNameHash != stateHash;
    }
}
