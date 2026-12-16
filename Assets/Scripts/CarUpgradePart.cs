using UnityEngine;

[CreateAssetMenu(menuName = "Racing/Upgrade Part")]
public sealed class CarUpgradePart : ScriptableObject
{
    public string displayName;
    public string LocalizedName => UiLanguage.Text(displayName);
    public string LocalizedDescription => UiLanguage.Text(description);
    [Min(0)] public int price;
    [Range(0f, .5f)] public float impulseReduction;
    public enum Mechanic { None, Slipstream, DriftExit, EfficientBoost, QuickService }
    public Mechanic mechanic;
    [TextArea] public string description;
    [Min(.01f)] public float massMultiplier = 1f;

    [Min(.01f)] public float gripMultiplier = 1f;
    [Min(.01f)] public float topSpeedMultiplier = 1f;
    [Min(.01f)] public float accelerationMultiplier = 1f;
}
