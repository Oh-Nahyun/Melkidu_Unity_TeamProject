using System.Collections.Generic;
using UnityEngine;

// 일반 몬스터가 소환될 때(땅에서 올라올 때) 나는 소리를 재생한다.
// 재생 시점은 소환 클립(Come-out1·Come-out2)의 애니메이션 이벤트가 NormalMonsterAnimationEventRelay를 거쳐 알려 준다.
// 여러 마리가 한꺼번에 소환되면 MaxAudibleSpawners마리까지만 소리를 낸다.
// 소리 개수가 아니라 마리 수로 세서, 첫 소리(Spawn1)를 낸 몬스터는 두 번째 소리(Spawn2)도 반드시 낸다.
// 소환 중에 풀로 돌아가면 남은 소리를 멈춘다.
public class NormalMonsterSpawnSound : MonoBehaviour
{
    // 소환 소리를 동시에 낼 수 있는 최대 몬스터 수.
    private const int MaxAudibleSpawners = 4;

    // 지금 소환 소리를 내고 있는 몬스터. 소리를 낼 때마다 소리가 다 끝난 몬스터를 지운다.
    private static readonly List<NormalMonsterSpawnSound> AudibleSpawners = new List<NormalMonsterSpawnSound>(MaxAudibleSpawners);

    [Tooltip("땅에서 올라올 때(Come-out1) 재생하는 소리. 비워 두면 재생하지 않는다")]
    [SerializeField]
    private SoundCue _riseCue;

    [Tooltip("올라온 뒤 자세를 잡을 때(Come-out2) 재생하는 소리. 비워 두면 재생하지 않는다")]
    [SerializeField]
    private SoundCue _settleCue;

    // 풀로 돌아갈 때 남은 소리를 멈추고, 아직 소리를 내는 중인지 판단하기 위한 핸들.
    private SoundHandle _riseHandle;
    private SoundHandle _settleHandle;

    // 두 소리 중 하나라도 재생 중이면 true.
    private bool IsSounding => _riseHandle.IsPlaying || _settleHandle.IsPlaying;

    // Enter Play Mode 설정에서 도메인 리로드를 꺼도 이전 플레이의 목록이 남지 않게 한다.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        AudibleSpawners.Clear();
    }

    private void OnDisable()
    {
        _riseHandle.Stop();
        _riseHandle = SoundHandle.None;
        _settleHandle.Stop();
        _settleHandle = SoundHandle.None;
        AudibleSpawners.Remove(this);
    }

    // Come-out1 이벤트: 땅에서 올라오기 시작할 때.
    public void PlayRise()
    {
        if (!TryReserve())
            return;

        _riseHandle = Play(_riseCue);
    }

    // Come-out2 이벤트: 올라온 뒤 팔을 들었다 내릴 때.
    // Spawn1을 낸 몬스터는 이미 자리를 잡았으므로 다른 몬스터가 많아도 이어서 낸다.
    public void PlaySettle()
    {
        if (!TryReserve())
            return;

        _settleHandle = Play(_settleCue);
    }

    // 소리를 낼 자리를 잡는다. 이미 잡았거나 빈자리가 있으면 true다.
    private bool TryReserve()
    {
        if (AudibleSpawners.Contains(this))
            return true;

        RemoveSilentSpawners();
        if (AudibleSpawners.Count >= MaxAudibleSpawners)
            return false;

        AudibleSpawners.Add(this);
        return true;
    }

    // 소리가 다 끝난 몬스터를 목록에서 지운다. 뒤에서부터 지워 인덱스가 밀리지 않게 한다.
    private static void RemoveSilentSpawners()
    {
        for (int i = AudibleSpawners.Count - 1; i >= 0; i--)
        {
            if (!AudibleSpawners[i].IsSounding)
            {
                AudibleSpawners.RemoveAt(i);
            }
        }
    }

    // 소환 중에는 제자리에 있으므로 위치를 따라가지 않는다.
    private SoundHandle Play(SoundCue cue)
    {
        if (cue == null || SoundManager.Instance == null)
            return SoundHandle.None;

        return SoundManager.Instance.Play(cue, transform.position);
    }
}
