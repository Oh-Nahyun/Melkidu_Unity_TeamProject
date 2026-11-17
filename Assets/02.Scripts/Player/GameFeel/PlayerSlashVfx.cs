using UnityEngine;

public class PlayerSlashVfx : MonoBehaviour
{
    [Header("칼끝")]
    [SerializeField] private Transform _rightBladeTip;
    [SerializeField] private Transform _leftBladeTip;

    [Header("한손검")]
    [SerializeField] private SwordSlashTrail _oneHandSlashPrefab;

    [SerializeField]
    private SlashTrailData[] _oneHandSlashes =
    {
        new SlashTrailData("한손 1타", SlashBlade.Right, 0.2f, 0.16f, 1.45f, 1.0f, new Vector3(0f, 1.0f, 0f)),
        new SlashTrailData("한손 2타", SlashBlade.Right, 0.2f, 0.16f, 1.45f, 1.0f, new Vector3(0f, 1.0f, 0f)),
        new SlashTrailData("한손 3타", SlashBlade.Right, 0.2f, 0.16f, 1.45f, 1.0f, new Vector3(0f, 1.0f, 0f)),
        new SlashTrailData("한손 4타", SlashBlade.Right, 0.22f, 0.18f, 1.55f, 1.1f, new Vector3(0f, 1.0f, 0f)),
        new SlashTrailData("한손 강공격", SlashBlade.Right, 0.25f, 0.2f, 1.7f, 1.2f, new Vector3(0f, 1.0f, 0f))
    };

    [Header("쌍검")]
    [SerializeField] private SwordSlashTrail _dualBladeSlashPrefab;

    [SerializeField]
    private SlashTrailData[] _dualBladeSlashes =
    {
        new SlashTrailData("쌍검 1타 첫 번째", SlashBlade.Right, 0.15f, 0.14f, 1.35f, 0.9f, new Vector3(0f, 1.0f, 0f)),
        new SlashTrailData("쌍검 1타 두 번째", SlashBlade.Left, 0.15f, 0.14f, 1.35f, 0.9f, new Vector3(0f, 1.0f, 0f)),
        new SlashTrailData("쌍검 2타 첫 번째", SlashBlade.Right, 0.15f, 0.14f, 1.35f, 0.9f, new Vector3(0f, 1.0f, 0f)),
        new SlashTrailData("쌍검 2타 두 번째", SlashBlade.Left, 0.15f, 0.14f, 1.35f, 0.9f, new Vector3(0f, 1.0f, 0f)),
        new SlashTrailData("쌍검 3타 첫 번째", SlashBlade.Right, 0.15f, 0.14f, 1.35f, 0.9f, new Vector3(0f, 1.0f, 0f)),
        new SlashTrailData("쌍검 3타 두 번째", SlashBlade.Left, 0.15f, 0.14f, 1.35f, 0.9f, new Vector3(0f, 1.0f, 0f)),
        new SlashTrailData("쌍검 4타 첫 번째", SlashBlade.Right, 0.15f, 0.14f, 1.35f, 0.9f, new Vector3(0f, 1.0f, 0f)),
        new SlashTrailData("쌍검 4타 두 번째", SlashBlade.Left, 0.15f, 0.14f, 1.35f, 0.9f, new Vector3(0f, 1.0f, 0f)),
        new SlashTrailData("쌍검 회전 베기", SlashBlade.Right, 0.4f, 0.25f, 2.0f, 1.5f, new Vector3(0f, 0.4f, 0f))
    };

    public void Play(int slashIndex, bool isDualBlade)
    {
        SwordSlashTrail prefab = isDualBlade ? _dualBladeSlashPrefab : _oneHandSlashPrefab;
        SlashTrailData[] slashes = isDualBlade ? _dualBladeSlashes : _oneHandSlashes;

        if (prefab == null) return;

        if (slashIndex < 0 || slashIndex >= slashes.Length)
        {
            Debug.LogWarning($"[PlayerSlashVfx] - {slashIndex}번 슬래시 데이터가 없습니다.");
            return;
        }

        SlashTrailData data = slashes[slashIndex];
        Transform bladeTip = data.Blade == SlashBlade.Left ? _leftBladeTip : _rightBladeTip;

        if (bladeTip == null || !bladeTip.gameObject.activeInHierarchy) return;

        SwordSlashTrail trail = Instantiate(prefab, Vector3.zero, Quaternion.identity);
        trail.Play(bladeTip, transform, data);
    }
}
