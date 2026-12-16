using UnityEngine;

// Pit coordinates in the signed Alder track plan, shared by the scene bake and race guidance.
public static class AlderPitLayout
{
    public const string PavementName = "Alder_PaddockForecourt";
    public const float KerbFrom = -109f, KerbTo = 114f;
    public const float GuardrailGapFrom = -100f, GuardrailGapTo = 111f;
    public const float SplitStart = -96f, SplitEnd = 106f, EntryEnd = -62f;
    public const float DeckFront = -78f;
    public const int ServiceBay = 5, MergeHold = 9, MergeEnd = 11;
    // The first box is also the reference point for baking the forecourt.
    public static readonly Vector2 Service = new Vector2(-27f, -82.1f);
    public static Vector2 Bay(int driver) => Service + Vector2.right * (17f * driver);

    public static Vector2 Waypoint(int index, int driver = 0)
    {
        var bay = Bay(driver);
        const float lane = -89.8f; // Leave a through lane beside the parked cars.
        switch (index)
        {
            case 0: return new Vector2(-78f, -98f);
            case 1: return new Vector2(-67f, -92f);
            case 2: return new Vector2(-56f, lane);
            case 3: return new Vector2(bay.x - 16f, lane);
            case 4: return new Vector2(bay.x - 4f, bay.y);
            case ServiceBay: return bay;
            case 6: return new Vector2(bay.x + 13f, lane);
            case 7: return new Vector2(44f, lane);
            case 8: return new Vector2(53f, lane);
            case MergeHold: return new Vector2(66f, lane);
            case 10: return new Vector2(83f, -92.4f);
            case MergeEnd: return new Vector2(SplitEnd, -104f);
            default: throw new System.ArgumentOutOfRangeException(nameof(index));
        }
    }
}
