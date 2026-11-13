using UnityEngine;

// 그로기 포인트 묶음. ParryStack.StackChanged(current, threshold)와 GroggyChanged(bool)에 그대로 연결할 수 있게 만든다.
// 그로기 중에는 ParryStack이 누적을 0으로 돌리므로, 그동안은 모든 칸을 찬 상태로 보여 준다.
public class UI_GroggyPoints : MonoBehaviour
{
    [Tooltip("왼쪽부터 순서대로")]
    [SerializeField]
    private UI_GroggyPoint[] _points;

    private int _current;
    private int _threshold;
    private bool _isGroggy;

    // 누적이 바뀌었을 때. 새로 찬 칸만 번쩍인다.
    public void SetStack(int current, int threshold)
    {
        int previous = _current;
        _current = Mathf.Max(0, current);
        _threshold = Mathf.Max(0, threshold);
        Refresh(previous);
    }

    // 그로기 진입·해제.
    public void SetGroggy(bool isGroggy)
    {
        _isGroggy = isGroggy;
        Refresh(_current);
    }

    private void Refresh(int previous)
    {
        if (_points == null)
            return;

        for (int i = 0; i < _points.Length; i++)
        {
            UI_GroggyPoint point = _points[i];
            if (point == null)
                continue;

            bool isUsed = i < _threshold;
            point.gameObject.SetActive(isUsed);
            if (!isUsed)
                continue;

            bool isFilled = _isGroggy || i < _current;
            bool isNew = !_isGroggy && i >= previous && i < _current;
            point.SetFilled(isFilled, isNew);
        }
    }
}
