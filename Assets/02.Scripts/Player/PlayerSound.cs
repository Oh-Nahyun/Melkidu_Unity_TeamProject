using UnityEngine;

// 플레이어 효과음. 소리 설정은 SoundCue 에셋에 두고, 재생은 SoundManager에 맡긴다
public class PlayerSound : MonoBehaviour
{
    [Header("공격")]
    [Tooltip("한손검 연격 단계별 베기 소리 (0: 1타 ~ 3: 4타). 칼 궤적이 시작될 때(OnSlash) 재생한다")]
    [SerializeField] private SoundCue[] _oneHandedComboSlashCues;

    [Tooltip("한손검 강공격의 베기 소리. 칼 궤적이 시작될 때(OnSlash) 재생한다")]
    [SerializeField] private SoundCue _oneHandedChargeSlashCue;

    // comboIndex: 한손검 연격 OnSlash 이벤트가 넘기는 단계 번호 (0~3). 범위를 벗어나면 재생하지 않는다
    public void PlayOneHandedComboSlash(int comboIndex)
    {
        if (_oneHandedComboSlashCues == null || comboIndex < 0 || comboIndex >= _oneHandedComboSlashCues.Length) return;

        Play(_oneHandedComboSlashCues[comboIndex]);
    }

    public void PlayOneHandedChargeSlash()
    {
        Play(_oneHandedChargeSlashCue);
    }

    // 비어 있는 큐는 조용히 건너뛴다. 플레이어를 따라다니며 재생해 돌진·회전 중에도 소리가 몸에서 난다
    private void Play(SoundCue cue)
    {
        if (cue == null || SoundManager.Instance == null) return;

        SoundManager.Instance.Play(cue, transform);
    }
}
