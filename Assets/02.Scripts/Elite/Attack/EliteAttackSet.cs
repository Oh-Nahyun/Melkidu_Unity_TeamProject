using UnityEngine;

// 엘리트 공격 목록과 일반/격노 공격 풀 설정.
// 공격마다 UseInNormal / UseInRage 체크로 어느 상태의 풀에 넣을지, Parryable 체크로 패링 가능 여부를 정한다.
// 각 공격은 StateName 으로 애니메이터의 Attacks 상태(Attack1 ~ AttackN)와 연결된다.
[CreateAssetMenu(fileName = "EliteAttackSet", menuName = "Scriptable Objects/EliteAttackSet")]
public class EliteAttackSet : ScriptableObject
{
    [SerializeField]
    private EliteAttack.AttackData[] _attacks = EliteAttackDefaults.CreateDefaults();

    public int Count => _attacks != null ? _attacks.Length : 0;

    public EliteAttack.AttackData Get(int index)
    {
        if (_attacks == null || index < 0 || index >= _attacks.Length)
        {
            return null;
        }

        return _attacks[index];
    }

    // 공격 범위를 기획 기본값으로 되돌린다. 풀 체크와 패링 여부도 기본값으로 돌아간다.
    [ContextMenu("기획 기본값 적용 (공격 범위)")]
    private void ApplyDesignDefaults()
    {
        _attacks = EliteAttackDefaults.CreateDefaults();
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
        Debug.Log("[EliteAttackSet] 공격 범위를 기획 기본값으로 바꿨습니다.", this);
    }
}
