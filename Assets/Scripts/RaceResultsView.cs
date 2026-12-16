using UnityEngine;
using UnityEngine.UI;

public sealed class RaceResultsView : MonoBehaviour
{
    public RectTransform layout;
    public Text subtitle, place, elapsed, change, points, reward, balance, shopLabel;
    public Button shop, nextRace, standings;
    [SerializeField] private Button returnToLobby;
    public Image trophy;
    public Sprite[] trophies;
    public CanvasGroup shopStyle, nextStyle, standingsStyle;

    private void Awake()
    {
        var menu = GetComponentInParent<CanvasScreenSwitcher>();
        if (menu && returnToLobby) returnToLobby.onClick.AddListener(() => menu.Show(0));
    }

    void OnRectTransformDimensionsChange()
    {
        if (!layout) return;
        Vector2 size = ((RectTransform)transform).rect.size;
        layout.localScale = Vector3.one * Mathf.Min(size.x / 1672f, size.y / 941f);
    }

    void OnEnable()
    {
        OnRectTransformDimensionsChange();
        if (!RacingSeries.Active) return;
        bool done = RacingSeries.Finished == RacingSeries.Length;
        bool finished = RacingSeries.LastCompleted;
        int rank = RacingSeries.LastRank;
        subtitle.text = RacingSeries.Length == 1 ? UiLanguage.Text("单场比赛") : UiLanguage.Format("短赛季 · 第 {0} / {1} 场", RacingSeries.Finished, RacingSeries.Length);
        if (!string.IsNullOrEmpty(RacingSeries.LastPitResult)) subtitle.text += "   /   " + RacingSeries.LastPitResult;
        place.text = finished ? UiLanguage.Format("第 <color=#FFCC32>{0}</color> 名", rank) : UiLanguage.Text("未完赛");
        trophy.enabled = finished && rank >= 1 && rank <= trophies.Length;
        if (trophy.enabled) trophy.sprite = trophies[rank - 1];
        int cs = Mathf.FloorToInt(RacingSeries.LastTime * 100f);
        elapsed.text = $"{cs / 6000:00}:{cs / 100 % 60:00}.{cs % 100:00}";
        int delta = RacingSeries.GridRank - rank;
        change.text = !finished || RacingSeries.GridRank == 0 ? "—" :
            delta == 0 ? UiLanguage.Text("持平") : delta > 0 ? $"↑ {delta}" : $"↓ {-delta}";
        change.color = finished && delta > 0 ? new Color(.52f,.96f,.48f) : Color.white;
        points.text = $"+{RacingSeries.LastPoints}";
        reward.text = $"+{RacingSeries.LastReward}";
        balance.text = RacingSeries.Funds.ToString();
        shopLabel.text = done ? UiLanguage.Text("本轮商店已关闭") : UiLanguage.Text("打开改装商店");
        SetAvailable(shop, shopStyle, !done);
        SetAvailable(nextRace, nextStyle, !done);
        SetAvailable(standings, standingsStyle, done);
    }

    static void SetAvailable(Button button, CanvasGroup style, bool available)
    {
        button.interactable = available;
        style.alpha = available ? 1f : .55f;
    }
}
