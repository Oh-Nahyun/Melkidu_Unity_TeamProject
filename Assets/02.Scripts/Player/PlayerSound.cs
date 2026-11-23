using UnityEngine;

// 플레이어 효과음. 소리 설정은 SoundCue 에셋에 두고, 재생은 SoundManager에 맡긴다
public class PlayerSound : MonoBehaviour
{
    [Header("공격")]
    [Tooltip("한손검 연격의 베기 소리. 칼 궤적이 시작될 때(OnSlash) 재생한다")]
    [SerializeField] private SoundCue _oneHandedComboSlashCue;

    public void PlayOneHandedComboSlash()
    {
        Play(_oneHandedComboSlashCue);
    }

    // 비어 있는 큐는 조용히 건너뛴다. 플레이어를 따라다니며 재생해 돌진·회전 중에도 소리가 몸에서 난다
    private void Play(SoundCue cue)
    {
        if (cue == null || SoundManager.Instance == null) return;

        SoundManager.Instance.Play(cue, transform);
    }
}
