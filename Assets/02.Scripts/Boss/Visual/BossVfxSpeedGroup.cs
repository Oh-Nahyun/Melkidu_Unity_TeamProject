using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// 보스 패턴이 만든 이펙트(파티클)를 묶어 보스와 같은 빠르기로 재생한다.
// 게임 속도(Time.timeScale)는 그대로 두고 보스만 느리게 할 때 쓴다 (예: 패턴 9 쌍검 스킬, 플레이어는 원래 속도).
// 이펙트를 만드는 쪽(플레이어 쌍검 스킬 연출 컴포넌트 등)이 만든 오브젝트를 돌려주지 않으므로,
// 부르기 전에 씬 최상위 오브젝트 수를 기억해 두었다가(MarkRoots) 부른 뒤 새로 생긴 최상위 오브젝트의 파티클을 모은다(CaptureSince).
// Instantiate 로 부모 없이 만든 오브젝트는 지금 씬의 최상위 목록 끝에 붙는다.
// 파티클마다 원래 재생 속도를 기억해 두고, 그 값에 보스 속도를 곱한다. Clear 하면 원래 속도로 되돌린다
public class BossVfxSpeedGroup
{
    private const float NormalSpeed = 1f;

    private static readonly Predicate<Entry> IsDestroyed = entry => entry.System == null;

    // 모아 둔 파티클과 그 원래 재생 속도
    private readonly struct Entry
    {
        public readonly ParticleSystem System;
        public readonly float BaseSpeed;

        public Entry(ParticleSystem system, float baseSpeed)
        {
            System = system;
            BaseSpeed = baseSpeed;
        }
    }

    private readonly List<Entry> _entries = new List<Entry>();
    private readonly List<GameObject> _roots = new List<GameObject>();
    private readonly List<ParticleSystem> _found = new List<ParticleSystem>();

    private float _speed = NormalSpeed;

    // 이펙트를 만들기 직전에 불러, 지금 씬 최상위 오브젝트 수를 받아 둔다
    public int MarkRoots()
    {
        return SceneManager.GetActiveScene().rootCount;
    }

    // MarkRoots 뒤에 새로 생긴 최상위 오브젝트의 파티클을 모두 모아 지금 속도로 맞춘다
    public void CaptureSince(int rootMark)
    {
        Scene scene = SceneManager.GetActiveScene();

        if (scene.rootCount <= rootMark) return;

        scene.GetRootGameObjects(_roots);

        for (int i = rootMark; i < _roots.Count; i++)
        {
            Add(_roots[i]);
        }

        _roots.Clear();
    }

    // root 아래 파티클을 모두 모은다 (이미 모은 것은 건너뛴다)
    public void Add(GameObject root)
    {
        if (root == null) return;

        root.GetComponentsInChildren(true, _found);

        foreach (ParticleSystem system in _found)
        {
            if (Contains(system)) continue;

            var entry = new Entry(system, system.main.simulationSpeed);
            _entries.Add(entry);
            Apply(entry);
        }

        _found.Clear();
    }

    // 모아 둔 파티클을 원래 속도의 speed 배로 재생한다
    public void SetSpeed(float speed)
    {
        if (Mathf.Approximately(_speed, speed)) return;

        _speed = speed;
        _entries.RemoveAll(IsDestroyed);

        foreach (Entry entry in _entries)
        {
            Apply(entry);
        }
    }

    // 모아 둔 파티클을 원래 속도로 되돌리고 목록을 비운다 (패턴이 끝날 때)
    public void Clear()
    {
        SetSpeed(NormalSpeed);
        _entries.Clear();
    }

    private bool Contains(ParticleSystem system)
    {
        foreach (Entry entry in _entries)
        {
            if (entry.System == system) return true;
        }

        return false;
    }

    private void Apply(Entry entry)
    {
        if (entry.System == null) return;

        ParticleSystem.MainModule main = entry.System.main;
        main.simulationSpeed = entry.BaseSpeed * _speed;
    }
}
