using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using Stat = AchievementProgress.Stat;

[ExecuteAlways]
public sealed class PlayerProfilePage : MonoBehaviour
{
    [Serializable]
    public struct Part
    {
        public string title, detail, mechanic, role, advice;
        public Sprite portrait;
        public Color color;
        public Button row, pin;
        public GameObject pinLabel;
    }

    [SerializeField] private RectTransform layout;
    [SerializeField] private Button entry, back, garage, shop, partShop;
    [SerializeField] private Button teamEntry;
    [SerializeField] private Text playerName, level, wallet;
    [SerializeField] private Text[] stats;
    [SerializeField] private Part[] parts;
    [SerializeField] private Sprite selectedRow, idleRow;
    [SerializeField] private Image detailMarker, crewPortrait;
    [SerializeField] private Text detailNumber, detailTitle, detailDescription, crewName, crewRole, crewAdvice;

    private CanvasScreenSwitcher menu;
    private InventoryPage inventory;
    private UpgradeShop store;
    private static readonly CultureInfo Format = CultureInfo.InvariantCulture;

    public void Bind(CanvasScreenSwitcher owner)
    {
        if (!entry) return;
        menu = owner;
        inventory = owner.GetComponentInChildren<InventoryPage>(true);
        store = owner.GetComponentInChildren<UpgradeShop>(true);
        entry.onClick.AddListener(Open);
        back.onClick.AddListener(Close);
        garage.interactable = inventory != null;
        garage.onClick.AddListener(() =>
        {
            if (!inventory) return;
            gameObject.SetActive(false);
            inventory.OpenFromLobby();
        });
        shop.interactable = partShop.interactable = store != null;
        shop.onClick.AddListener(OpenShop);
        partShop.onClick.AddListener(OpenShop);
        var team = owner.GetComponentInChildren<TeamPage>(true);
        if (teamEntry)
        {
            teamEntry.interactable = team != null;
            if (team)
            {
                team.Bind();
                teamEntry.onClick.AddListener(() =>
                {
                    gameObject.SetActive(false);
                    team.Open(() =>
                    {
                        gameObject.SetActive(true);
                        teamEntry.Select();
                    });
                });
            }
        }
        for (int i = 0; i < parts.Length; i++)
        {
            int index = i;
            parts[i].row.onClick.AddListener(() => SelectPart(index));
            parts[i].pin.onClick.AddListener(() => SelectPart(index));
        }
    }

    private void Open()
    {
        menu.Show(-1);
        gameObject.SetActive(true);
        playerName.text = RaceDriverNames.Get(0);
        level.text = Number(1 + RacingSeries.CompletedTotal / 3);
        wallet.text = Number(MainLobby.Coins);
        stats[0].text = Number(RacingSeries.CompletedTotal);
        stats[1].text = Number(AchievementProgress.Get(Stat.Wins));
        stats[2].text = Number(PlayerCareerStats.Podiums);
        stats[3].text = Number(AchievementProgress.Get(Stat.PoleWins));
        stats[4].text = PlayerCareerStats.BestFinish == 0 ? "—" : "#" + Number(PlayerCareerStats.BestFinish);
        stats[5].text = PlayerCareerStats.BestLap <= 0f ? "—" :
            TimeSpan.FromSeconds(PlayerCareerStats.BestLap).ToString(@"m\:ss\.fff", Format);
        SelectPart(0);
        back.Select();
    }

    private void SelectPart(int index)
    {
        for (int i = 0; i < parts.Length; i++)
        {
            parts[i].row.image.sprite = i == index ? selectedRow : idleRow;
            parts[i].pinLabel.SetActive(i == index);
        }
        var part = parts[index];
        detailMarker.color = part.color;
        detailNumber.text = Number(index + 1);
        detailTitle.text = UiLanguage.Text(part.title);
        detailDescription.text = UiLanguage.Text(part.detail);
        crewPortrait.sprite = part.portrait;
        crewName.text = UiLanguage.Text(part.mechanic);
        crewRole.text = UiLanguage.Text(part.role);
        crewAdvice.text = UiLanguage.Text(part.advice);
    }

    private void OpenShop()
    {
        if (!store) return;
        gameObject.SetActive(false);
        store.OpenFromLobby();
    }

    private void Close()
    {
        gameObject.SetActive(false);
        menu.Show(0);
        entry.Select();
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
        var area = viewport.rect.size;
        var design = layout.sizeDelta;
        if (area.x <= 0 || area.y <= 0 || design.x <= 0 || design.y <= 0) return;
        float scale = Mathf.Min(area.x / design.x, area.y / design.y);
        layout.localScale = new Vector3(scale, scale, 1);
    }

    private static string Number(int value) => value.ToString("N0", Format);
}
