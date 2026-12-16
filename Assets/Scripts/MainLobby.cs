using UnityEngine;
using UnityEngine.UI;

public sealed class MainLobby : MonoBehaviour
{
    public Button single, series, reward, inventory, settings;
    [SerializeField] private Sprite modeIdleSkin, modeSelectedSkin;
    [SerializeField] private Button modePrevious, modeNext;
    [SerializeField] private Text modeName, modeDescription, levelBadge;
    [SerializeField] private Image levelProgress;
    public Text wallet, gems, playerLevel, vehicle, stats;
    private LobbyVehicleSwitcher display;
    private float nextRewardTick;
    private InventoryPage inventoryPage;
    public bool ShortSeries { get; private set; } = true;

    internal const string CoinBalanceKey = "Alder.LobbyCoins";
    internal const string DiamondBalanceKey = "Alder.LobbyGems";
    public static int Coins => PlayerPrefs.GetInt(CoinBalanceKey, 0);
    public static int Diamonds => PlayerPrefs.GetInt(DiamondBalanceKey, 0);

    internal static void CreditCoins(int amount)
    {
        if (amount <= 0) return;
        int before = Coins;
        int after = (int)System.Math.Min(int.MaxValue, (long)before + amount);
        PlayerPrefs.SetInt(CoinBalanceKey, after);
        AchievementProgress.Record(AchievementProgress.Stat.CoinsEarned, after - before);
    }

    public void Bind(CanvasScreenSwitcher owner)
    {
        if (RacingSeries.Preparing) ShortSeries = RacingSeries.Length == 3;
        display=FindObjectOfType<LobbyVehicleSwitcher>();
        display.Changed += Refresh;
        if (single) single.onClick.AddListener(() => Choose(false));
        if (series) series.onClick.AddListener(() => Choose(true));
        if (modePrevious) modePrevious.onClick.AddListener(ToggleMode);
        if (modeNext) modeNext.onClick.AddListener(ToggleMode);
        inventoryPage=GetComponentInChildren<InventoryPage>(true);
        inventoryPage.Bind(this,owner,display);
        GetComponentInChildren<RaceSettings>(true).Bind(this,owner);
        Refresh();
    }

    private void OnDestroy(){ if(display) display.Changed -= Refresh; }
    private void Update()
    {
        if(Time.unscaledTime>=nextRewardTick)
        {
            nextRewardTick=Time.unscaledTime+1f;
            RefreshRewardBadge();
        }
    }

    private void Choose(bool value){ShortSeries=value;Refresh();}
    private void ToggleMode() => Choose(!ShortSeries);
    public void Refresh()
    {
        inventoryPage.RefreshBadge();
        wallet.text = Coins.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        gems.text = Diamonds.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        int level = 1 + RacingSeries.CompletedTotal / 3;
        playerLevel.text = levelBadge
            ? RaceDriverNames.Get(0)
            : UiLanguage.Format("玩家 <color=#FFCB4F>Lv.{0:00}</color>", level);
        if (levelBadge) levelBadge.text = level.ToString();
        if (levelProgress) levelProgress.fillAmount = (RacingSeries.CompletedTotal % 3) / 3f;
        RefreshRewardBadge();
        vehicle.text=LobbyVehicleSwitcher.ModelName+" · "+UiLanguage.Text(LobbyVehicleSwitcher.PaintNames[LobbyVehicleSwitcher.Selected]);
        stats.text=UiLanguage.Format("累计完赛 {0}　底盘 {1}/3", RacingSeries.CompletedTotal, RacingSeries.Unlocked);
        if (single) single.image.sprite = ShortSeries ? modeIdleSkin : modeSelectedSkin;
        if (series) series.image.sprite = ShortSeries ? modeSelectedSkin : modeIdleSkin;
        if (modeName) modeName.text = UiLanguage.Text(ShortSeries ? "短赛季" : "单场");
        if (modeDescription)
            modeDescription.text = ShortSeries && RacingSeries.Preparing && RacingSeries.Length == 3 && RacingSeries.Finished > 0
                ? UiLanguage.Format("继续第 {0} / {1} 场", RacingSeries.Finished + 1, RacingSeries.Length)
                : UiLanguage.Text(ShortSeries ? "连续三场比赛" : "完成一场比赛");
    }

    private void RefreshRewardBadge()
    {
        if (!reward) return;
        var dot = reward.transform.Find("RewardDot");
        if (dot) dot.gameObject.SetActive(DailyRewardsPage.CanClaimToday);
    }

}
