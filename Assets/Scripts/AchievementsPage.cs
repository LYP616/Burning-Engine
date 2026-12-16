using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using Stat = AchievementProgress.Stat;

[ExecuteAlways]
public sealed class AchievementsPage : MonoBehaviour
{
    public enum Category { All, Racing, Cars, Team, World }
    public enum Destination { Race, Shop }

    [Serializable]
    public struct Card
    {
        public string id;
        public Category category;
        public Stat stat;
        public Destination destination;
        [Min(1)] public int target, coins;
        public RectTransform root;
        public Image plate, medal, fill;
        public Text value, reward, actionLabel;
        public Button action;
    }

    [SerializeField] private RectTransform layout;
    [SerializeField] private Button entry, back;
    [SerializeField] private Button[] filters;
    [SerializeField] private Card[] cards;
    [SerializeField] private Text wallet, energy, completion;
    [SerializeField] private Image completionFill;
    [SerializeField] private Sprite pendingPlate, readyPlate, claimedPlate, goldMedal, mutedMedal;
    [SerializeField] private Sprite blueFill, greenFill, blueButton, goldButton, darkButton;
    private Category filter;
    private CanvasScreenSwitcher menu;
    private MainLobby lobby;
    private UpgradeShop shop;
    private Vector2[] positions;
    private Transform rewardDot;

    public void Bind(CanvasScreenSwitcher owner, MainLobby home)
    {
        if (!entry) return;
        menu = owner;
        lobby = home;
        shop = menu.GetComponentInChildren<UpgradeShop>(true);
        rewardDot = entry.transform.Find("RewardDot");
        entry.onClick.AddListener(Open);
        back.onClick.AddListener(Close);
        for (int i = 0; i < filters.Length; i++)
        {
            var selected = (Category)i;
            filters[i].onClick.AddListener(() => { filter = selected; Refresh(); });
        }
        positions = new Vector2[cards.Length];
        for (int i = 0; i < cards.Length; i++)
        {
            var card = cards[i];
            positions[i] = card.root.anchoredPosition;
            card.action.onClick.AddListener(() => Act(card));
        }
        RefreshBadge();
    }

    private void Open()
    {
        menu.Show(-1);
        gameObject.SetActive(true);
        filter = Category.All;
        Refresh();
        filters[0].Select();
    }

    private void Close()
    {
        gameObject.SetActive(false);
        menu.Show(0);
        entry.Select();
    }

    private void Act(Card card)
    {
        if (card.stat == Stat.Unavailable || AchievementProgress.Claimed(card.id)) return;
        if (AchievementProgress.Get(card.stat) >= card.target)
        {
            if (AchievementProgress.TryClaim(card.id, card.stat, card.target, card.coins))
            {
                lobby.Refresh();
                RefreshBadge();
                Refresh();
                filters[(int)filter].Select();
            }
            return;
        }
        gameObject.SetActive(false);
        if (card.destination == Destination.Shop && shop) shop.OpenFromLobby();
        else menu.StartFromLobby();
    }

    private void RefreshBadge()
    {
        if (!rewardDot) return;
        int ready = 0;
        foreach (var card in cards)
            if (card.stat != Stat.Unavailable && AchievementProgress.Get(card.stat) >= card.target &&
                !AchievementProgress.Claimed(card.id)) ready++;
        rewardDot.gameObject.SetActive(ready > 0);
        var label = rewardDot.GetComponentInChildren<Text>(true);
        if (label) label.text = ready.ToString(CultureInfo.InvariantCulture);
    }

    private void Refresh()
    {
        wallet.text = MainLobby.Coins.ToString("N0", CultureInfo.InvariantCulture);
        energy.text = DailyRewardsPage.EnergyDisplay;
        for (int i = 0; i < filters.Length; i++)
            filters[i].image.sprite = i == (int)filter ? goldButton : blueButton;

        int done = 0, visible = 0;
        foreach (var card in cards)
        {
            bool locked = card.stat == Stat.Unavailable;
            int current = Mathf.Clamp(AchievementProgress.Get(card.stat), 0, card.target);
            bool claimed = !locked && AchievementProgress.Claimed(card.id);
            bool finished = !locked && (claimed || current >= card.target);
            if (finished) done++;
            bool shown = filter == Category.All || filter == card.category;
            card.root.gameObject.SetActive(shown);
            if (!shown) continue;

            card.root.anchoredPosition = positions[visible++];
            card.plate.sprite = claimed ? claimedPlate : finished ? readyPlate : pendingPlate;
            card.medal.sprite = finished ? goldMedal : mutedMedal;
            card.fill.sprite = finished ? greenFill : blueFill;
            card.fill.fillAmount = finished ? 1f : current / (float)card.target;
            card.value.text = locked ? "—" : finished ? UiLanguage.Text("达成") : $"{Compact(current)}/{Compact(card.target)}";
            card.reward.text = Compact(card.coins);
            card.action.interactable = !locked && !claimed;
            card.action.image.sprite = locked || claimed ? darkButton : finished ? goldButton : blueButton;
            card.actionLabel.text = UiLanguage.Text(locked ? "未开放" : claimed ? "已领取" : finished ? "领取" : "前往");
        }
        completion.text = UiLanguage.Format("已达成 {0}/{1}", done, cards.Length);
        completionFill.fillAmount = done / (float)cards.Length;
    }

    private static string Compact(int value)
    {
        if (value >= 1000000) return (value / 1000000f).ToString("0.#", CultureInfo.InvariantCulture) + "M";
        if (value >= 1000) return (value / 1000f).ToString("0.#", CultureInfo.InvariantCulture) + "K";
        return value.ToString(CultureInfo.InvariantCulture);
    }

    private void Update()
    {
        if (Application.isPlaying && menu && PcPlayerWindow.BackPressed) Close();
    }

    private void OnEnable() => Fit();
    private void OnRectTransformDimensionsChange() => Fit();

    private void Fit()
    {
        if (!layout || !(transform is RectTransform viewport)) return;
        var available = viewport.rect.size;
        var design = layout.sizeDelta;
        if (available.x <= 0 || available.y <= 0 || design.x <= 0 || design.y <= 0) return;
        float scale = Mathf.Min(available.x / design.x, available.y / design.y);
        layout.localScale = new Vector3(scale, scale, 1);
    }
}
