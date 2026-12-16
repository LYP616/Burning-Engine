using System;
using UnityEngine;
using UnityEngine.UI;

public sealed class SeriesResultsView : MonoBehaviour
{
    public RectTransform layout;
    public Text subtitle, completion;
    public Text[] drivers, scores, unlocks;
    public Image[] milestones;
    public Sprite completedMark, missedMark;
    public GameObject progressLine;
    [SerializeField] private Button backToLobby;

    public void Bind(CanvasScreenSwitcher menu)
    {
        backToLobby.onClick.AddListener(() => menu.Show(0));
    }

    void OnRectTransformDimensionsChange()
    {
        if (!layout) return;
        var size = ((RectTransform)transform).rect.size;
        layout.localScale = Vector3.one * Mathf.Min(size.x / 1672f, size.y / 941f);
    }

    void OnEnable()
    {
        OnRectTransformDimensionsChange();
        if (!RacingSeries.Active) return;
        int length = RacingSeries.Length;
        subtitle.text = length == 1 ? UiLanguage.Text("单场比赛已结算") : UiLanguage.Text("三场短赛季已结算");
        if (!RacingSeries.Tutorial)
            subtitle.text += UiLanguage.Format("    ·    种子 {0}    ·    Shift + 重新开始可重玩", RacingSeries.Seed);
        int[] order = new int[RacingSeries.DriverCount];
        for (int i = 0; i < order.Length; i++) order[i] = i;
        Array.Sort(order, (a,b) => {
            int byScore = RacingSeries.DriverPoints(b).CompareTo(RacingSeries.DriverPoints(a));
            return byScore == 0 ? a.CompareTo(b) : byScore;
        });
        for (int i = 0; i < drivers.Length; i++)
        {
            var row = drivers[i].transform.parent.gameObject;
            row.SetActive(i < order.Length);
            if (i >= order.Length) continue;
            int driver = order[i];
            drivers[i].text = RaceDriverNames.Get(driver);
            scores[i].text = UiLanguage.Format("{0} 分", RacingSeries.DriverPoints(driver));
        }
        for (int i = 0; i < unlocks.Length; i++)
        {
            bool unlocked = RacingSeries.CompletedTotal >= i + 1;
            unlocks[i].text = unlocked ? UiLanguage.Text("✓  已解锁") : UiLanguage.Format("完赛 {0}/{1}", RacingSeries.CompletedTotal, i + 1);
            unlocks[i].color = unlocked ? new Color(.87f,1,.84f) : Color.white;
        }
        int completed = 0;
        progressLine.SetActive(length > 1);
        for (int i = 0; i < milestones.Length; i++)
        {
            milestones[i].gameObject.SetActive(i < length);
            bool finished = i < length && RacingSeries.CompletedRace(i);
            milestones[i].sprite = finished ? completedMark : missedMark;
            if (finished) completed++;
        }
        completion.text = UiLanguage.Format("{0} / {1} 场", completed, length);
    }
}
