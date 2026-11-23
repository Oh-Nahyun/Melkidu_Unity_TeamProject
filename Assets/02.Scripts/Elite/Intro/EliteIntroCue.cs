using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

// 엘리트 등장 Timeline에 찍는 신호 마커. 재생이 이 지점을 지나면 같은 오브젝트의 EliteIntroRig가 받는다.
// 타이밍은 Timeline 창에서 마커를 끌어서 맞춘다.
public class EliteIntroCue : Marker, INotification, INotificationOptionProvider
{
    private static readonly PropertyName CueId = new PropertyName(nameof(EliteIntroCue));

    [SerializeField]
    private EliteIntroCueType _cueType;

    [Tooltip("SlowMotion 신호일 때 게임 속도 (0이면 멈춤)")]
    [SerializeField, Range(0f, 1f)]
    private float _slowScale = 0.25f;

    [Tooltip("SlowMotion 신호일 때 느려지는 시간 (실제 시간, 초)")]
    [SerializeField, Min(0f)]
    private float _slowDuration = 0.3f;

    public EliteIntroCueType CueType => _cueType;
    public float SlowScale => _slowScale;
    public float SlowDuration => _slowDuration;

    PropertyName INotification.id => CueId;

    // 되감거나 다시 재생해도 한 번 지나간 신호는 다시 보내지 않는다.
    NotificationFlags INotificationOptionProvider.flags => NotificationFlags.TriggerOnce;

    // 에디터 빌더(EliteIntroBuilder)가 마커를 만들 때 값을 넣는다.
    public void Configure(EliteIntroCueType cueType, float slowScale, float slowDuration)
    {
        _cueType = cueType;
        _slowScale = Mathf.Clamp01(slowScale);
        _slowDuration = Mathf.Max(0f, slowDuration);
    }
}
