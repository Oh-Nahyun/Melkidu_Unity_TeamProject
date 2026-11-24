using UnityEngine;

// 일반 몬스터가 패링당해 주변 잡몹을 밀쳐낼 때, 발밑에서 밀쳐내기 범위까지 퍼지는 파형을 보여 준다.
// NormalMonsterParry가 밀쳐내기(AttackManager.PushAround)를 부른 직후 호출한다.
// 반경은 밀쳐내기와 같은 NormalMonsterStat.ParryPushRadius를 써서, 보이는 범위와 실제로 밀리는 범위가 같다.
// 이펙트는 몬스터마다 처음 한 번만 만들어 재사용한다. 몬스터도 MonsterPool이 재사용하므로 따로 풀을 두지 않는다.
[RequireComponent(typeof(NormalMonster))]
public class NormalMonsterPushWaveEffect : MonoBehaviour
{
    [Tooltip("파형 이펙트 프리팹(NormalMonsterPushWave가 붙은 것). 비워 두면 파형을 보여 주지 않는다")]
    [SerializeField]
    private NormalMonsterPushWave _wavePrefab;

    private NormalMonster _monster;
    private NormalMonsterPushWave _wave;

    private void Awake()
    {
        _monster = GetComponent<NormalMonster>();
        // 몬스터가 돌아도 바닥에 눕힌 링이 같이 돌지 않도록 부모 없이 만든다.
        if (_wavePrefab != null)
        {
            _wave = Instantiate(_wavePrefab);
        }
    }

    // 부모 없이 만든 파형 이펙트는 몬스터와 함께 지운다.
    private void OnDestroy()
    {
        if (_wave != null)
        {
            Destroy(_wave.gameObject);
        }
    }

    // 밀쳐내기가 일어나는 설정일 때만 파형을 터뜨린다(AttackManager.PushAround와 같은 조건).
    public void Play()
    {
        if (_wave == null)
            return;

        NormalMonsterStat stat = _monster.Stat;
        if (!stat.ParryAffectsNearbyEnemies || stat.ParryPushRadius <= 0f || stat.ParryPushDistance <= 0f)
            return;

        _wave.Play(transform.position, stat.ParryPushRadius);
    }
}
