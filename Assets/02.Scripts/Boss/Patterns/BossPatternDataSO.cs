using UnityEngine;

[CreateAssetMenu(fileName = "BossPatternDataSO", menuName = "Scriptable Objects/BossPatternDataSO")]
public class BossPatternDataSO : ScriptableObject
{
    public string PatternName;
    public float Damage;
    public float Cooldown;
    public float MinDistance;
    public float MaxDistance;
    public int Weight;
    public AnimationClip Animation;
}