using UnityEngine;

// 메뉴 효과음 묶음 (이동 · 확인 · 취소)
public class MenuSoundSet : ScriptableObject
{
    [Tooltip("칸을 옮길 때 · 값을 바꿀 때")]
    [SerializeField] private SoundCue _move;

    [Tooltip("칸을 정할 때")]
    [SerializeField] private SoundCue _confirm;

    [Tooltip("ESC로 닫거나 뒤로 갈 때")]
    [SerializeField] private SoundCue _cancel;

    public SoundCue Move => _move;
    public SoundCue Confirm => _confirm;
    public SoundCue Cancel => _cancel;
}
