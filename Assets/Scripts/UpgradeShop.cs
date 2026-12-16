using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

[ExecuteAlways]
public sealed class UpgradeShop : MonoBehaviour
{
    public CarUpgradePart[] catalogue;
    public Button[] offers, slots, entrances;
    public Image[] offerHighlights, slotHighlights, priceIcons;
    public Text[] slotLabels, prices, partNames;
    public RectTransform layout;
    public Button purchase, back, startRace, recommendation;
    public Button buyNitro;
    public Text nitroOffer;
    public Text heading, balance, currencyName, summaryBalance, racePrize;
    public Text selection, description, status, purchaseLabel, startLabel;

    private CanvasScreenSwitcher menu;
    private int selected, replacement;
    private Action returnToCaller;

    private void OnEnable() => FitLayout();
    private void OnRectTransformDimensionsChange() => FitLayout();

    private void FitLayout()
    {
        if (!layout) return;
        var size = ((RectTransform)transform).rect.size;
        var design = layout.sizeDelta;
        if (size.x <= 0f || size.y <= 0f || design.x <= 0f || design.y <= 0f) return;
        float scale = Mathf.Min(size.x / design.x, size.y / design.y);
        layout.localScale = new Vector3(scale, scale, 1f);
    }

    public void Bind(CanvasScreenSwitcher owner)
    {
        menu = owner;
        if (entrances.Length > 0 && entrances[0])
            entrances[0].onClick.AddListener(OpenFromLobby);
        for (int i = 0; i < offers.Length; i++)
        {
            int index = i;
            offers[i].onClick.AddListener(() => SelectPart(index));
        }
        for (int i = 0; i < slots.Length; i++)
        {
            int index = i;
            slots[i].onClick.AddListener(() => { replacement = index; Refresh(); });
        }
        recommendation.onClick.AddListener(() =>
        {
            int index = RecommendedPart();
            if (index >= 0) SelectPart(index);
        });
        buyNitro.onClick.AddListener(() =>
        {
            if (RacingSeries.BuyNitro()) Refresh();
        });
        purchase.onClick.AddListener(BuyOrReturn);
        startRace.onClick.AddListener(() =>
        {
            if (RacingSeries.Preparing) menu.StartPreparedRace();
            else menu.StartFromLobby();
        });
        back.onClick.AddListener(Return);
    }

    public void OpenForTuning(CarUpgradePart part, int slot, Action onReturn)
    {
        Open(onReturn);
        if (!RacingSeries.Purchased && part && RacingSeries.Offers.Contains(part))
            selected = Array.IndexOf(catalogue, part);
        replacement = slot >= 0 && slot < slots.Length ? slot : -1;
        Refresh();
    }

    private void Return()
    {
        var resume = returnToCaller;
        returnToCaller = null;
        gameObject.SetActive(false);
        if (resume != null) resume();
        else menu.Show(0);
    }

    public void OpenFromLobby() => Open(() => menu.Show(0));

    private void Open(Action onReturn)
    {
        RacingSeries.LoadRewardNitro();
        returnToCaller = onReturn;
        var initial = RacingSeries.Preparing
            ? RacingSeries.PurchaseThisStage ?? RacingSeries.Offers.FirstOrDefault() : null;
        selected = initial ? Mathf.Max(0, Array.IndexOf(catalogue, initial)) : 0;
        replacement = -1;
        menu.Show(-1);
        gameObject.SetActive(true);
        Refresh();
    }

    private void SelectPart(int index)
    {
        selected = index;
        replacement = -1;
        Refresh();
    }

    private int RecommendedPart()
    {
        // Prefer the slipstream coil on the straight-heavy circuit and contact protection on wet roads.
        int preferred = RacingSeries.Course == 1 ? 0 : RacingSeries.Course == 2 ? 3 : 2;
        if (preferred < catalogue.Length && CanRecommend(catalogue[preferred])) return preferred;
        return Array.FindIndex(catalogue, CanRecommend);
    }

    private static bool CanRecommend(CarUpgradePart part) =>
        !RacingSeries.IsEquipped(part) && IsOffered(part);

    private static bool IsOffered(CarUpgradePart part) =>
        !RacingSeries.Preparing || RacingSeries.Offers.Contains(part);

    private void BuyOrReturn()
    {
        if (RacingSeries.Preparing && RacingSeries.Purchased)
        {
            Return();
            return;
        }

        bool series = RacingSeries.Preparing;
        string result = series ? RacingSeries.Buy(catalogue[selected], replacement)
            : RacingSeries.BuyWithLobbyCoins(catalogue[selected], replacement);
        replacement = -1;
        Refresh();
        if (!series || !RacingSeries.Purchased) status.text = result;
    }

    private void Refresh()
    {
        var part = catalogue[selected];
        bool trading = RacingSeries.Preparing;
        bool bought = trading && RacingSeries.Purchased;
        bool full = RacingSeries.FreeSlot < 0;
        bool owned = RacingSeries.IsEquipped(part);
        bool offered = IsOffered(part);
        int wallet = trading ? RacingSeries.Funds : MainLobby.Coins;

        for (int i = 0; i < slots.Length; i++)
        {
            var installed = RacingSeries.Slot(i);
            slotLabels[i].text = installed ? installed.LocalizedName : UiLanguage.Text("空闲");
            slots[i].interactable = !bought && !owned && offered && full && replacement != i;
            slotHighlights[i].enabled = full && replacement == i;
        }

        for (int i = 0; i < offers.Length; i++)
        {
            var item = catalogue[i];
            bool installed = RacingSeries.IsEquipped(item);
            bool available = IsOffered(item);
            partNames[i].text = item.LocalizedName;
            prices[i].text = installed ? UiLanguage.Text("已装配") :
                available ? item.price.ToString("N0") : UiLanguage.Text("本场未上架");
            priceIcons[i].enabled = available && !installed;
            offerHighlights[i].enabled = selected == i;
            offers[i].interactable = !bought && available && selected != i;
        }

        heading.text = UiLanguage.Text("商店");
        currencyName.text = UiLanguage.Text(trading ? "赛季资金" : "金币");
        int stock = RacingSeries.NitroStock;
        bool atCapacity = stock >= RacingSeries.NitroCapacity;
        buyNitro.interactable = !RacingSeries.InRace && !atCapacity && wallet >= RacingSeries.NitroPrice;
        nitroOffer.text = UiLanguage.Text("氮气道具") + $"  {stock}/{RacingSeries.NitroCapacity}  ·  " +
            (atCapacity ? UiLanguage.Text("已满") : UiLanguage.Format("+1 需 {0} {1}", RacingSeries.NitroPrice, currencyName.text));
        balance.text = summaryBalance.text = wallet.ToString("N0");
        racePrize.text = RacingSeries.LastTime > 0f ? RacingSeries.LastReward.ToString("N0") : "—";
        startLabel.text = UiLanguage.Text(trading && RacingSeries.Finished > 0 ? "开始下一场" : "开始比赛");
        startRace.interactable = !RacingSeries.InRace;
        recommendation.interactable = !bought && RecommendedPart() >= 0;

        selection.text = part.LocalizedName;
        description.text = part.LocalizedDescription;
        int refund = full && replacement >= 0 ? RacingSeries.Slot(replacement).price / 2 : 0;
        int after = wallet + refund - part.price;
        string quote = full && replacement >= 0
            ? UiLanguage.Format("新件 {0} − 回收 {1} = 实付 {2}\n", part.price, refund, part.price - refund) : "";
        quote += after < 0 ? UiLanguage.Format("还差 {0} {1}", -after, currencyName.text)
            : UiLanguage.Format("购买后余额 {0}", after);
        status.text = bought ? UiLanguage.Format("已装配{0} · 本店购买机会已用完", RacingSeries.PurchaseThisStage.LocalizedName) :
            owned ? UiLanguage.Text("已装配该配件") : !offered ? UiLanguage.Text("此配件不在本次报价中") :
            full && replacement < 0 ? UiLanguage.Text("槽位已满，请选择要替换的旧件") : quote;
        purchaseLabel.text = UiLanguage.Text(bought ? "返回上页" : owned ? "已装配" :
            full ? "确认替换并装配" : "购买并装配");
        purchase.interactable = !RacingSeries.InRace &&
            (bought || (offered && !owned && (!full || replacement >= 0) && after >= 0));
    }
}
