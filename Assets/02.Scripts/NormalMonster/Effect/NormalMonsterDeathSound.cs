using UnityEngine;

// 일반 몬스터가 죽을 때 사망음을 재생한다. NormalMonsterAI의 Dead 상태가 들어갈 때 호출한다.
// 공격에 맞아 죽든, 구역 정리로 체력이 0이 되든 모두 Dead 상태를 거치므로 한 번씩 재생된다.
public class NormalMonsterDeathSound : MonoBehaviour
{
    [Tooltip("죽을 때 몬스터 위치에서 재생하는 소리. 비워 두면 재생하지 않는다")]
    [SerializeField]
    private SoundCue _deathCue;

    // 디졸브가 끝나 풀로 돌아가도 끝까지 들리도록 핸들을 보관하지 않는다.
    public void Play()
    {
        if (_deathCue == null || SoundManager.Instance == null)
            return;

        SoundManager.Instance.Play(_deathCue, transform.position);
    }
}
