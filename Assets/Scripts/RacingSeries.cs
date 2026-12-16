using System;
using System.Collections.Generic;
using UnityEngine;

public static class RacingSeries
{
    public enum Chassis { Balanced, Lightweight, Heavy }
    public static readonly string[] ChassisNames = { "均衡", "轻型", "重型" };
    public static int CompletedTotal => PlayerPrefs.GetInt("Alder.CompletedRaces", 0);
    public static int Unlocked => Mathf.Min(3, CompletedTotal + 1);
    public static bool Active { get; private set; }
    public static bool InRace { get; private set; }
    public static int Length { get; private set; }
    public static int Finished { get; private set; }
    public static int Course => Length == 3 ? Mathf.Min(2, Finished) : 0;
    public static string CourseName => Course == 0 ? UiLanguage.Text("Alder · 常规环道") : Course == 1 ? UiLanguage.Text("Alder · 高速追逐") : UiLanguage.Text("Alder · 湿地争位");
    public static int Funds { get; private set; }
    public static int LastRank { get; private set; }
    public static int GridRank { get; private set; }
    public static int LastPoints => LastCompleted ? Mathf.Max(1, 4 - LastRank) : 0;
    public static void RecordGridRank(int rank)
    {
        if (InRace) GridRank = rank;
    }
    public static int Points { get; private set; }
    private static int[] opponentPoints = Array.Empty<int>();
    private static readonly bool[] finishes = new bool[3];
    public static int DriverCount => 1 + opponentPoints.Length;
    public static int DriverPoints(int driver) => driver == 0 ? Points : opponentPoints[driver - 1];
    public static bool CompletedRace(int index) => finishes[index];
    public static float LastTime { get; private set; }
    public static Chassis Frame { get; private set; }
    private static readonly CarUpgradePart[] slots = new CarUpgradePart[3];
    private static string LobbySlotKey(int index) => "Alder.NextRunSlot." + index;
    private static CarUpgradePart LobbySlot(int index)
    {
        string id = PlayerPrefs.GetString(LobbySlotKey(index));
        return string.IsNullOrEmpty(id) ? null : Resources.Load<CarUpgradePart>("UpgradeParts/" + id);
    }
    public static CarUpgradePart Slot(int index) => Preparing || InRace ? slots[index] : LobbySlot(index);
    public static CarController.PitPackage InstalledPackage { get; private set; }
    public static int RaceDefaultPitCard { get; private set; }
    public static int RaceAlternatePitCard { get; private set; } = 1;
    public static string LastPitResult { get; private set; } = "";
    public static void InstallPackage(CarController.PitPackage package)
    {
        if(InRace) InstalledPackage=package;
    }
    public static void RecordPitResult(string result)
    {
        if (InRace) LastPitResult = result;
    }
    public static bool Preparing => Active && !InRace && Finished < Length;
    public static void SelectFrame(Chassis frame)
    {
        if(Preparing && Finished==0 && (int)frame>=0 && (int)frame<Unlocked) Frame=frame;
    }
    public static int FreeSlot
    {
        get
        {
            for (int i = 0; i < slots.Length; i++)
                if (!Slot(i)) return i;
            return -1;
        }
    }

    private static readonly int[] placingCash = { 40, 30, 20, 15, 10, 5 };
    private static readonly int[][] lessons = {
        new[] { 0, 1, 2, 3, 4, 5 }, new[] { 4, 3, 5, 1, 2, 0 }, new[] { 2, 1, 5, 0, 3, 4 }
    };
    private static readonly List<CarUpgradePart> offers = new List<CarUpgradePart>(3);
    private static CarUpgradePart[] catalogue;
    public static IReadOnlyList<CarUpgradePart> Offers => offers;
    public static int Seed { get; private set; }
    public static bool Tutorial { get; private set; }
    public static CarUpgradePart PurchaseThisStage { get; private set; }
    public const int NitroPrice = 10, NitroCapacity = 10;
    private const string NitroKey = "Alder.NitroStock";
    internal const string RewardNitroKey = "Alder.DailyRewards.Nitro";

    // Keep unclaimed overflow from daily rewards until the next visit to the garage.
    public static int NitroStock => Mathf.Clamp(PlayerPrefs.GetInt(NitroKey, 3), 0, NitroCapacity);

    internal static void LoadRewardNitro()
    {
        int rewards = PlayerPrefs.GetInt(RewardNitroKey);
        int transfer = Mathf.Min(rewards, NitroCapacity - NitroStock);
        if (transfer <= 0) return;
        PlayerPrefs.SetInt(NitroKey, NitroStock + transfer);
        PlayerPrefs.SetInt(RewardNitroKey, rewards - transfer);
        PlayerPrefs.Save();
    }

    public static bool BuyNitro()
    {
        if (InRace || NitroStock >= NitroCapacity) return false;
        if (Preparing)
        {
            if (Funds < NitroPrice) return false;
            Funds -= NitroPrice;
        }
        else
        {
            if (MainLobby.Coins < NitroPrice) return false;
            PlayerPrefs.SetInt(MainLobby.CoinBalanceKey, MainLobby.Coins - NitroPrice);
        }
        PlayerPrefs.SetInt(NitroKey, NitroStock + 1);
        PlayerPrefs.Save();
        return true;
    }

    internal static void UpdateNitroStock(int remaining, bool spent)
    {
        PlayerPrefs.SetInt(NitroKey, Mathf.Clamp(remaining, 0, NitroCapacity));
        if (spent) AchievementProgress.Record(AchievementProgress.Stat.NitroUses);
        PlayerPrefs.Save();
    }

    public static bool Purchased => PurchaseThisStage != null;
    public static int LastBonus { get; private set; }
    public static int LastReward => 60 + LastBonus;
    public static bool LastCompleted { get; private set; }

    private static void Deal()
    {
        offers.Clear();
        PurchaseThisStage = null;
        if (Finished >= Length) return;
        if (catalogue == null)
        {
            catalogue = Resources.LoadAll<CarUpgradePart>("UpgradeParts");
            Array.Sort(catalogue, (a,b) => string.CompareOrdinal(a.name,b.name));
        }
        // The numbered asset names are the stable catalogue IDs.
        CarUpgradePart[] candidates;
        if (Tutorial)
        {
            candidates = Array.ConvertAll(lessons[Finished], index => catalogue[index]);
        }
        else
        {
            candidates = (CarUpgradePart[])catalogue.Clone();
            var random = new System.Random(unchecked(Seed + Finished * 1000003));
            for (int i = candidates.Length - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
            }
        }
        // Filter after shuffling so earlier purchases cannot change the candidate order.
        foreach (var part in candidates)
        {
            if (IsEquipped(part)) continue;
            offers.Add(part);
            if (offers.Count == 3) break;
        }
    }

    public static bool IsEquipped(CarUpgradePart part)
    {
        for (int i = 0; i < slots.Length; i++)
        {
            var owned = Slot(i);
            if (owned && owned.displayName == part.displayName) return true;
        }
        return false;
    }

    public static void EnsureSeries(bool series)
    {
        if (!InRace && (!Preparing || Length != (series ? 3 : 1)))
            Begin(series);
    }

    public static void Begin(bool series, int? seed = null, bool? tutorial = null)
    {
        Active = true;
        InRace = false;
        Length = series ? 3 : 1;
        Finished = Points = 0;
        opponentPoints = Array.Empty<int>();
        Array.Clear(finishes, 0, finishes.Length);
        Funds = 100;
        Seed = seed ?? Guid.NewGuid().GetHashCode();
        Tutorial = tutorial ?? (!seed.HasValue && PlayerPrefs.GetInt("Alder.SeriesTutorialDone",0) == 0);
        LastRank = LastBonus = 0;
        LastTime = 0f;
        LastPitResult = "";
        LastCompleted = false;
        Frame = Chassis.Balanced;
        InstalledPackage=CarController.PitPackage.None;
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i] = LobbySlot(i);
            PlayerPrefs.DeleteKey(LobbySlotKey(i));
        }
        PlayerPrefs.Save();
        Deal();
    }

    public static bool StartRace()
    {
        if (!Active || InRace || Finished >= Length) return false;
        LoadRewardNitro();
        RaceDefaultPitCard = CanvasScreenSwitcher.DefaultPitCard;
        RaceAlternatePitCard = CanvasScreenSwitcher.AlternatePitCard;
        LastPitResult = "";
        InRace = true;
        GridRank = 0;
        return true;
    }

    public static void CancelRaceStart() => InRace = false;

    public static bool FinishRace(int rank, float seconds, bool completed = true, int[] rivalRanks = null)
    {
        if (!InRace) return false;
        InRace = false;
        LastCompleted = completed;
        LastRank = completed ? rank : 0;
        LastTime = seconds;
        finishes[Finished] = completed;
        if (rivalRanks != null)
        {
            Array.Resize(ref opponentPoints, rivalRanks.Length);
            for (int i = 0; i < rivalRanks.Length; i++)
                opponentPoints[i] += Mathf.Max(1, 4 - rivalRanks[i]);
        }
        Finished++;
        LastBonus = completed && rank >= 1 && rank <= placingCash.Length ? placingCash[rank-1] : 0;
        Funds += LastReward;
        MainLobby.CreditCoins(LastReward);
        if (completed && rank == 1)
        {
            AchievementProgress.Record(AchievementProgress.Stat.Wins);
            if (GridRank == 1) AchievementProgress.Record(AchievementProgress.Stat.PoleWins);
            if (rivalRanks != null && rivalRanks.Length > 0 && GridRank == rivalRanks.Length + 1)
                AchievementProgress.Record(AchievementProgress.Stat.Comebacks);
        }
        if (completed)
        {
            PlayerCareerStats.RecordFinish(rank);
            Points += LastPoints;
            PlayerPrefs.SetInt("Alder.CompletedRaces", CompletedTotal + 1);
        }
        if (Finished == Length)
        {
            Funds = 0;
            InstalledPackage=CarController.PitPackage.None;
            Array.Clear(slots, 0, slots.Length);
            if (Length == 3) PlayerPrefs.SetInt("Alder.SeriesTutorialDone", 1);
        }
        Deal();
        PlayerPrefs.Save();
        return true;
    }

    public static string Buy(CarUpgradePart part, int replace)
    {
        if (!Active || InRace || Finished >= Length || !part) return UiLanguage.Text("当前无法购买");
        if (Purchased) return UiLanguage.Text("本次商店已购买");
        if (!offers.Contains(part)) return UiLanguage.Text("此配件不在本次报价中");
        if (IsEquipped(part)) return UiLanguage.Text("本轮已装备同名配件");
        int slot = FreeSlot;
        if (slot < 0) slot = replace;
        if (slot < 0 || slot >= slots.Length) return UiLanguage.Text("先点选要替换的槽位");
        int refund = slots[slot] ? slots[slot].price / 2 : 0;
        if (Funds + refund < part.price) return UiLanguage.Text("资金不足");
        Funds += refund - part.price;
        slots[slot] = part;
        PurchaseThisStage = part;
        AchievementProgress.Record(AchievementProgress.Stat.UpgradePurchases);
        PlayerPrefs.Save();
        return refund > 0 ? UiLanguage.Format("已替换，回收 {0}", refund) : UiLanguage.Text("已装配");
    }

    public static string BuyWithLobbyCoins(CarUpgradePart part, int replace)
    {
        if (Preparing || InRace || !part) return UiLanguage.Text("当前无法使用大厅金币购买");
        if (IsEquipped(part)) return UiLanguage.Text("已装配该配件");
        int slot = FreeSlot;
        if (slot < 0) slot = replace;
        if (slot < 0 || slot >= slots.Length) return UiLanguage.Text("请选择要替换的槽位");
        var previous = LobbySlot(slot);
        int refund = previous ? previous.price / 2 : 0;
        int balance = MainLobby.Coins + refund - part.price;
        if (balance < 0) return UiLanguage.Text("金币不足");
        PlayerPrefs.SetInt(MainLobby.CoinBalanceKey, balance);
        PlayerPrefs.SetString(LobbySlotKey(slot), part.name);
        AchievementProgress.Record(AchievementProgress.Stat.UpgradePurchases);
        PlayerPrefs.Save();
        return UiLanguage.Format("已装配{0}，下一轮生效", part.LocalizedName);
    }
}
