using System;
using UnityEngine;

public static class AchievementProgress
{
    public enum Stat { Unavailable, Wins, PoleWins, NitroUses, Comebacks, UpgradePurchases, FastPitStops, CoinsEarned }
    private const string Prefix = "Alder.Achievements.";
    public static int Get(Stat stat) => stat == Stat.Unavailable ? 0 : PlayerPrefs.GetInt(Prefix + stat);
    public static bool Claimed(string id) => PlayerPrefs.GetInt(Prefix + "Claimed." + id) != 0;

    internal static void Record(Stat stat, int amount = 1)
    {
        if (stat == Stat.Unavailable || amount <= 0) return;
        PlayerPrefs.SetInt(Prefix + stat, (int)Math.Min(int.MaxValue, (long)Get(stat) + amount));
    }

    public static bool TryClaim(string id, Stat stat, int target, int coins)
    {
        if (string.IsNullOrEmpty(id) || stat == Stat.Unavailable || target <= 0 ||
            coins <= 0 || Get(stat) < target || Claimed(id)) return false;
        PlayerPrefs.SetInt(Prefix + "Claimed." + id, 1);
        MainLobby.CreditCoins(coins);
        PlayerPrefs.Save();
        return true;
    }
}
