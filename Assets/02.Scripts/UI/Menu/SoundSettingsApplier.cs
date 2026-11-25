using UnityEngine;

// 게임을 켠 뒤 저장된 소리 크기 설정(SoundSettings)을 한 번 넣고 사라진다. SoundSettings가 첫 씬이 뜬 뒤 만든다.
// AudioMixer 값은 Awake 중에는 들어가지 않으므로 Start에서 넣는다. 씬에 직접 두지 않는다.
public class SoundSettingsApplier : MonoBehaviour
{
    private void Start()
    {
        SoundSettings.ApplyAll();
        Destroy(gameObject);
    }
}
