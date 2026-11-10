using UnityEngine;

// 임시 플레이어 체력 + 전투 디버그 HUD (테스트용).
// 실제 플레이어 체력/HUD 시스템이 나오면 삭제한다.
public class PlayerHealthTest : MonoBehaviour, IDamageable
{
    [SerializeField] private float _maxHealth = 200f;

    private float _health;

    private EliteDamageable _elite;
    private ParryStack _eliteParry;

    public bool IsDead => _health <= 0f;
    public float Health => _health;
    public float MaxHealth => _maxHealth;

    private void Awake()
    {
        _health = _maxHealth;
    }

    private void Start()
    {
        _elite = FindFirstObjectByType<EliteDamageable>();

        if (_elite != null)
        {
            _eliteParry = _elite.GetComponent<ParryStack>();
        }
    }

    public void TakeDamage(DamageInfo damageInfo)
    {
        if (IsDead)
        {
            return;
        }

        _health = Mathf.Max(0f, _health - damageInfo.Damage);
        Debug.Log($"[PlayerHealthTest] 피격 -{damageInfo.Damage:0} → HP {_health:0}/{_maxHealth:0}");
    }

    // 테스트용 디버그 HUD.
    private void OnGUI()
    {
        GUI.Label(new Rect(20f, 20f, 460f, 24f), $"플레이어 HP  {_health:0} / {_maxHealth:0}");

        if (IsDead)
        {
            GUI.Label(new Rect(20f, 44f, 460f, 24f), "사망");
        }

        if (_elite != null)
        {
            string eliteHealth = _elite.IsDead ? "사망" : $"{_elite.Health:0} / {_elite.MaxHealth:0}";

            GUI.Label(new Rect(20f, 68f, 460f, 24f), $"엘리트 HP  {eliteHealth}");

            if (_eliteParry != null)
            {
                string groggy = _eliteParry.IsGroggy ? "   (그로기)" : string.Empty;
                GUI.Label(new Rect(20f, 92f, 460f, 24f),
                    $"패링 누적  {_eliteParry.Current} / {_eliteParry.Threshold}{groggy}");
            }
        }

        GUI.Label(new Rect(20f, 124f, 620f, 24f), "LMB 공격 / RMB 패링");
    }
}
