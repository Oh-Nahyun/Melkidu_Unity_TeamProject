using UnityEngine;

// 일반 몬스터가 넉백될 때 소리를 재생한다. NormalMonsterAI의 Knockback 상태가 밀려나기를 시작할 때 호출한다.
// 넉백 공격에 맞을 때와 근처 잡몹이 패링당해 밀쳐질 때 모두 같은 상태를 거친다.
// 여러 마리가 한꺼번에 밀려날 때 겹치는 개수는 SoundCue의 최대 동시 재생 수로 제한한다.
public class NormalMonsterKnockbackSound : MonoBehaviour
{
    [Tooltip("넉백될 때 몬스터 위치에서 재생하는 소리. 비워 두면 재생하지 않는다")]
    [SerializeField]
    private SoundCue _knockbackCue;

    // 짧은 소리라 풀로 돌아가도 끝까지 들리도록 핸들을 보관하지 않는다.
    public void Play()
    {
        if (_knockbackCue == null || SoundManager.Instance == null)
            return;

        SoundManager.Instance.Play(_knockbackCue, transform.position);
    }
}
