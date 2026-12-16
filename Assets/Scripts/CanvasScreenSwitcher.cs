using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class CanvasScreenSwitcher : MonoBehaviour
{
    [SerializeField] private GameObject[] screens;
    [SerializeField] private Button[] flowButtons;
    // Nonnegative destinations are scene-local pages. Menu routes use -1 for
    // the next race, -2 to return to the lobby, -3 for direct start and -4 for lobby PLAY.
    [SerializeField] private int[] destinations;
    public static bool IsSeriesMode => RacingSeries.Length == 3;

    public static int DefaultPitCard { get; private set; }
    public static int AlternatePitCard { get; private set; } = 1;

    public static void CyclePitCard(bool primary)
    {
        if (!RacingSeries.Preparing) return;
        int unused=3-DefaultPitCard-AlternatePitCard;
        if(primary) DefaultPitCard=unused; else AlternatePitCard=unused;
    }
    private MainLobby lobby;
    private UpgradeShop shop;
    private TrackSelectionPage trackSelection;
    public static void OpenLobby() => SceneManager.LoadScene("MenuScene");

    private void Awake()
    {
        for (int i = 0; i < flowButtons.Length; i++)
        {
            int destination = destinations[i];
            if (flowButtons[i] != null)
                flowButtons[i].onClick.AddListener(() => Navigate(destination));
        }
        lobby=GetComponent<MainLobby>();
        if(lobby) lobby.Bind(this);
        trackSelection = GetComponentInChildren<TrackSelectionPage>(true);
        if (trackSelection) trackSelection.Bind(this, lobby);
        var daily = GetComponentInChildren<DailyRewardsPage>(true);
        if (daily && lobby) daily.Bind(this, lobby.reward);
        var achievements = GetComponentInChildren<AchievementsPage>(true);
        if (achievements && lobby) achievements.Bind(this, lobby);
        var profile = GetComponentInChildren<PlayerProfilePage>(true);
        if (profile && lobby) profile.Bind(this);
        var ranking = GetComponentInChildren<RankingPage>(true);
        if (ranking) ranking.Bind(this);
        shop = GetComponentInChildren<UpgradeShop>(true);
        if (shop) shop.Bind(this);
        Show(0);
    }

    private void Navigate(int destination)
    {
        if (destination == -1) StartPreparedRace();
        else if (destination == -2) OpenLobby();
        else if (destination == -4 && trackSelection) trackSelection.Open();
        else if (destination == -3 || destination == -4) StartFromLobby();
        else Show(destination);
    }

    public void StartPreparedRace()
    {
        if (RacingSeries.StartRace())
            SceneManager.LoadScene("AlderIntegrated");
    }

    public void StartFromLobby()
    {
        if (RacingSeries.InRace) return;
        RacingSeries.EnsureSeries(lobby == null || lobby.ShortSeries);
        StartPreparedRace();
    }

    public void Show(int index)
    {
        if (index < -1 || index >= screens.Length) return;
        if (trackSelection) trackSelection.gameObject.SetActive(false);
        if (index == 0 && lobby) lobby.Refresh();
        if (shop) shop.gameObject.SetActive(false);
        for (int i = 0; i < screens.Length; i++)
            if (screens[i]) screens[i].SetActive(i == index);
        if (index==0 && lobby) lobby.settings.Select();
    }
}

