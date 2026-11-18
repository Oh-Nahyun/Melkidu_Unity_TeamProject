using System;
using UnityEngine;

// 이 오브젝트의 ParryStack이 그로기에 들어가면 전역 이벤트 GroggyEntered로 알린다.
// UI 연출처럼 대상 몬스터를 모르는 쪽이 그로기 진입을 받을 때 쓴다.
// 알려야 하는 적(엘리트·보스) 프리팹에만 붙인다. 일반 몬스터처럼 알릴 필요가 없으면 붙이지 않는다.
// ParryStack은 그대로 두고 이 컴포넌트를 붙이느냐로 알릴지를 정한다.
public class GroggyBroadcaster : MonoBehaviour
{
    [Tooltip("그로기를 지켜볼 ParryStack. 비워 두면 같은 오브젝트에서 찾는다")]
    [SerializeField]
    private ParryStack _parryStack;

    [Tooltip("UI가 연출에 표시할 이름. 예: 타락한 검귀")]
    [SerializeField]
    private string _displayName;

    [Tooltip("UI가 연출을 구분할 종류")]
    [SerializeField]
    private GroggyBroadcastType _type;

    // 그로기에 들어간 순간 한 번 발생한다. 그로기가 풀릴 때는 발생하지 않는다.
    // 전역 이벤트이므로 구독한 쪽은 OnDisable에서 반드시 해제한다.
    public static event Action<GroggyBroadcaster> GroggyEntered;

    public string DisplayName => _displayName;
    public GroggyBroadcastType Type => _type;

    // 이번 그로기가 이어지는 시간(초). 연출 길이를 맞출 때 쓴다.
    public float GroggyDuration => _parryStack != null ? _parryStack.GroggyDuration : 0f;

    // Enter Play Mode 설정에서 도메인 리로드를 꺼도 이전 플레이의 구독이 남지 않게 한다.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        GroggyEntered = null;
    }

    private void Awake()
    {
        if (_parryStack == null)
        {
            _parryStack = GetComponent<ParryStack>();
        }

        if (_parryStack == null)
        {
            Debug.LogWarning($"{nameof(GroggyBroadcaster)}: ParryStack을 찾지 못해 그로기를 알리지 않습니다.", this);
        }
    }

    private void OnEnable()
    {
        if (_parryStack != null)
        {
            _parryStack.GroggyChanged += OnGroggyChanged;
        }
    }

    private void OnDisable()
    {
        if (_parryStack != null)
        {
            _parryStack.GroggyChanged -= OnGroggyChanged;
        }
    }

    // ParryStack은 비활성화·초기화 때도 false를 보내므로 진입(true)만 알린다.
    private void OnGroggyChanged(bool isGroggy)
    {
        if (!isGroggy)
            return;

        GroggyEntered?.Invoke(this);
    }
}
