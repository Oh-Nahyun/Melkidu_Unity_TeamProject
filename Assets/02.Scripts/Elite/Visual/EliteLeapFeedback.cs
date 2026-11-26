using UnityEngine;

// 엘리트 도약(도약 접근 · 뒤로 회피)의 이륙·착지 연출. 소리 · 흙먼지 · 카메라 흔들림 · 짧은 정지로 무게감을 준다.
// EliteLeap 이 이륙·착지 순간에 부른다.
[RequireComponent(typeof(EliteRig))]
public class EliteLeapFeedback : MonoBehaviour
{
    // 흙먼지 효과를 남겨 둘 시간(초)
    private const float DustLifetime = 2f;

    [Header("흙먼지")]
    [Tooltip("이륙·착지 때 발밑에 일으킬 흙먼지 (VFX_EliteLandingDust)")]
    [SerializeField] private GameObject _dustVfx;

    [Header("도약 접근")]
    [SerializeField] private SoundCue _leapTakeoffCue;
    [SerializeField] private SoundCue _leapLandCue;

    [Tooltip("이륙 흙먼지 크기. 엘리트 크기 배율이 함께 곱해진다.")]
    [SerializeField, Min(0f)] private float _leapTakeoffDustScale = 0.7f;

    [Tooltip("착지 흙먼지 크기. 엘리트 크기 배율이 함께 곱해진다.")]
    [SerializeField, Min(0f)] private float _leapLandDustScale = 1.4f;

    [Tooltip("착지 카메라 흔들림 (CS_Heavy). 비우면 흔들지 않는다.")]
    [SerializeField] private CameraShakePreset _leapLandShake;

    [Tooltip("착지 흔들림 세기 배율. 점프 내려찍기(CS_Heavy 1배)보다 크게 둔다.")]
    [SerializeField, Min(0f)] private float _leapLandShakeStrength = 1.5f;

    [Tooltip("착지 순간 게임을 멈추는 시간(초, 실제 시간). 0이면 멈추지 않는다.")]
    [SerializeField, Min(0f)] private float _leapLandHitStop = 0.06f;

    [Header("뒤로 회피")]
    [Tooltip("뒤로 뛰어오를 때의 소리 (가벼운 도약 · 착지 · 미끄러짐이 한 소리에 들어 있다)")]
    [SerializeField] private SoundCue _dodgeCue;

    [Tooltip("회피 착지 흙먼지 크기. 엘리트 크기 배율이 함께 곱해진다. 0이면 일으키지 않는다.")]
    [SerializeField, Min(0f)] private float _dodgeLandDustScale = 0.6f;

    [Tooltip("회피 착지 카메라 흔들림 (CS_Light). 비우면 흔들지 않는다.")]
    [SerializeField] private CameraShakePreset _dodgeLandShake;

    [SerializeField, Min(0f)] private float _dodgeLandShakeStrength = 1f;

    private EliteRig _rig;

    private void Awake()
    {
        _rig = GetComponent<EliteRig>();
    }

    public void PlayTakeoff(bool isDodge)
    {
        if (isDodge)
        {
            Play(_dodgeCue);
            return;
        }

        Play(_leapTakeoffCue);
        SpawnDust(_leapTakeoffDustScale);
    }

    public void PlayLanding(bool isDodge)
    {
        if (isDodge)
        {
            SpawnDust(_dodgeLandDustScale);
            if (_dodgeLandShake != null)
            {
                _dodgeLandShake.Play(transform.position, _dodgeLandShakeStrength);
            }

            return;
        }

        Play(_leapLandCue);
        SpawnDust(_leapLandDustScale);

        if (_leapLandShake != null)
        {
            _leapLandShake.Play(transform.position, _leapLandShakeStrength);
        }

        if (_leapLandHitStop > 0f && GameTimeController.Instance != null)
        {
            GameTimeController.Instance.Freeze(_leapLandHitStop);
        }
    }

    private void SpawnDust(float scale)
    {
        if (_dustVfx == null || scale <= 0f)
            return;

        EliteVfx.SpawnParticle(_dustVfx, transform.position, Quaternion.identity, DustLifetime, scale * _rig.SizeScale);
    }

    private void Play(SoundCue cue)
    {
        if (cue != null && SoundManager.Instance != null)
        {
            SoundManager.Instance.Play(cue, transform.position);
        }
    }
}
