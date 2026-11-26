using PixPlays.ElementalVFX;
using UnityEngine;

// 손·무기 끝에서 시작하는 시전 효과가 그 위치를 계속 따라가게 한다. EliteVfx 가 생성할 때 기준점을 넘긴다.
// 붙이지 않은 효과는 생성된 자리에 남는다.
public class EliteVfxFollowSource : MonoBehaviour
{
    private VfxData _data;

    public void Follow(VfxData data)
    {
        _data = data;
    }

    private void LateUpdate()
    {
        if (_data != null)
        {
            transform.position = _data.Source;
        }
    }
}
