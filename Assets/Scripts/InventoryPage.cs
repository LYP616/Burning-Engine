using UnityEngine;
using UnityEngine.UI;

[ExecuteAlways]
public sealed class InventoryPage : MonoBehaviour
{
    [System.Serializable]
    public struct CatalogueEntry
    {
        public string title, rarity;
        public Sprite art, plate;
        public Vector4 ratings;
    }

    [SerializeField] private RectTransform layout;
    [SerializeField] private Button back, catalogueTab, paintTab, chassisTab, openPaint, equip;
    [SerializeField] private GameObject cataloguePanel, paintPanel, chassisPanel, playerPanel, badge, newPaintLabel, mintLock;
    [SerializeField] private Button[] catalogueButtons, paints;
    [SerializeField] private Image[] catalogueRings, paintRings, statFills;
    [SerializeField] private Text[] paintStates, chassisStates;
    [SerializeField] private CatalogueEntry[] catalogue;
    [SerializeField] private Image catalogueArt, rarityPlate;
    [SerializeField] private Text catalogueTitle, catalogueRarity, catalogueCount, previewName, acquisition, equipLabel;
    [SerializeField] private Button switchModel;
    [SerializeField] private Text switchLabel;
    [SerializeField] private Image[] paintCards;
    [SerializeField] private Sprite[] stockPaints, formulaPaints;
    [SerializeField] private Sprite selectedSkin, idleSkin;

    private enum Tab { Catalogue, Paint, Chassis }
    private Tab current;
    private MainLobby lobby;
    private CanvasScreenSwitcher menu;
    private LobbyVehicleSwitcher display;
    private int catalogueIndex, preview;

    public void Bind(MainLobby home, CanvasScreenSwitcher owner, LobbyVehicleSwitcher showroom)
    {
        lobby = home;
        menu = owner;
        display = showroom;
        lobby.inventory.onClick.AddListener(OpenFromLobby);
        back.onClick.AddListener(Close);
        catalogueTab.onClick.AddListener(() => Show(Tab.Catalogue));
        paintTab.onClick.AddListener(() => Show(Tab.Paint));
        chassisTab.onClick.AddListener(() => Show(Tab.Chassis));
        openPaint.onClick.AddListener(() => Show(Tab.Paint));
        for (int i = 0; i < catalogueButtons.Length; i++)
        {
            int index = i;
            catalogueButtons[i].onClick.AddListener(() =>
            {
                catalogueIndex = index;
                RefreshCatalogue();
            });
        }
        for (int i = 0; i < paints.Length; i++)
        {
            int index = i;
            paints[i].onClick.AddListener(() => ChoosePaint(index));
        }
        switchModel.onClick.AddListener(() =>
        {
            display.ToggleModel();
            Show(Tab.Paint);
        });
        equip.onClick.AddListener(Equip);
        RefreshBadge();
    }

    public void RefreshBadge()
    {
        if (badge) badge.SetActive(LobbyVehicleSwitcher.MintIsNew);
    }

    public void OpenFromLobby()
    {
        menu.Show(-1);
        catalogueIndex = 0;
        preview = LobbyVehicleSwitcher.Selected;
        gameObject.SetActive(true);
        Show(Tab.Catalogue);
        catalogueTab.Select();
    }

    private void Close()
    {
        gameObject.SetActive(false);
        menu.Show(0);
        lobby.inventory.Select();
    }

    private void OnDisable()
    {
        if (Application.isPlaying && display) display.RestorePreview();
    }

    private void Update()
    {
        if (Application.isPlaying && menu && PcPlayerWindow.BackPressed) Close();
    }

    private void OnEnable() => FitLayout();
    private void OnRectTransformDimensionsChange() => FitLayout();

    private void FitLayout()
    {
        if (!layout || !isActiveAndEnabled) return;
        var size = ((RectTransform)transform).rect.size;
        var design = layout.sizeDelta;
        if (size.x <= 0 || size.y <= 0 || design.x <= 0 || design.y <= 0) return;
        float scale = Mathf.Min(size.x / design.x, size.y / design.y);
        layout.localScale = new Vector3(scale, scale, 1f);
    }

    private void Show(Tab tab)
    {
        current = tab;
        switchLabel.text = UiLanguage.Text(LobbyVehicleSwitcher.UsesFormula ? "切换至 MyCar" : "切换至方程式赛车");
        catalogueTab.image.sprite = tab == Tab.Catalogue ? selectedSkin : idleSkin;
        paintTab.image.sprite = tab == Tab.Paint ? selectedSkin : idleSkin;
        chassisTab.image.sprite = tab == Tab.Chassis ? selectedSkin : idleSkin;
        cataloguePanel.SetActive(tab == Tab.Catalogue);
        paintPanel.SetActive(tab == Tab.Paint);
        chassisPanel.SetActive(tab == Tab.Chassis);
        playerPanel.SetActive(tab != Tab.Catalogue);
        catalogueCount.transform.parent.gameObject.SetActive(tab == Tab.Catalogue);
        equip.gameObject.SetActive(tab == Tab.Paint);

        if (tab == Tab.Catalogue)
        {
            display.RestorePreview();
            RefreshCatalogue();
        }
        else
        {
            if (tab == Tab.Paint) display.Preview(preview);
            else display.RestorePreview();
            RefreshPlayer();
        }
    }

    private void RefreshCatalogue()
    {
        var entry = catalogue[catalogueIndex];
        catalogueTitle.text = entry.title;
        catalogueArt.sprite = entry.art;
        rarityPlate.sprite = entry.plate;
        catalogueRarity.text = UiLanguage.Text(entry.rarity);
        catalogueCount.text = UiLanguage.Format("车型 {0} 款", catalogue.Length);
        for (int i = 0; i < catalogueRings.Length; i++)
            catalogueRings[i].enabled = i == catalogueIndex;
        for (int i = 0; i < statFills.Length; i++)
            statFills[i].fillAmount = entry.ratings[i];
    }

    private void ChoosePaint(int index)
    {
        preview = index;
        display.Preview(index);
        if (index == LobbyVehicleSwitcher.PaintNames.Length - 1)
            LobbyVehicleSwitcher.MarkMintSeen();
        RefreshPlayer();
    }

    private void Equip()
    {
        if (current != Tab.Paint || preview >= LobbyVehicleSwitcher.PaintCount ||
            preview == LobbyVehicleSwitcher.Selected) return;
        display.Select(preview);
        RefreshPlayer();
    }

    private void RefreshPlayer()
    {
        var artwork = LobbyVehicleSwitcher.UsesFormula ? formulaPaints : stockPaints;
        int equipped = LobbyVehicleSwitcher.Selected;
        int unlocked = LobbyVehicleSwitcher.PaintCount;
        for (int i = 0; i < paints.Length; i++)
        {
            paintCards[i].sprite = artwork[i];
            paintRings[i].enabled = i == preview;
            paintStates[i].text = UiLanguage.Text(i == equipped ? "已装备" : i < unlocked ? "可装备" : "未解锁");
        }
        for (int i = 0; i < chassisStates.Length; i++)
        {
            chassisStates[i].text = i == 0 ? UiLanguage.Text("默认解锁") :
                i < RacingSeries.Unlocked ? UiLanguage.Text("已解锁") :
                UiLanguage.Format("完赛解锁  {0}/{1}", RacingSeries.CompletedTotal, i);
        }
        int shown = current == Tab.Chassis ? equipped : preview;
        previewName.text = LobbyVehicleSwitcher.ModelName + "  ·  " + UiLanguage.Text(LobbyVehicleSwitcher.PaintNames[shown]);
        acquisition.text = current == Tab.Paint && preview >= unlocked ? UiLanguage.Text("当前暂无解锁途径") : "";
        equipLabel.text = UiLanguage.Text(preview == equipped ? "已装备" : preview < unlocked ? "装备涂装" : "未解锁");
        equip.interactable = preview < unlocked && preview != equipped;
        mintLock.SetActive(unlocked < paints.Length);
        newPaintLabel.SetActive(LobbyVehicleSwitcher.MintIsNew);
        RefreshBadge();
    }
}
