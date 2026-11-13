using UnityEngine;

// 임시 플레이어 화면 플래시 (테스트용).
// 맞으면 빨간색, 패링에 성공하면 흰색이 화면 전체를 잠깐 채웠다가 사라진다.
// PlayerHealthTest(피격)와 PlayerAttackTest(패링 성공)가 호출한다. Canvas 없이 OnGUI 로 그린다.
// 실제 플레이어 연출이 나오면 이 파일은 삭제한다.
public class PlayerScreenFlashTest : MonoBehaviour
{
    [Tooltip("피격 플래시 색. 알파가 시작 진하기다.")]
    [SerializeField] private Color _hitColor = new Color(1f, 0.1f, 0.1f, 0.35f);

    [Tooltip("패링 성공 플래시 색. 알파가 시작 진하기다.")]
    [SerializeField] private Color _parryColor = new Color(1f, 1f, 1f, 0.5f);

    [Tooltip("플래시가 사라지는 데 걸리는 시간(초)")]
    [SerializeField] private float _duration = 0.15f;

    private Color _color;
    private float _startTime = float.NegativeInfinity;

    public void FlashHit()
    {
        Flash(_hitColor);
    }

    public void FlashParry()
    {
        Flash(_parryColor);
    }

    private void Flash(Color color)
    {
        _color = color;
        _startTime = Time.time;
    }

    private void OnGUI()
    {
        if (_duration <= 0f)
            return;

        float remain = 1f - (Time.time - _startTime) / _duration;
        if (remain <= 0f || Event.current.type != EventType.Repaint)
            return;

        Color previous = GUI.color;
        Color color = _color;
        color.a *= remain;
        GUI.color = color;
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = previous;
    }
}
