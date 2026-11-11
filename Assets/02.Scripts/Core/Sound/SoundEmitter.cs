using UnityEngine;

// 애니메이션 이벤트로 소리를 내는 컴포넌트. 발소리·휘두르기처럼 프레임에 맞춰야 하는 소리에 쓴다.
// Animator와 같은 오브젝트에 붙이고, 이벤트의 Int 값에 _cues 인덱스를 넣는다.
public class SoundEmitter : MonoBehaviour
{
    [Tooltip("애니메이션 이벤트의 Int 값이 이 배열의 인덱스다")]
    [SerializeField]
    private SoundCue[] _cues;

    // 애니메이션 이벤트에서 호출한다. 이 오브젝트 위치에서 3D로 재생한다.
    public void PlaySound(int index)
    {
        if (!TryGetCue(index, out SoundCue cue))
            return;

        SoundManager.Instance.Play(cue, transform.position);
    }

    // 애니메이션 이벤트에서 호출한다. 2D UI 소리로 재생한다.
    public void PlaySoundUI(int index)
    {
        if (!TryGetCue(index, out SoundCue cue))
            return;

        SoundManager.Instance.PlayUI(cue);
    }

    // 잘못된 인덱스나 빈 칸이면 경고만 남기고 재생하지 않는다.
    private bool TryGetCue(int index, out SoundCue cue)
    {
        cue = null;

        if (SoundManager.Instance == null)
        {
            Debug.LogWarning($"{nameof(SoundEmitter)}({name}): SoundManager가 없어 재생하지 않습니다.", this);
            return false;
        }

        if (_cues == null || index < 0 || index >= _cues.Length)
        {
            int length = _cues != null ? _cues.Length : 0;
            Debug.LogWarning($"{nameof(SoundEmitter)}({name}): 인덱스 {index}가 범위(0~{length - 1})를 벗어났습니다.", this);
            return false;
        }

        cue = _cues[index];
        if (cue == null)
        {
            Debug.LogWarning($"{nameof(SoundEmitter)}({name}): {index}번 SoundCue가 비어 있습니다.", this);
            return false;
        }

        return true;
    }
}
