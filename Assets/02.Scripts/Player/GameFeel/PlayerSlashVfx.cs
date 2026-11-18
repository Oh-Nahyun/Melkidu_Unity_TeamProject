using UnityEngine;

public class PlayerSlashVfx : MonoBehaviour
{
    [Header("칼끝")]
    [SerializeField] private Transform _rightBladeTip;
    [SerializeField] private Transform _rightDualBladeTip;
    [SerializeField] private Transform _leftBladeTip;

    [Header("한손검")]
    [SerializeField] private SwordSlashTrail _oneHandSlashPrefab;

    [SerializeField]
    private SlashTrailData[] _oneHandSlashes =
    {
        SlashTrailData.FollowBlade("한손 1타", SlashBlade.Right, 0.2f, 0.18f, 1.5f, 1.1f, new Vector3(0f, 1.0f, 0f)),
        SlashTrailData.FollowBlade("한손 2타", SlashBlade.Right, 0.2f, 0.18f, 1.5f, 1.1f, new Vector3(0f, 1.0f, 0f)),
        SlashTrailData.FollowBlade("한손 3타", SlashBlade.Right, 0.2f, 0.18f, 1.5f, 1.1f, new Vector3(0f, 1.0f, 0f)),
        SlashTrailData.FollowBlade("한손 4타", SlashBlade.Right, 0.22f, 0.2f, 1.6f, 1.2f, new Vector3(0f, 1.0f, 0f)),
        SlashTrailData.FollowBlade("한손 강공격", SlashBlade.Right, 0.25f, 0.22f, 1.75f, 1.3f, new Vector3(0f, 1.0f, 0f))
    };

    [Header("쌍검")]
    [SerializeField] private SwordSlashTrail _dualBladeSlashPrefab;

    [SerializeField]
    private SlashTrailData[] _dualBladeSlashes =
    {
        SlashTrailData.FixedArc("쌍검 1타 첫 번째", 0.12f, 0.22f, 1.75f, 1.4f, new Vector3(0f, 0.9f, 0.1f), 75f, -75f, 30f, 40f),
        SlashTrailData.FixedArc("쌍검 1타 두 번째", 0.12f, 0.22f, 1.75f, 1.4f, new Vector3(0f, 0.9f, 0.1f), -75f, 75f, -30f, 40f),
        SlashTrailData.FollowBlade("쌍검 2타 첫 번째", SlashBlade.Right, 0.15f, 0.22f, 1.75f, 1.4f, new Vector3(0f, 1.0f, 0f)),
        SlashTrailData.FollowBlade("쌍검 2타 두 번째", SlashBlade.Left, 0.15f, 0.22f, 1.75f, 1.4f, new Vector3(0f, 1.0f, 0f)),
        SlashTrailData.FixedArc("쌍검 3타 첫 번째", 0.12f, 0.22f, 1.75f, 1.4f, new Vector3(0f, 0.9f, 0.1f), 80f, -80f, 12f, 40f),
        SlashTrailData.FixedArc("쌍검 3타 두 번째", 0.12f, 0.22f, 1.75f, 1.4f, new Vector3(0f, 0.9f, 0.1f), -80f, 80f, -12f, 40f),
        SlashTrailData.FixedArc("쌍검 4타 첫 번째", 0.12f, 0.24f, 1.85f, 1.5f, new Vector3(0f, 0.9f, 0.1f), 80f, -80f, 45f, 40f),
        SlashTrailData.FixedArc("쌍검 4타 두 번째", 0.12f, 0.24f, 1.85f, 1.5f, new Vector3(0f, 0.9f, 0.1f), -80f, 80f, -45f, 40f),
        SlashTrailData.FixedArc("쌍검 회전 베기", 0.35f, 0.3f, 2.3f, 1.9f, new Vector3(0f, 0.6f, 0f), 180f, -180f, 0f, 12f)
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
        Transform rightTip = isDualBlade ? _rightDualBladeTip : _rightBladeTip;
        Transform bladeTip = data.Blade == SlashBlade.Left ? _leftBladeTip : rightTip;
        bool needsBlade = data.Shape == SlashShape.FollowBlade;

        if (needsBlade && (bladeTip == null || !bladeTip.gameObject.activeInHierarchy)) return;

        SwordSlashTrail trail = Instantiate(prefab, Vector3.zero, Quaternion.identity);
        trail.Play(bladeTip, transform, data);
    }
}
