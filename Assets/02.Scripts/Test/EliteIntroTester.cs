using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// 엘리트 등장 연출 테스트 (테스트 씬 전용).
// 1 = 도약(풀버전), 2 = 짧은 버전, 3 = 규칙대로(첫 등장 풀버전, 이후 짧게)
// 엘리트는 누를 때마다 새로 만든다. 남아 있는 잡몹이 없으므로 디렉터가 연출용 잡몹을 하나 만든다.
public class EliteIntroTester : MonoBehaviour
{
    // 키 안내 글자 영역 크기 (px)
    private static readonly Rect HelpRect = new Rect(10f, 120f, 420f, 90f);

    [SerializeField]
    private EliteIntroDirector _director;

    [SerializeField]
    private Transform _player;

    [SerializeField]
    private EliteRig _elitePrefab;

    [Tooltip("씬에 미리 놓은 엘리트. 등장 연출을 틀면 지우고 새 엘리트로 바꾼다. 비워도 된다")]
    [SerializeField]
    private EliteRig _sceneElite;

    [Tooltip("새로 만든 엘리트를 연결할 엘리트 체력 바. 비워도 된다")]
    [SerializeField]
    private UI_EliteBarBinder _eliteBar;

    [SerializeField]
    private bool _showHelp = true;

    // 디렉터에 넘길 잡몹 목록. 테스트에서는 비워 둔다.
    private readonly List<NormalMonster> _mobs = new List<NormalMonster>();

    private EliteRig _elite;

    private void Awake()
    {
        _elite = _sceneElite;
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || _director == null || _player == null)
            return;

        if (keyboard.digit1Key.wasPressedThisFrame)
        {
            PlayIntro(EliteIntroVariant.Leap, false);
        }
        else if (keyboard.digit2Key.wasPressedThisFrame)
        {
            PlayIntro(EliteIntroVariant.Short, false);
        }
        else if (keyboard.digit3Key.wasPressedThisFrame)
        {
            PlayIntro(EliteIntroVariant.Leap, true);
        }
    }

    private void OnGUI()
    {
        if (!_showHelp)
            return;

        GUI.Label(HelpRect,
            "[엘리트 등장 테스트]\n"
            + "1: 도약 (풀버전)   2: 짧은 버전\n"
            + "3: 규칙대로 (첫 등장 풀버전, 이후 짧게)");
    }

    private void PlayIntro(EliteIntroVariant variant, bool useRule)
    {
        if (_director.IsPlaying || _elitePrefab == null)
            return;

        if (_elite != null)
        {
            Destroy(_elite.gameObject);
        }

        // 연출이 같은 프레임에 기준점으로 옮기므로 이 자리는 보이지 않는다.
        _elite = Instantiate(_elitePrefab, _player.position, Quaternion.LookRotation(GetFlatForward()));

        if (_eliteBar != null)
        {
            _eliteBar.Bind(_elite);
        }

        if (useRule)
        {
            _director.Play(_elite, _mobs, _player);
        }
        else
        {
            _director.Play(variant, _elite, _mobs, _player);
        }
    }

    private Vector3 GetFlatForward()
    {
        Vector3 forward = _player.forward;
        forward.y = 0f;
        return forward.sqrMagnitude > 0f ? forward.normalized : Vector3.forward;
    }
}
