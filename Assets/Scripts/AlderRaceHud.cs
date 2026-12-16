using UnityEngine;
using UnityEngine.UI;

public sealed class AlderRaceHud : MonoBehaviour
{
    [SerializeField] private RaceStartCountdown start;
    [SerializeField] private GameObject maintenanceFlag;

    public void BindMaintenanceFlag(GameObject flag) => maintenanceFlag = flag;
    [SerializeField] private Transform player;
    [SerializeField] private Transform[] gates;
    [SerializeField, Min(1)] private int totalLaps = 3;
    [SerializeField] private float gateHalfWidth = 17f;
    [SerializeField] private Text lapLabel;
    [SerializeField] private Text phaseLabel;
    [SerializeField] private Text positionLabel;
    [SerializeField] private RaceLeaderboardView leaderboard;
    [SerializeField] private RectTransform mapMarker;
    [SerializeField] private RectTransform[] opponentMapMarkers = System.Array.Empty<RectTransform>();
    [SerializeField] private Rect mapBounds;
    [SerializeField] private Vector2 mapAxes;
    [SerializeField] private Transform[] racers;
    [SerializeField] private Vector2[] course;

    private sealed class Progress
    {
        public CarController Car;
        public int GridIndex;
        public int ResetCount;
        public Vector3 Previous;
        public int NextGate;
        public int Laps;
        public bool CrossedStart;
        public float LastSplitTime;
        public int FinishRank;
        public float FinishTime;
    }

    private Progress[] progress;
    private readonly System.Collections.Generic.List<Progress> crossedFinish =
        new System.Collections.Generic.List<Progress>();
    private int finishers;
    private bool settled;
    private int[] closest;
    private int[] advances;
    private float nextRankUpdate;

    public void Bind(RaceStartCountdown raceStart, Transform[] orderedGates, int laps)
    {
        start = raceStart;
        player = raceStart.transform;
        gates = orderedGates;
        totalLaps = laps;
    }

    public void BindDisplay(Text lap, Text phase, Text rank, RectTransform marker, RectTransform[] opponents, Rect bounds,
                            Transform[] grid, Vector2[] alignment, Vector2 axes, RaceLeaderboardView liveRanks)
    {
        lapLabel = lap;
        phaseLabel = phase;
        positionLabel = rank;
        leaderboard = liveRanks;
        mapMarker = marker;
        opponentMapMarkers = opponents;
        mapBounds = bounds;
        mapAxes = axes;
        racers = grid;
        course = alignment;
        UpdateMapMarkers();
    }

    private AlderPitStop pit;
    private float raceSeconds;
    private int playerRank = 1;
    public bool PlayerFinished => progress != null && progress[0].FinishRank > 0;
    public float PlayerTime => PlayerFinished ? progress[0].FinishTime : raceSeconds;
    public int TotalLaps => totalLaps;
    internal GameObject MaintenanceFlag => maintenanceFlag;
    internal int RemainingLapsFor(int index) => progress == null ? totalLaps : totalLaps - progress[index].Laps;
    public int RemainingLaps => RemainingLapsFor(0);
    public AlderPitStop Pit => pit;

    private void Start()
    {
        if (!player || racers == null || racers.Length == 0) return;
        if (!RacingSeries.InRace)
        {
            RacingSeries.Begin(false);
            RacingSeries.StartRace();
        }
        progress = new Progress[racers.Length];
        for (int i = 0; i < racers.Length; i++)
            progress[i] = new Progress { Car = racers[i].GetComponent<CarController>(), GridIndex = i, Previous = racers[i].position };
        if (leaderboard) leaderboard.SetDriverCount(racers.Length);
        float lapLength = 0f;
        for (int i = 0; i < course.Length; i++)
            lapLength += Vector2.Distance(course[i], course[(i + 1) % course.Length]);
        if (maintenanceFlag) maintenanceFlag.SetActive(false);
        for (int i = 0; i < racers.Length; i++)
        {
            LobbyVehicleSwitcher.ApplyRacePaint(racers[i], i);
            var marker = i == 0 ? mapMarker : i <= opponentMapMarkers.Length ? opponentMapMarkers[i - 1] : null;
            if (marker && marker.TryGetComponent<Image>(out var dot)) dot.color = LobbyVehicleSwitcher.RaceColor(i);
        }
        UpdateRank();
        RacingSeries.RecordGridRank(playerRank);
        var car = player.GetComponent<CarController>();
        var contactEffects = gameObject.AddComponent<RaceContactEffects>();
        contactEffects.Bind(player);
        car.ConfigureGrid(racers);
        car.ConfigureCornerGuide(course);
        AlderCameraViews.Install(Camera.main, player);
        pit = gameObject.AddComponent<AlderPitStop>();
        pit.Initialize(this, start, racers, mapAxes, phaseLabel.canvas.transform.Find("PitSelection"));
        for (int i = 0; i < racers.Length; i++)
        {
            progress[i].Car.EnableRaceCondition(lapLength, car.HealthySpeed);
            progress[i].Car.BindContactEffects(contactEffects);
            progress[i].Car.SetRaceSurface(RacingSeries.Course == 2 ? .8f : 1f);
            var ai = racers[i].GetComponent<CircuitAutopilot>();
            if (ai) ai.ConfigureRace(course, RacingSeries.Course, racers, i, mapAxes, RacingSeries.Seed, pit);
        }
    }

    private void FixedUpdate()
    {
        if (progress == null || settled || !start || gates == null || gates.Length < 2) return;

        if (!start.HasStarted)
        {
            for (int i = 0; i < racers.Length; i++) progress[i].Previous = racers[i].position;
            return;
        }

        crossedFinish.Clear();
        for (int i = 0; i < racers.Length; i++)
        {
            var driver = progress[i];
            if (driver.FinishRank != 0) continue;
            var current = racers[i].position;
            if (driver.ResetCount == driver.Car.ResetCount)
                TrackCrossing(driver, current, driver.Car.PitGuided);
            else driver.ResetCount = driver.Car.ResetCount;
            driver.Previous = current;
        }
        raceSeconds += Time.fixedDeltaTime;

        // In the same physics tick, use the interpolated crossing time to break ties.
        crossedFinish.Sort((a, b) =>
        {
            int order = a.FinishTime.CompareTo(b.FinishTime);
            return order != 0 ? order : a.GridIndex.CompareTo(b.GridIndex);
        });
        foreach (var driver in crossedFinish)
        {
            driver.FinishRank = ++finishers;
            if (!driver.Car.PitGuided) StartFinishRunout(driver);
        }

        bool anyoneInPit = false;
        foreach (var driver in progress)
        {
            anyoneInPit |= driver.Car.PitGuided;
            if (driver.FinishRank != 0 && !driver.Car.PitGuided && !driver.Car.HasFinishedRace)
                StartFinishRunout(driver);
        }
        if (finishers != racers.Length || anyoneInPit) return;

        settled = true;
        if (RacingSeries.FinishRace(progress[0].FinishRank, PlayerTime, true, RivalRanks(true)))
            CanvasScreenSwitcher.OpenLobby();
    }

    private void StartFinishRunout(Progress driver)
    {
        var guide = driver.Car.GetComponent<CircuitAutopilot>();
        if (!guide)
        {
            guide = driver.Car.gameObject.AddComponent<CircuitAutopilot>();
            guide.ConfigureRace(course, RacingSeries.Course, racers, driver.GridIndex, mapAxes, RacingSeries.Seed, pit);
        }
        driver.Car.ContinueAfterFinish(guide);
    }

    private void TrackCrossing(Progress driver, Vector3 current, bool inPit)
    {
        var gate = gates[driver.NextGate];
        bool pitFinish = inPit && driver.NextGate == 0;
        // The timing line on the pit road follows the last box, so a mandatory
        // service counts toward the result even for drivers parked past the main line.
        float before = pitFinish ? driver.Previous.x * mapAxes.x - 32f :
            Vector3.Dot(driver.Previous - gate.position, gate.forward);
        float after = pitFinish ? current.x * mapAxes.x - 32f :
            Vector3.Dot(current - gate.position, gate.forward);
        if (before >= 0f || after < 0f || (current - driver.Previous).sqrMagnitude >= 25f) return;
        if (driver.NextGate == 0 && driver.Laps == totalLaps - 1 &&
            driver.Car.ConditionAlerts != MaintenanceAlert.None) return;
        float fraction = -before / (after - before);
        var local = gate.InverseTransformPoint(Vector3.Lerp(driver.Previous, current, fraction));
        if (!pitFinish && (Mathf.Abs(local.x) > gateHalfWidth || Mathf.Abs(local.y) > 5f)) return;

        if (!inPit)
            driver.Car.SetRecoveryPose(current, Quaternion.LookRotation(gate.forward, Vector3.up));
        if (driver.NextGate == 0)
        {
            float split = raceSeconds + fraction * Time.fixedDeltaTime;
            if (driver.CrossedStart)
            {
                driver.Laps++;
                if (driver.GridIndex == 0) PlayerCareerStats.RecordLap(split - driver.LastSplitTime);
            }
            driver.LastSplitTime = split;
            driver.CrossedStart = true;
            if (driver.Laps == totalLaps)
            {
                driver.FinishTime = split;
                crossedFinish.Add(driver);
            }
        }
        driver.NextGate = (driver.NextGate + 1) % gates.Length;
    }

    private void LateUpdate()
    {
        if (!start || !lapLabel || progress == null) return;
        lapLabel.text = UiLanguage.Format("{0:00}/{1:00} 圈", Mathf.Min(progress[0].Laps + 1, totalLaps), totalLaps);
        var phase = PlayerFinished ? UiLanguage.Format("已完赛 P{0} · 等待其余车辆 {1}/{2}", progress[0].FinishRank, finishers, racers.Length) :
            start.IsPreparing ? UiLanguage.Text("准备发车") : start.DisplayText;
        if (Time.timeScale == 0f)
            phase = UiLanguage.Format(PlayerFinished ? "已暂停 · {0} 继续结算" : "已暂停 · {0} 继续 / Q 返回大厅", PcPlayerWindow.PauseKeyLabel);
        bool showingPitStatus = false;
        if (pit && pit.SelectionOpen) phase = "";
        else if (Time.timeScale > 0f && pit)
        {
            string pitStatus = pit.StatusText();
            if (!string.IsNullOrEmpty(pitStatus) && (phase.Length == 0 || PlayerFinished))
            {
                phase = pitStatus;
                showingPitStatus = true;
            }
        }
        phaseLabel.resizeTextMaxSize = showingPitStatus ? 42 : phaseLabel.fontSize;
        phaseLabel.resizeTextForBestFit = phase.Length > 5;
        phaseLabel.enabled = !string.IsNullOrEmpty(phase);
        phaseLabel.text = phase;
        phaseLabel.color = phase == "GO" ? new Color(.53f, 1f, .54f) : Color.white;

        UpdateMapMarkers();

        if (!start.HasStarted)
        {
            if (!leaderboard && positionLabel) positionLabel.text = "P–";
            return;
        }
        if (Time.time < nextRankUpdate) return;
        nextRankUpdate = Time.time + .12f;
        UpdateRank();
    }

    private void UpdateMapMarkers()
    {
        if (!mapMarker || !(mapMarker.parent is RectTransform map) || racers == null) return;
        Vector2 size = map.rect.size;
        MoveMapMarker(mapMarker, player, size);
        for (int slot = 0; slot < opponentMapMarkers.Length; slot++)
        {
            int driver = slot + 1;
            MoveMapMarker(opponentMapMarkers[slot], driver < racers.Length ? racers[driver] : null, size);
        }
    }

    private void MoveMapMarker(RectTransform marker, Transform driver, Vector2 mapSize)
    {
        if (!marker) return;
        bool visible = driver && driver.gameObject.activeInHierarchy;
        if (marker.gameObject.activeSelf != visible) marker.gameObject.SetActive(visible);
        if (!visible) return;

        Vector3 at = driver.position;
        Vector2 offset = new Vector2(
            Mathf.InverseLerp(mapBounds.xMin, mapBounds.xMax, at.x * mapAxes.x) * mapSize.x,
            Mathf.InverseLerp(mapBounds.yMin, mapBounds.yMax, at.z * mapAxes.y) * mapSize.y);
        Vector2 inset = Vector2.Min(marker.rect.size * .5f, mapSize * .5f);
        marker.anchoredPosition = new Vector2(
            Mathf.Clamp(offset.x, inset.x, mapSize.x - inset.x),
            Mathf.Clamp(offset.y, inset.y, mapSize.y - inset.y));
    }

    public int[] RivalRanks(bool playerFinished)
    {
        if (progress == null) return null;
        if (!playerFinished) UpdateRank();
        var ranks = new int[progress.Length - 1];
        int first = playerFinished ? 0 : 1;
        for (int i = 1; i < progress.Length; i++) ranks[i - 1] = Rank(i, first);
        return ranks;
    }

    private int Rank(int index, int first = 0)
    {
        if (progress[index].FinishRank > 0) return progress[index].FinishRank;
        int rank = 1;
        for (int i = first; i < progress.Length; i++)
            if (progress[i].FinishRank > 0 || advances[i] > advances[index] ||
                (advances[i] == advances[index] && i < index)) rank++;
        return rank;
    }

    private void UpdateRank()
    {
        bool first = closest == null;
        if (first)
        {
            closest = new int[racers.Length];
            advances = new int[racers.Length];
        }
        int count = course.Length;
        for (int r = 0; r < racers.Length; r++)
        {
            if (progress[r].FinishRank > 0) continue;
            var at = racers[r].position;
            int nearest = 0;
            float distance = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                float d = (course[i] - new Vector2(at.x, at.z)).sqrMagnitude;
                if (d < distance) { distance = d; nearest = i; }
            }
            // The grid is immediately before the alignment seam.
            int delta = first ? nearest : nearest - closest[r];
            if (delta > count / 2) delta -= count;
            if (delta < -count / 2) delta += count;
            advances[r] += delta;
            closest[r] = nearest;
        }
        playerRank = Rank(0);
        if (leaderboard)
        {
            for (int i = 0; i < racers.Length; i++)
                leaderboard.ShowDriver(Rank(i), i);
        }
        else if (positionLabel) positionLabel.text = $"P{playerRank}";
    }
}
