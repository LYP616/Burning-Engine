using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

[ExecuteAlways]
public sealed class TrackSelectionPage : MonoBehaviour
{
    [Serializable]
    private struct TrackCard
    {
        public Button button;
        public GameObject selectedFrame;
        public GameObject availabilityOverlay;
        public Text title;
        public Text bestLap;
    }

    private enum Mode { Race, Pole, Ranked }

    [SerializeField] private RectTransform layout;
    [SerializeField] private Button back, go;
    [SerializeField] private Button[] tabs;
    [SerializeField] private Sprite activeTab, inactiveTab;
    [SerializeField] private Text summary, details, paint;
    [SerializeField] private TrackCard[] cards;
    // The sole race scene in Build Settings is AlderIntegrated.
    private const int Alder = 0;
    private static readonly string[] ModeNames = { "竞速赛", "计时赛", "排位赛" };
    private CanvasScreenSwitcher menu;
    private MainLobby lobby;
    private int selected;
    private Mode mode;

    public void Bind(CanvasScreenSwitcher owner, MainLobby home)
    {
        menu = owner;
        lobby = home;
        back.onClick.AddListener(Close);
        go.onClick.AddListener(Continue);
        for (int i = 0; i < cards.Length; i++)
        {
            int index = i;
            cards[i].button.onClick.AddListener(() => { selected = index; Refresh(); });
        }
        for (int i = 0; i < tabs.Length; i++)
        {
            Mode selection = (Mode)i;
            tabs[i].onClick.AddListener(() => { mode = selection; Refresh(); });
        }
    }

    public void Open()
    {
        menu.Show(-1);
        selected = Alder;
        mode = Mode.Race;
        gameObject.SetActive(true);
        Refresh();
        cards[selected].button.Select();
    }

    private void Close() => menu.Show(0);

    private void Continue()
    {
        if (selected == Alder && mode == Mode.Race)
            menu.StartFromLobby();
    }

    private void Refresh()
    {
        for (int i = 0; i < cards.Length; i++)
        {
            cards[i].selectedFrame.SetActive(i == selected);
            cards[i].availabilityOverlay.SetActive(i != Alder);
        }
        float bestLap = PlayerCareerStats.BestLap;
        cards[Alder].bestLap.text = bestLap > 0
            ? UiLanguage.Format("最佳 {0}", TimeSpan.FromSeconds(bestLap).ToString(@"m\:ss\.f", CultureInfo.InvariantCulture))
            : UiLanguage.Text("暂无圈速");
        for (int i = 0; i < tabs.Length; i++)
            tabs[i].image.sprite = i == (int)mode ? activeTab : inactiveTab;

        summary.text = cards[selected].title.text + " · " + UiLanguage.Text(ModeNames[(int)mode]);
        details.text = selected != Alder
            ? UiLanguage.Text("这条赛道尚未开放")
            : mode != Mode.Race
                ? UiLanguage.Text(mode == Mode.Pole ? "计时模式尚未开放" : "排位模式尚未开放")
                : lobby && lobby.ShortSeries && RacingSeries.Preparing && RacingSeries.Length == 3 && RacingSeries.Finished > 0
                    ? UiLanguage.Format("继续第 {0} / {1} 场", RacingSeries.Finished + 1, RacingSeries.Length)
                    : UiLanguage.Text(lobby && lobby.ShortSeries ? "短赛季 · 连续三场" : "单场赛 · 与电脑对手竞速");
        go.interactable = selected == Alder && mode == Mode.Race;
        var modelName = paint.transform.parent.Find("Text_VehicleName");
        if (modelName) modelName.GetComponent<Text>().text = LobbyVehicleSwitcher.ModelName.ToUpperInvariant();
        paint.text = UiLanguage.Text(LobbyVehicleSwitcher.PaintNames[LobbyVehicleSwitcher.Selected]);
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
        Vector2 area = ((RectTransform)transform).rect.size;
        Vector2 design = layout.sizeDelta;
        if (area.x <= 0 || area.y <= 0 || design.x <= 0 || design.y <= 0) return;
        float scale = Mathf.Min(area.x / design.x, area.y / design.y);
        layout.localScale = new Vector3(scale, scale, 1f);
    }
}
