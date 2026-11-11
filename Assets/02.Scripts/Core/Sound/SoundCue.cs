using UnityEngine;

// 소리 하나의 재생 설정. 담당자마다 에셋을 만들어 쓰므로 공통 코드를 고치지 않고 소리를 추가할 수 있다.
[CreateAssetMenu(fileName = "SoundCue", menuName = "Sound/SoundCue")]
public class SoundCue : ScriptableObject
{
    // AudioSource.priority 범위. 0이 가장 중요하고 256이 가장 덜 중요하다.
    private const int MinPriority = 0;
    private const int MaxPriority = 256;

    // 피치가 0 이하이면 재생이 끝나지 않아 풀 슬롯이 돌아오지 않는다.
    private const float MinPitch = 0.01f;

    [Tooltip("여러 개면 재생할 때마다 무작위로 하나를 고른다")]
    [SerializeField]
    private AudioClip[] _clips;

    [Tooltip("출력 그룹과 볼륨 슬라이더를 정한다")]
    [SerializeField]
    private SoundCategory _category = SoundCategory.Environment;

    [Range(0f, 1f)]
    [SerializeField]
    private float _volume = 1f;

    [Tooltip("x~y 사이에서 무작위로 고른다. BGM에서는 쓰지 않는다")]
    [SerializeField]
    private Vector2 _pitchRange = new Vector2(0.95f, 1.05f);

    [Tooltip("0이면 2D(UI·BGM), 1이면 3D")]
    [Range(0f, 1f)]
    [SerializeField]
    private float _spatialBlend = 1f;

    [Tooltip("이 거리까지는 최대 볼륨으로 들린다")]
    [SerializeField]
    private float _minDistance = 1f;

    [Tooltip("이 거리부터는 더 작아지지 않는다")]
    [SerializeField]
    private float _maxDistance = 30f;

    [Tooltip("0이 가장 중요하고 256이 가장 덜 중요하다. 풀이 다 차면 같거나 덜 중요한 소리를 끊고 재생한다")]
    [Range(MinPriority, MaxPriority)]
    [SerializeField]
    private int _priority = 128;

    [Tooltip("이 큐가 동시에 재생될 수 있는 최대 수. 넘으면 재생하지 않는다")]
    [SerializeField]
    private int _maxInstances = 4;

    [Tooltip("같은 큐를 다시 재생하기까지의 최소 간격(초). 이보다 빠르면 재생하지 않는다")]
    [SerializeField]
    private float _cooldown = 0.05f;

    [SerializeField]
    private bool _loop;

    public SoundCategory Category => _category;
    public float Volume => _volume;
    public float SpatialBlend => _spatialBlend;
    public float MinDistance => _minDistance;
    public float MaxDistance => _maxDistance;
    public int Priority => _priority;
    public int MaxInstances => _maxInstances;
    public float Cooldown => _cooldown;
    public bool Loop => _loop;

    // 재생할 클립을 무작위로 고른다. 비어 있거나 고른 칸이 비어 있으면 null을 돌려준다.
    public AudioClip PickClip()
    {
        if (_clips == null || _clips.Length == 0)
            return null;

        return _clips[Random.Range(0, _clips.Length)];
    }

    // _pitchRange 안에서 피치를 무작위로 고른다.
    public float PickPitch()
    {
        return Random.Range(_pitchRange.x, _pitchRange.y);
    }

    private void OnValidate()
    {
        _pitchRange.x = Mathf.Max(MinPitch, _pitchRange.x);
        _pitchRange.y = Mathf.Max(_pitchRange.x, _pitchRange.y);
        _minDistance = Mathf.Max(0f, _minDistance);
        _maxDistance = Mathf.Max(_minDistance, _maxDistance);
        _maxInstances = Mathf.Max(1, _maxInstances);
        _cooldown = Mathf.Max(0f, _cooldown);
    }
}
