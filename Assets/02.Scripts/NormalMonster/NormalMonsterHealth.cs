using UnityEngine;

// 일반 몬스터가 받는 피격을 처리한다. 체력만 깎고, 그 뒤의 반응(피격 경직·사망)은 NormalMonsterAI에 알려 상태가 처리하게 한다.
// 피격·사망 애니메이션은 Hit·Dead 상태가 재생한다.
[RequireComponent(typeof(NormalMonster))]
[RequireComponent(typeof(NormalMonsterAI))]
public class NormalMonsterHealth : MonoBehaviour, IDamageable
{
    [Tooltip("피해를 입을 때 맞은 위치에서 재생하는 피격음. 큐에 클립이 여러 개면 매번 무작위로 하나를 고른다. 비워 두면 소리 없이 맞는다")]
    [SerializeField]
    private SoundCue _hitSoundCue;

    private NormalMonster _normalMonster;
    private NormalMonsterAI _ai;

    // 맞은 자리에서 피를 뿜는 컴포넌트. 없으면 피 없이 맞는다.
    private NormalMonsterBloodEffect _bloodEffect;

    private void Awake()
    {
        _normalMonster = GetComponent<NormalMonster>();
        _ai = GetComponent<NormalMonsterAI>();
        _bloodEffect = GetComponent<NormalMonsterBloodEffect>();
    }

    public void TakeDamage(DamageInfo damageInfo)
    {
        // 1. 이미 체력이 0 이하이거나 소환 중(무적)이면 아무것도 하지 않는다.
        if (_normalMonster.IsDead || _ai.IsSpawning)
        {
            return;
        }

        // 2. 피해량만큼 체력을 줄인다.
        _normalMonster.DecreaseHealth(damageInfo.Damage);

        // 3. 맞은 위치에서 피격음을 낸다. 죽는 일격에도 소리가 나야 하므로 사망 판단보다 먼저 재생한다.
        PlayHitSound(damageInfo.HitPoint);

        // 맞은 자리에서 피를 뿜는다. 죽는 일격이면 더 많이 뿜는다.
        if (_bloodEffect != null)
        {
            _bloodEffect.Spray(damageInfo, _normalMonster.IsDead);
        }

        // 4. 피해를 받았다고 AI에 알린다. 죽었으면 Dead, 아니면 Hit 상태로 갈지는 AI가 정한다.
        _ai.NotifyDamaged(damageInfo);
    }

    // 피격음을 재생한다. 몬스터가 풀로 돌아가도 끝까지 들리도록 핸들을 보관하지 않는다.
    private void PlayHitSound(Vector3 hitPoint)
    {
        if (_hitSoundCue == null || SoundManager.Instance == null)
            return;

        SoundManager.Instance.Play(_hitSoundCue, hitPoint);
    }
}
