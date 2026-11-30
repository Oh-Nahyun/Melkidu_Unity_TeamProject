using UnityEngine;

// 게임을 켠 뒤 저장된 소리 크기 설정(SoundSettings)을 한 번 넣고 사라진다
public class SoundSettingsApplier : MonoBehaviour
{
    private void Start()
    {
        SoundSettings.ApplyAll();
        Destroy(gameObject);
    }
}
