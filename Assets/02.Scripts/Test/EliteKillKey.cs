using UnityEngine;
using UnityEngine.InputSystem;

// 엘리트 즉사 키 (테스트 씬 전용). K를 누르면 살아 있는 엘리트 모두에게 최대 체력만큼 피해를 넣어 처치 연출을 확인한다.
public class EliteKillKey : MonoBehaviour
{
    // 키 안내 글자 영역 (px). EliteIntroTester 안내 바로 아래에 둔다.
    private static readonly Rect HelpRect = new Rect(10f, 200f, 420f, 30f);

    [Tooltip("피해 위치 높이 (m). 엘리트 크기 1 기준이며 크기 배율이 곱해진다")]
    [SerializeField, Min(0f)] private float _hitHeight = 2f;

    [SerializeField] private bool _showHelp = true;

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || !keyboard.kKey.wasPressedThisFrame)
            return;

        foreach (EliteRig elite in FindObjectsByType<EliteRig>(FindObjectsSortMode.None))
        {
            Kill(elite);
        }
    }

    private void OnGUI()
    {
        if (_showHelp)
        {
            GUI.Label(HelpRect, "K: 엘리트 즉사");
        }
    }

    private void Kill(EliteRig elite)
    {
        EliteDamageable damageable = elite.Damageable;
        if (damageable == null || damageable.IsDead)
            return;

        Transform target = elite.transform;
        Vector3 hitPoint = target.position + Vector3.up * (_hitHeight * elite.SizeScale);
        var info = new DamageInfo(
            damageable.MaxHealth,
            hitPoint,
            target.forward,
            false,
            false,
            KnockbackType.None,
            false
        );

        damageable.TakeDamage(info);
    }
}
