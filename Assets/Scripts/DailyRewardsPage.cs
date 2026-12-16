using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

[ExecuteAlways]
public sealed class DailyRewardsPage : MonoBehaviour
{
    [Serializable]
    public struct Reward
    {
        [Min(0)] public int coins, energy, nitro;
    }

    [Serializable]
    private struct DayCard
    {
        public Image background, selection, lockIcon, checkIcon;
        public CanvasGroup rewardArt;
        public Text amount, unit, bonus;
        public Button claim;
    }

    [Serializable]
    private struct RewardReceipt
    {
        public GameObject root;
        public Text amount;
    }

    private readonly struct Progress
    {
        public readonly int Claimed;
        public readonly bool CanClaim;
        public Progress(int claimed, bool canClaim) { Claimed = claimed; CanClaim = canClaim; }
    }

    private const string DayKey = "Alder.DailyRewards.LastClaim";
    private const string StreakKey = "Alder.DailyRewards.Streak";
    private const string EnergyKey = "Alder.DailyRewards.Energy";
    private const string LegacyDayKey = "Alder.RewardDay";
    private const int Days = 7, EnergyCapacity = 10;
    private const string DateFormat = "yyyyMMdd";
    private static readonly CultureInfo Format = CultureInfo.InvariantCulture;
    private static readonly Color Done = new Color32(135, 231, 94, 255);
    private static readonly Color Ready = new Color32(255, 228, 93, 255);
    private static readonly Color Pending = new Color32(49, 40, 99, 255);

    [SerializeField] private RectTransform layout;
    [SerializeField] private Button back, dismissReceipt;
    [SerializeField] private Text coins, energy, streak, nextReward;
    [SerializeField] private Sprite lockedSkin, claimedSkin, availableSkin;
    [SerializeField] private DayCard[] dayCards;
    [SerializeField] private Image[] streakSegments;
    [SerializeField] private RewardReceipt coinReceipt, energyReceipt, nitroReceipt;
    [SerializeField] private Reward[] rewards =
    {
        new Reward { coins = 5000 },
        new Reward { energy = 2 },
        new Reward { coins = 10000 },
        new Reward { nitro = 1 },
        new Reward { coins = 25000 },
        new Reward { energy = 5 },
        new Reward { coins = 100000, energy = 10 }
    };

    private CanvasScreenSwitcher menu;
    private Button entry;
    private float nextTick;
    public static bool CanClaimToday => ReadProgress(DateTime.Now).CanClaim;
    public static string EnergyDisplay => $"{Number(PlayerPrefs.GetInt(EnergyKey))}/{EnergyCapacity}";

    public void Bind(CanvasScreenSwitcher owner, Button dailyEntry)
    {
        menu = owner;
        entry = dailyEntry;
        entry.onClick.AddListener(Open);
        back.onClick.AddListener(Close);
        dismissReceipt.onClick.AddListener(Dismiss);
        for (int i = 0; i < dayCards.Length; i++)
        {
            int day = i;
            dayCards[i].claim.onClick.AddListener(() => Claim(day));
        }
    }

    private static Progress ReadProgress(DateTime now)
    {
        var last = ReadDate(DayKey);
        if (!last.HasValue)
            return new Progress(0, (ReadDate(LegacyDayKey) ?? DateTime.MinValue) < now.Date);
        var daysSinceClaim = (now.Date - last.Value).Days;
        var claimed = Mathf.Clamp(PlayerPrefs.GetInt(StreakKey), 0, Days);
        if (daysSinceClaim <= 0) return new Progress(claimed, false);
        return new Progress(daysSinceClaim == 1 && claimed < Days ? claimed : 0, true);
    }

    private static DateTime? ReadDate(string key) =>
        DateTime.TryParseExact(PlayerPrefs.GetString(key), DateFormat, Format, DateTimeStyles.None, out var date)
            ? date : (DateTime?)null;

    private void Open()
    {
        menu.Show(-1);
        dismissReceipt.gameObject.SetActive(false);
        gameObject.SetActive(true);
        Refresh();
        back.Select();
    }

    private void Close()
    {
        gameObject.SetActive(false);
        menu.Show(0);
        entry.Select();
    }

    private void Dismiss()
    {
        dismissReceipt.gameObject.SetActive(false);
        back.Select();
    }

    private void Claim(int day)
    {
        var now = DateTime.Now;
        var progress = ReadProgress(now);
        if (!progress.CanClaim || day != progress.Claimed || day >= rewards.Length) return;
        var reward = rewards[day];
        MainLobby.CreditCoins(reward.coins);
        Credit(EnergyKey, reward.energy);
        Credit(RacingSeries.RewardNitroKey, reward.nitro);
        PlayerPrefs.SetInt(StreakKey, day + 1);
        PlayerPrefs.SetString(DayKey, now.ToString(DateFormat, Format));
        PlayerPrefs.Save();
        Refresh();
        SetReceipt(coinReceipt, reward.coins);
        SetReceipt(energyReceipt, reward.energy);
        SetReceipt(nitroReceipt, reward.nitro);
        dismissReceipt.gameObject.SetActive(true);
        dismissReceipt.Select();
    }

    private static void Credit(string key, int amount)
    {
        if (amount > 0)
            PlayerPrefs.SetInt(key, (int)Math.Min(int.MaxValue, (long)PlayerPrefs.GetInt(key) + amount));
    }

    private static void SetReceipt(RewardReceipt receipt, int amount)
    {
        receipt.amount.text = "+" + Number(amount);
        receipt.root.SetActive(amount > 0);
    }

    private void Update()
    {
        if (!Application.isPlaying || !menu) return;
        if (PcPlayerWindow.BackPressed)
        {
            if (dismissReceipt.gameObject.activeSelf) Dismiss();
            else Close();
            return;
        }
        if (Time.unscaledTime < nextTick) return;
        nextTick = Time.unscaledTime + 1f;
        Refresh();
    }

    private void Refresh()
    {
        var now = DateTime.Now;
        var progress = ReadProgress(now);
        coins.text = Number(MainLobby.Coins);
        energy.text = EnergyDisplay;
        streak.text = UiLanguage.Format("连续 · {0} 天", progress.Claimed);
        var lastClaim = ReadDate(DayKey) ?? ReadDate(LegacyDayKey);
        var nextDate = lastClaim.HasValue && lastClaim.Value >= now.Date && lastClaim.Value < DateTime.MaxValue.Date
            ? lastClaim.Value.AddDays(1) : now.Date.AddDays(1);
        var remaining = nextDate - now;
        var countdown = $"{(int)remaining.TotalHours:00}:{remaining.Minutes:00}:{remaining.Seconds:00}";
        nextReward.text = UiLanguage.Format(progress.CanClaim ? "本次奖励剩余 {0}" : "下次奖励 {0}", countdown);
        for (int i = 0; i < dayCards.Length; i++)
        {
            var card = dayCards[i];
            var reward = rewards[i];
            bool claimed = i < progress.Claimed;
            bool available = progress.CanClaim && i == progress.Claimed;
            bool locked = !available && !claimed;
            if (i != Days - 1) card.background.sprite = available ? availableSkin : claimed ? claimedSkin : lockedSkin;
            if (card.selection) card.selection.enabled = available;
            card.lockIcon.enabled = locked;
            card.checkIcon.enabled = claimed;
            card.claim.gameObject.SetActive(available);
            card.rewardArt.alpha = claimed ? .48f : locked && i != Days - 1 ? .72f : 1f;
            if (card.bonus)
            {
                card.amount.text = UiLanguage.Format("{0} 金币", Number(reward.coins));
                card.bonus.text = UiLanguage.Format("+{0} 能量", Number(reward.energy));
            }
            else
            {
                card.amount.text = Number(reward.coins > 0 ? reward.coins : reward.energy > 0 ? reward.energy : reward.nitro);
                card.unit.text = UiLanguage.Text(reward.coins > 0 ? "金币" : reward.energy > 0 ? "能量" : "氮气道具");
            }
            streakSegments[i].color = claimed ? Done : available ? Ready : Pending;
        }
    }

    private static string Number(int amount) => amount.ToString("N0", Format);

    private void OnEnable() => Fit();
    private void OnRectTransformDimensionsChange() => Fit();

    private void Fit()
    {
        if (!layout || !(transform is RectTransform viewport)) return;
        var available = viewport.rect.size;
        var design = layout.sizeDelta;
        if (available.x <= 0f || available.y <= 0f || design.x <= 0f || design.y <= 0f) return;
        float scale = Mathf.Min(available.x / design.x, available.y / design.y);
        layout.localScale = new Vector3(scale, scale, 1f);
    }
}
