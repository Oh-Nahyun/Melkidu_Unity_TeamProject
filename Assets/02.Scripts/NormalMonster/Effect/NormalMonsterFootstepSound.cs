using UnityEngine;

// 일반 몬스터의 발소리를 낸다. 걷기·달리기 클립의 발 닿는 프레임 이벤트를 NormalMonsterAnimationEventRelay가 넘겨준다.
// 클립 선택(직전 클립 반복 방지)과 동시 재생 수 제한은 발소리 SoundCue 설정이 맡는다.
public class NormalMonsterFootstepSound : MonoBehaviour
{
    [Tooltip("발이 땅에 닿을 때 재생하는 발소리. 클립이 여러 개면 직전 클립을 빼고 무작위로 고른다. 비워 두면 소리 없이 걷는다")]
    [SerializeField]
    private SoundCue _footstepCue;

    [Tooltip("같은 몬스터의 발소리 사이 최소 간격(초). 걷기와 달리기가 섞일 때 두 클립의 이벤트가 겹쳐 두 번 울리는 것을 막는다")]
    [SerializeField, Min(0f)]
    private float _minInterval = 0.15f;

    private float _lastPlayTime = float.NegativeInfinity;

    // 풀에서 다시 꺼냈을 때 이전 기록 때문에 첫 발소리가 빠지지 않게 한다.
    private void OnEnable()
    {
        _lastPlayTime = float.NegativeInfinity;
    }

    // 발 닿는 애니메이션 이벤트에서 호출한다. 몬스터 발밑(루트 위치)에서 재생한다.
    public void PlayFootstep()
    {
        if (_footstepCue == null || SoundManager.Instance == null)
            return;

        if (Time.time - _lastPlayTime < _minInterval)
            return;

        _lastPlayTime = Time.time;
        SoundManager.Instance.Play(_footstepCue, transform.position);
    }
}
