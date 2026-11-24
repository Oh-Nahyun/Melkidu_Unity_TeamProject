using UnityEngine;

// 일반 몬스터가 땅에서 올라오기 시작할 때, 소환 지점에서 청록 빛기둥이 솟았다가 가늘어지며 사라지게 한다.
// 몸보다 훨씬 높이 솟아 풀·울타리 위로 보이므로, 멀리서도 어디서 몬스터가 나오는지 알아보게 하기 위해서다.
// Spawn 상태가 들어갈 때 NormalMonsterAI를 거쳐 Play를 호출한다. 기둥 모양·시간은 이펙트 프리팹의 파티클 설정이 정한다.
// 기둥은 소환 지점에 남고 몬스터를 따라가지 않도록 부모 없이 만든다. 몬스터마다 처음 한 번만 만들어 재사용하고, 몬스터와 함께 지운다.
public class NormalMonsterSpawnPillar : MonoBehaviour
{
    [Tooltip("빛기둥 이펙트 프리팹. 루트 파티클이 하위 파티클(번짐·바닥 빛)까지 함께 재생한다. 비워 두면 기둥이 없다")]
    [SerializeField]
    private ParticleSystem _pillarPrefab;

    private ParticleSystem _pillar;

    private void Awake()
    {
        if (_pillarPrefab != null)
        {
            _pillar = Instantiate(_pillarPrefab);
        }
    }

    // 부모 없이 만든 기둥 이펙트는 몬스터와 함께 지운다.
    private void OnDestroy()
    {
        if (_pillar != null)
        {
            Destroy(_pillar.gameObject);
        }
    }

    // 지금 서 있는 자리(소환 지점)에서 빛기둥을 처음부터 다시 재생한다. Spawn 상태가 들어갈 때 호출한다.
    public void Play()
    {
        if (_pillar == null)
            return;

        _pillar.transform.SetPositionAndRotation(transform.position, Quaternion.identity);
        _pillar.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        _pillar.Play(true);
    }
}
