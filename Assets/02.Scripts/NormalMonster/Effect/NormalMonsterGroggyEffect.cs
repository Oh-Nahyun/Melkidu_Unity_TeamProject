using UnityEngine;

// 일반 몬스터가 그로기 상태인 동안 머리 위에 그로기 이펙트(룬 3개가 도는 문양)를 보여 준다.
// ParryStack.GroggyChanged로 나타나게 하고 사라지게 한다. 그로기 중에 죽어도 사라지게 한다.
// 이펙트는 몬스터마다 처음 한 번만 만들어 켜고 끄며 재사용한다. 몬스터도 MonsterPool이 재사용하므로 따로 풀을 두지 않는다.
// 머리 본은 스케일이 커서 자식으로 두면 이펙트 크기가 달라진다. 그래서 몬스터 루트 아래에 두고 위치만 따라가게 한다.
[RequireComponent(typeof(NormalMonster))]
[RequireComponent(typeof(ParryStack))]
public class NormalMonsterGroggyEffect : MonoBehaviour
{
    [Tooltip("그로기 동안 켜는 이펙트 프리팹. 비워 두면 이펙트를 보여 주지 않는다")]
    [SerializeField]
    private GameObject _effectPrefab;

    [Tooltip("이펙트가 따라갈 머리 본. 비워 두면 이펙트를 만들지 않는다")]
    [SerializeField]
    private Transform _headAnchor;

    [Tooltip("머리 본에서 위로 띄우는 높이. 몬스터 크기에 비례한다(루트 스케일 기준 로컬 값)")]
    [SerializeField]
    private float _heightOffset = 0.55f;

    [Header("사운드")]

    [Tooltip("그로기 이펙트가 보이는 동안 재생하는 소리. 비워 두면 소리 없이 보여 준다")]
    [SerializeField]
    private SoundCue _groggySoundCue;

    [Tooltip("그로기가 풀릴 때 소리를 줄이며 멈추는 시간(초). 룬이 사라지는 시간과 맞춘다")]
    [SerializeField, Min(0f)]
    private float _soundFadeOutTime = 0.35f;

    private NormalMonster _monster;
    private ParryStack _parryStack;

    // 처음 한 번만 만들고 켰다 껐다 하며 재사용한다. 프리팹이나 머리 본이 비어 있으면 null이다.
    private GameObject _effect;

    // 나타나기·사라지기 연출을 맡는 이펙트 안의 컴포넌트. 없으면 바로 켜고 끈다.
    private NormalMonsterGroggyRuneOrbit _orbit;

    // 그로기라서 보여 주는 중이면 true. 사라지는 연출 중에는 false지만 이펙트는 아직 켜져 있다.
    private bool _isShown;

    // 그로기가 풀리거나 풀로 돌아갈 때 소리를 멈추기 위한 핸들.
    private SoundHandle _groggySoundHandle;

    private void Awake()
    {
        _monster = GetComponent<NormalMonster>();
        _parryStack = GetComponent<ParryStack>();
        CreateEffect();
    }

    private void OnEnable()
    {
        _parryStack.GroggyChanged += OnGroggyChanged;
    }

    // 풀로 돌아갈 때는 연출 없이 바로 끈다.
    private void OnDisable()
    {
        _parryStack.GroggyChanged -= OnGroggyChanged;
        _isShown = false;
        if (_effect != null)
        {
            _effect.SetActive(false);
        }

        _groggySoundHandle.Stop();
        _groggySoundHandle = SoundHandle.None;
    }

    // 애니메이션이 머리 본을 옮긴 뒤에 맞춰야 하므로 LateUpdate에서 따라간다.
    // 사라지는 연출 중에도 따라가고, 연출이 끝나면 이펙트를 끈다.
    private void LateUpdate()
    {
        if (_effect == null || !_effect.activeSelf)
            return;

        if (_isShown && _monster.IsDead)
        {
            Hide();
        }

        FollowHead();

        if (!_isShown && (_orbit == null || _orbit.IsFinished))
        {
            _effect.SetActive(false);
        }
    }

    private void OnGroggyChanged(bool isGroggy)
    {
        if (isGroggy && !_monster.IsDead)
        {
            Show();
        }
        else
        {
            Hide();
        }
    }

    private void CreateEffect()
    {
        if (_effectPrefab == null || _headAnchor == null)
            return;

        _effect = Instantiate(_effectPrefab, transform);
        _orbit = _effect.GetComponentInChildren<NormalMonsterGroggyRuneOrbit>(true);
        _effect.SetActive(false);
    }

    // 꺼져 있으면 켜고 나타나기 시작한다. 사라지는 중이면 그 자리에서 다시 나타난다.
    private void Show()
    {
        if (_effect == null)
            return;

        FollowHead();
        _effect.SetActive(true);
        _isShown = true;
        if (_orbit != null)
        {
            _orbit.Appear();
        }

        PlayGroggySound();
    }

    // 사라지기 시작한다. 이펙트는 연출이 끝난 뒤 LateUpdate에서 끈다. 소리는 룬이 사라지는 동안 줄이며 멈춘다.
    private void Hide()
    {
        if (!_isShown)
            return;

        _isShown = false;
        if (_orbit != null)
        {
            _orbit.Disappear();
        }

        _groggySoundHandle.Stop(_soundFadeOutTime);
        _groggySoundHandle = SoundHandle.None;
    }

    // 사라지는 중에 다시 그로기가 되면 이전 소리는 마저 줄어들게 두고 새로 재생한다.
    private void PlayGroggySound()
    {
        if (_groggySoundCue == null || SoundManager.Instance == null)
            return;

        _groggySoundHandle = SoundManager.Instance.Play(_groggySoundCue, transform.position);
    }

    // 머리 위치에서 몬스터의 위쪽으로 띄운다. 회전은 몬스터 루트를 따른다.
    private void FollowHead()
    {
        _effect.transform.position = _headAnchor.position + transform.TransformVector(Vector3.up * _heightOffset);
    }
}
