using UnityEngine;

// 보스가 은신으로 사라질 때와 다시 나타날 때 검은 연기 VFX를 터뜨린다.
// 보스 루트(BossMove 가 있는 오브젝트)에 붙인다. 은신을 쓰는 모든 패턴(은신 내려찍기·은신 회피)에 같이 적용된다.
[RequireComponent(typeof(BossMove))]
public class BossStealthVfx : MonoBehaviour
{
    [Header("사라질 때 터지는 연기 VFX (비워두면 없음. 끝나면 스스로 사라지는 프리팹)")]
    [SerializeField] private GameObject _vanishEffectPrefab;

    [Header("다시 나타날 때 터지는 연기 VFX (비워두면 없음)")]
    [SerializeField] private GameObject _appearEffectPrefab;

    private BossMove _bossMove;

    private void Awake()
    {
        _bossMove = GetComponent<BossMove>();
    }

    private void OnEnable()
    {
        _bossMove.StealthEntered += HandleStealthEntered;
        _bossMove.StealthExited += HandleStealthExited;
    }

    private void OnDisable()
    {
        _bossMove.StealthEntered -= HandleStealthEntered;
        _bossMove.StealthExited -= HandleStealthExited;
    }

    private void HandleStealthEntered(Vector3 position)
    {
        PlayEffect(_vanishEffectPrefab, position);
    }

    private void HandleStealthExited(Vector3 position)
    {
        PlayEffect(_appearEffectPrefab, position);
    }

    private void PlayEffect(GameObject effectPrefab, Vector3 position)
    {
        if (effectPrefab == null) return;

        Instantiate(effectPrefab, position, transform.rotation);
    }
}
