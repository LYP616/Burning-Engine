using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

[ExecuteAlways]
public sealed class RankingPage : MonoBehaviour
{
    [Serializable]
    public struct Track
    {
        public string title, category, car;
        public Texture2D cover;
        public Sprite flag, categorySkin;
        public float exampleLapSeconds;
    }

    [Serializable]
    public struct Competitor
    {
        public string name;
        public Sprite flag;
        public int racePoints, trophies;
        public float lapOffset;
    }

    [Serializable]
    public struct Row
    {
        public Image flag;
        public Text driver, car, result;
    }

    [SerializeField] private RectTransform layout;
    [SerializeField] private Button entry, back, previousTrack, nextTrack;
    [SerializeField] private Button[] tabs;
    [SerializeField] private Sprite activeTab, idleTab;
    [SerializeField] private RawImage cover;
    [SerializeField] private Image trackFlag, categoryPlate;
    [SerializeField] private Text trackTitle, trackCategory, metricHeading;
    [SerializeField] private Track[] tracks;
    [SerializeField] private Competitor[] competitors;
    [SerializeField] private Row[] podium, rows;
    [SerializeField] private Row player;
    [SerializeField] private int playerExamplePoints = 310, playerExampleTrophies = 1240;
    [SerializeField] private float playerExampleLapOffset = 6.2f;

    private CanvasScreenSwitcher menu;
    private int tabIndex, trackIndex;
    private static readonly string[] MetricNames = { "赛事积分", "最佳圈速", "奖杯" };

    public void Bind(CanvasScreenSwitcher owner)
    {
        menu = owner;
        if (entry) entry.onClick.AddListener(Open);
        back.onClick.AddListener(Close);
        previousTrack.onClick.AddListener(() => MoveTrack(-1));
        nextTrack.onClick.AddListener(() => MoveTrack(1));
        for (int i = 0; i < tabs.Length; i++)
        {
            int index = i;
            tabs[i].onClick.AddListener(() => { tabIndex = index; Refresh(); });
        }
    }

    private void Open()
    {
        menu.Show(-1);
        gameObject.SetActive(true);
        Refresh();
        back.Select();
    }

    private void Close()
    {
        gameObject.SetActive(false);
        menu.Show(0);
        if (entry) entry.Select();
    }

    private void MoveTrack(int change)
    {
        trackIndex = (trackIndex + change + tracks.Length) % tracks.Length;
        Refresh();
    }

    private void Update()
    {
        if (Application.isPlaying && menu && PcPlayerWindow.BackPressed) Close();
    }

    private void OnEnable() => FitLayout();
    private void OnRectTransformDimensionsChange() => FitLayout();

    private void FitLayout()
    {
        if (!layout || !(transform is RectTransform viewport)) return;
        var available = viewport.rect.size;
        var design = layout.sizeDelta;
        if (available.x <= 0f || available.y <= 0f || design.x <= 0f || design.y <= 0f) return;
        float scale = Mathf.Min(available.x / design.x, available.y / design.y);
        layout.localScale = new Vector3(scale, scale, 1f);
    }

    private void Refresh()
    {
        var track = tracks[trackIndex];
        cover.texture = track.cover;
        float sourceAspect = track.cover.width / (float)track.cover.height;
        var size = cover.rectTransform.rect.size;
        float targetAspect = size.x / size.y;
        float width = Mathf.Min(1f, targetAspect / sourceAspect);
        float height = Mathf.Min(1f, sourceAspect / targetAspect);
        cover.uvRect = new Rect((1f - width) * .5f, (1f - height) * .5f, width, height);
        trackFlag.sprite = track.flag;
        categoryPlate.sprite = track.categorySkin;
        trackTitle.text = track.title;
        trackCategory.text = UiLanguage.Text(track.category);
        metricHeading.text = UiLanguage.Text(MetricNames[tabIndex]);

        for (int i = 0; i < tabs.Length; i++)
            tabs[i].image.sprite = i == tabIndex ? activeTab : idleTab;
        SetCompetitor(podium[0], competitors[1], track);
        SetCompetitor(podium[1], competitors[0], track);
        SetCompetitor(podium[2], competitors[2], track);
        for (int i = 0; i < rows.Length; i++) SetCompetitor(rows[i], competitors[i + 3], track);

        player.driver.text = UiLanguage.Format("你 · {0}", RaceDriverNames.Get(0));
        player.car.text = track.car;
        player.result.text = FormatMetric(playerExamplePoints, playerExampleTrophies, track.exampleLapSeconds + playerExampleLapOffset);
    }

    private void SetCompetitor(Row row, Competitor competitor, Track track)
    {
        row.driver.text = competitor.name;
        row.flag.sprite = competitor.flag;
        if (row.car) row.car.text = track.car;
        row.result.text = FormatMetric(competitor.racePoints, competitor.trophies, track.exampleLapSeconds + competitor.lapOffset);
    }

    private string FormatMetric(int points, int trophies, float lap)
    {
        if (tabIndex == 0) return UiLanguage.Format("{0} 积分", points.ToString("N0", CultureInfo.InvariantCulture));
        if (tabIndex == 2) return trophies.ToString("N0", CultureInfo.InvariantCulture);
        return TimeSpan.FromSeconds(lap).ToString(@"m\:ss\.f", CultureInfo.InvariantCulture);
    }
}
