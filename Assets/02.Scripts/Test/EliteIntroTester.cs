using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

// 엘리트 등장 연출 테스트 (테스트 씬 전용). BattleZone 없이 "잡몹이 몇 마리 남았을 때 엘리트가 나온다"를 흉내 낸다.
// R = 플레이어 앞에 잡몹 _mobCount마리를 다시 세운다
// 1 = 도약(풀버전), 2 = 짧은 버전, 3 = 규칙대로(첫 등장 풀버전, 이후 짧게)
// 엘리트는 누를 때마다 새로 만든다. 남아 있는 잡몹이 없으면 디렉터가 연출용 잡몹을 하나 만든다.
public class EliteIntroTester : MonoBehaviour
{
    // 잡몹을 세울 자리 근처에서 NavMesh를 찾는 반경(m). 절벽·벽 너머에 세우지 않기 위해서다.
    private const float NavMeshSampleRadius = 4f;

    // 키 안내 글자 영역 크기 (px)
    private static readonly Rect HelpRect = new Rect(10f, 120f, 420f, 110f);

    [SerializeField]
    private EliteIntroDirector _director;

    [SerializeField]
    private Transform _player;

    [SerializeField]
    private EliteRig _elitePrefab;

    [SerializeField]
    private NormalMonster _mobPrefab;

    [Tooltip("씬에 미리 놓은 엘리트. 등장 연출을 틀면 지우고 새 엘리트로 바꾼다. 비워도 된다")]
    [SerializeField]
    private EliteRig _sceneElite;

    [Tooltip("새로 만든 엘리트를 연결할 엘리트 체력 바. 비워도 된다")]
    [SerializeField]
    private UI_EliteBarBinder _eliteBar;

    [Tooltip("R을 누를 때 세울 잡몹 수")]
    [SerializeField, Range(0, 2)]
    private int _mobCount = 2;

    [Tooltip("잡몹을 세울 플레이어 앞 거리 (m)")]
    [SerializeField, Min(0f)]
    private float _mobDistance = 14f;

    [Tooltip("잡몹끼리 좌우 간격 (m)")]
    [SerializeField, Min(0f)]
    private float _mobSpacing = 2f;


    [SerializeField]
    private bool _showHelp = true;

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

        if (keyboard.rKey.wasPressedThisFrame)
        {
            ResetMobs();
        }
        else if (keyboard.digit1Key.wasPressedThisFrame)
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
            + "R: 잡몹 다시 세우기\n"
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

        // 실제 흐름(BattleZone 스폰 지점)처럼 NavMesh 위에서 만든다. 연출이 같은 프레임에 기준점으로 옮기므로 이 자리는 보이지 않는다.
        Vector3 position = GetEliteSpawnPosition();
        _elite = Instantiate(_elitePrefab, position, Quaternion.LookRotation(GetFlatForward()));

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

    private void ResetMobs()
    {
        foreach (NormalMonster mob in _mobs)
        {
            if (mob != null)
            {
                Destroy(mob.gameObject);
            }
        }

        _mobs.Clear();

        if (_mobPrefab == null)
            return;

        Vector3 forward = GetFlatForward();
        var right = Vector3.Cross(Vector3.up, forward);
        Vector3 center = _player.position + forward * _mobDistance;
        float firstOffset = -(_mobCount - 1) * _mobSpacing * 0.5f;

        for (int i = 0; i < _mobCount; i++)
        {
            Vector3 position = center + right * (firstOffset + i * _mobSpacing);
            if (!NavMesh.SamplePosition(position, out NavMeshHit hit, NavMeshSampleRadius, NavMesh.AllAreas))
            {
                Debug.LogWarning($"[{nameof(EliteIntroTester)}] 잡몹을 세울 NavMesh를 찾지 못했습니다. 플레이어를 넓은 곳으로 옮긴 뒤 다시 누르세요.", this);
                continue;
            }

            _mobs.Add(Instantiate(_mobPrefab, hit.position, Quaternion.LookRotation(-forward)));
        }
    }

    // 살아 있는 잡몹 자리(NavMesh 위)를 쓰고, 없으면 플레이어 자리를 쓴다.
    private Vector3 GetEliteSpawnPosition()
    {
        foreach (NormalMonster mob in _mobs)
        {
            if (mob != null && mob.gameObject.activeInHierarchy && !mob.IsDead)
                return mob.transform.position;
        }

        return _player.position;
    }

    private Vector3 GetFlatForward()
    {
        Vector3 forward = _player.forward;
        forward.y = 0f;
        return forward.sqrMagnitude > 0f ? forward.normalized : Vector3.forward;
    }
}
