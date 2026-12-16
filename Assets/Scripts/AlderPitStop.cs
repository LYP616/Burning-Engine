using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Package = CarController.PitPackage;

[DefaultExecutionOrder(50)] // Process pause and finish gates before pit input and movement.
public sealed class AlderPitStop : MonoBehaviour
{
    private enum Phase { Racing, Entry, WaitingForChoice, Service, Exit }
    public const float BaseServiceTime = 2f;
    private const float TyreTime = 4f, RepairTime = 6f;
    private const float ChoiceTime = 2f;
    private const float EntrySpeed = 18f, EntryBendSpeed = 16f, ExitSpeed = 22f, MergeSpeed = 20f;
    private const float LaneAcceleration = 14f, LaneDeceleration = 24f, PlannedDeceleration = 12f;
    private const float SplitStartX = AlderPitLayout.SplitStart, SplitEndX = AlderPitLayout.SplitEnd;
    private const float ApproachX = -143f, EntryEndX = AlderPitLayout.EntryEnd;
    private const float EntryStartX = SplitStartX;
    private const int ServiceBay = AlderPitLayout.ServiceBay, MergeHold = AlderPitLayout.MergeHold, MergeEnd = AlderPitLayout.MergeEnd;
    private const int MergeApproach = MergeHold - 1;
    private static readonly string[] Names = { "抓地轮组", "冲刺电池", "防撞外壳" };
    private static readonly string[] Benefits = { "抓地 +15%", "氮气速度加成 30% → 40%", "受到的碰撞推力 −30%" };
    private static readonly string[] Costs = { "极速 −5%", "氮气持续时间 −20%", "加速 −8%" };

    public static string PackageEffect(int card) => UiLanguage.Text(Benefits[card]) +
        (UiLanguage.IsEnglish ? ", " : "，") + UiLanguage.Text(Costs[card]);
    public static string PackageName(int card) => UiLanguage.Text(Names[card]);
    public static string EquippedName(Package package) => package == Package.None ? UiLanguage.Text("无") : PackageName((int)package - 1);

    private struct StraightSplit
    {
        public Vector3 Previous;
        public double Start;
        public float StartSpeed, LastCleanTime;
        public int ResetCount;
    }

    private Transform panel;
    private Text subtitle, timer, defaultLabel;
    private readonly Text[,] cardLabels = new Text[2, 3];
    private readonly Button[] cardButtons = new Button[2];
    private AlderRaceHud hud;
    private RaceStartCountdown countdown;
    private CarController car;
    private CarController[] drivers;
    private Collider pavement, circuit;
    private Rigidbody body;
    private Rigidbody[] bodies;
    private Vector3[] shapeCenters;
    private float[] shapeRadii, shapeHalfHeights;
    private StraightSplit[] splits;
    private Vector2 axes;
    private Phase phase;
    private int first, second, chosen = -1, waypoint;
    private Vector3[] route;
    private float clearance, roadHeight, speed, frozenReference, approachEstimate;
    private float mergeWaitSeconds;
    private double entered, choiceDeadline, parked, serviceStart, finished, pitSplitStart = -1, nextEstimate;
    private MaintenanceAlert work;
    private AlderPitDisplay display;
    private bool collisionsBefore, kinematicBefore, sampledAfterStart;
    private bool entryRequested, usedDefault, measuredReference, waitingForMerge;
    private string result;
    private int driverIndex;
    private AlderPitStop[] stops;
    private bool IsPlayer => driverIndex == 0;

    public bool Guiding => phase != Phase.Racing;
    public bool ServiceAvailable => car && phase == Phase.Racing && !car.HasFinishedRace;
    public bool SelectionOpen => IsPlayer && Guiding && chosen < 0;
    private Vector3 Forward => Vector3.right * axes.x;
    private float X(Vector3 point) => point.x * axes.x;
    private float Z(Vector3 point) => point.z * axes.y;

    public void Initialize(AlderRaceHud race, RaceStartCountdown start, Transform[] grid, Vector2 signs, Transform selection,
        int index = 0, AlderPitStop coordinator = null)
    {
        driverIndex = index;
        hud = race;
        countdown = start;
        axes = signs;
        panel = selection;
        if (panel) panel.gameObject.SetActive(false);

        if (coordinator)
        {
            pavement = coordinator.pavement;
            circuit = coordinator.circuit;
        }
        else
        {
            foreach (var mesh in FindObjectsOfType<MeshCollider>())
            {
                if (mesh.name == AlderPitLayout.PavementName) pavement = mesh;
                if (mesh.name == "COL_Alder_Track") circuit = mesh;
            }
        }
        if (!pavement || !circuit || (IsPlayer && !panel)) { enabled = false; return; }

        // These are the immutable presets captured when the race was launched.
        if (IsPlayer)
        {
            first = RacingSeries.RaceDefaultPitCard;
            second = RacingSeries.RaceAlternatePitCard;
            subtitle = panel.Find("Text_PitSelectionSubtitle").GetComponent<Text>();
            timer = panel.Find("Text_PitCountdownText").GetComponent<Text>();
            defaultLabel = panel.Find("Text_DefaultPitOption").GetComponent<Text>();
            for (int i = 0; i < cardButtons.Length; i++)
            {
                int option = i;
                string suffix = (i + 1).ToString("00");
                var card = panel.Find("Card_Option" + suffix);
                cardLabels[i, 0] = card.Find("Text_PartNameAndIcon").GetComponent<Text>();
                cardLabels[i, 1] = card.Find("Text_PerformanceChange").GetComponent<Text>();
                cardLabels[i, 2] = card.Find("Text_SelectionState").GetComponent<Text>();
                cardButtons[i] = panel.Find("Button_SelectPart" + suffix).GetComponent<Button>();
                cardButtons[i].onClick.AddListener(() => SelectCard(option));
            }
        }

        splits = new StraightSplit[grid.Length];
        drivers = new CarController[grid.Length];
        bodies = new Rigidbody[grid.Length];
        shapeCenters = new Vector3[grid.Length];
        shapeRadii = new float[grid.Length];
        shapeHalfHeights = new float[grid.Length];
        for (int i = 0; i < grid.Length; i++)
        {
            drivers[i] = grid[i].GetComponent<CarController>();
            bodies[i] = grid[i].GetComponent<Rigidbody>();
            var box = grid[i].GetComponent<BoxCollider>();
            Vector3 half = Vector3.Scale(box.size * .5f, grid[i].lossyScale);
            shapeCenters[i] = Vector3.Scale(box.center, grid[i].lossyScale);
            shapeRadii[i] = new Vector2(half.x, half.z).magnitude;
            shapeHalfHeights[i] = Mathf.Abs(half.y);
            splits[i].Start = -1;
        }
        car = drivers[driverIndex];
        body = bodies[driverIndex];
        car.UsesPitStrategy = true;
        clearance = car.PitGroundClearance;
        roadHeight = body.position.y - clearance;
        route = new Vector3[MergeEnd + 1];
        for (int i = 0; i < route.Length; i++)
        {
            Vector2 at = AlderPitLayout.Waypoint(i, driverIndex);
            route[i] = Surface(new Vector3(at.x * axes.x, 0, at.y * axes.y), out _);
        }
        if (!IsPlayer)
        {
            stops = coordinator.stops;
            display = coordinator.display;
            return;
        }
        display = new AlderPitDisplay(hud, pavement, axes, grid.Length);
        stops = new AlderPitStop[grid.Length];
        stops[0] = this;
        for (int i = 1; i < grid.Length; i++)
        {
            if (!grid[i].GetComponent<CircuitAutopilot>()) continue;
            stops[i] = gameObject.AddComponent<AlderPitStop>();
            stops[i].Initialize(race, start, grid, signs, null, i, this);
        }
    }

    private Vector3 Surface(Vector3 point, out Vector3 normal)
    {
        point.y = 40f;
        var ray = new Ray(point, Vector3.down);
        bool found = pavement.Raycast(ray, out var hit, 45f) || circuit.Raycast(ray, out hit, 45f);
        normal = found ? hit.normal : Vector3.up;
        point.y = (found ? hit.point.y : roadHeight) + clearance / Mathf.Max(.75f, normal.y);
        return point;
    }

    public bool TryGetMergePoint(out Vector3 point)
    {
        if (stops != null)
            foreach (var stop in stops)
                if (stop && stop.phase == Phase.Exit && stop.waypoint >= MergeApproach)
                {
                    point = stop.route[MergeEnd];
                    return true;
                }
        point = default;
        return false;
    }

    // A parked car is outside the through lane. Queue only behind moving pit traffic,
    // breaking simultaneous entries by grid index to avoid two cars waiting on each other.
    private bool YieldInLane()
    {
        foreach (var stop in stops)
        {
            if (!stop || stop == this || (stop.phase != Phase.Entry && stop.phase != Phase.Exit)) continue;
            float gap = X(stop.body.position) - X(body.position);
            if (gap < 0f || (gap == 0f && driverIndex < stop.driverIndex)) continue;
            if (gap < shapeRadii[driverIndex] + shapeRadii[stop.driverIndex] + 1.5f) return true;
        }
        return false;
    }

    public bool TryGetAiApproach(int index, out Vector3 target)
    {
        target = default;
        if (stops == null || index <= 0 || index >= stops.Length) return false;
        var stop = stops[index];
        if (!stop || !stop.MustPit || !stop.ShowApproach) return false;
        var at = stop.body.position;
        target = new Vector3((X(at) + 16f) * axes.x, at.y, -105.5f * axes.y);
        return true;
    }

    private bool IsOnStraight(Vector3 position) =>
        Z(position) >= -128f && Z(position) <= -91f &&
        Mathf.Abs(position.y - (roadHeight + clearance)) < 3f;

    private void TrackStraightSplits(double now)
    {
        for (int i = 0; i < splits.Length; i++)
        {
            ref StraightSplit split = ref splits[i];
            Vector3 current = bodies[i].position;
            Vector3 before = split.Previous;
            split.Previous = current;
            int resets = drivers[i].ResetCount;
            bool noReset = split.ResetCount == resets;
            split.ResetCount = resets;
            if (!sampledAfterStart || !noReset || drivers[i].HasFinishedRace || drivers[i].PitGuided ||
                !IsOnStraight(current) || !IsOnStraight(before) || (current - before).sqrMagnitude >= 25f)
            {
                split.Start = -1;
                continue;
            }
            float prevX = X(before), x = X(current);
            if (x < prevX - .02f) split.Start = -1;
            if (prevX < SplitStartX && x >= SplitStartX)
            {
                split.Start = CrossingTime(now, prevX, x, SplitStartX);
                split.StartSpeed = (x - prevX) / Time.fixedDeltaTime;
            }
            if (prevX < SplitEndX && x >= SplitEndX && split.Start >= 0)
            {
                float duration = (float)(CrossingTime(now, prevX, x, SplitEndX) - split.Start);
                // Reject interrupted passes, such as a prolonged stop or wrong-way excursion.
                if (duration > 0f && duration <= 30f) split.LastCleanTime = duration;
                split.Start = -1;
            }
            if (split.Start >= 0 && now - split.Start > 30) split.Start = -1;
        }
        sampledAfterStart = true;
    }

    private static double CrossingTime(double now, float before, float current, float line) =>
        now - Time.fixedDeltaTime * (1f - (line - before) / (current - before));

    private float ReferenceTime()
    {
        if (splits[0].LastCleanTime > 0f) return splits[0].LastCleanTime;
        float sum = 0f;
        int samples = 0;
        for (int i = 1; i < splits.Length; i++)
        {
            if (splits[i].LastCleanTime <= 0f) continue;
            sum += splits[i].LastCleanTime;
            samples++;
        }
        return samples == 0 ? 0f : sum / samples;
    }

    private bool MustPit => car.ConditionAlerts != MaintenanceAlert.None;

    private MaintenanceAlert PlanService()
    {
        // Every visit refuels. A voluntary visit also gets fresh tires. On a mandatory
        // stop, replace tires that would go bad in the laps after this straight.
        var services = MaintenanceAlert.Fuel;
        if (!MustPit || RaceCondition.TyresDue(car.TyreCondition, hud.RemainingLapsFor(driverIndex) - 1))
            services |= MaintenanceAlert.Tyres;
        if (car.BodyCondition < 1f) services |= MaintenanceAlert.Damage;
        return services;
    }

    private float Duration(MaintenanceAlert services) => car.ServiceDuration(
        (services & MaintenanceAlert.Damage) != 0 ? RepairTime :
        (services & MaintenanceAlert.Tyres) != 0 ? TyreTime : BaseServiceTime);

    private void AdvanceService(MaintenanceAlert service, double now)
    {
        if ((work & service) == 0) return;
        double progress = (now - serviceStart) / Duration(service);
        display.Animate(driverIndex, service, (float)progress);
        if (progress < 1d - 1e-6) return;
        car.ServiceRaceCondition(service);
        work &= ~service;
    }

    private void FixedUpdate()
    {
        if (!countdown || !countdown.HasStarted) return;
        double now = Time.fixedTimeAsDouble;
        if (IsPlayer) TrackStraightSplits(now);
        if (entryRequested && !ShowApproach) entryRequested = false;
        if ((entryRequested || MustPit) && CanEnter) BeginEntry(now);
        if (!Guiding) return;
        LockDefaultIfExpired(now);

        if (phase == Phase.WaitingForChoice)
        {
            if (chosen < 0) return;
            serviceStart = now;
            phase = Phase.Service;
        }
        if (phase == Phase.Service)
        {
            // Crews work in parallel, with each individual repair applied on completion.
            AdvanceService(MaintenanceAlert.Fuel, now);
            AdvanceService(MaintenanceAlert.Tyres, now);
            AdvanceService(MaintenanceAlert.Damage, now);
            if (work != MaintenanceAlert.None) return;
            var selectedPackage = (Package)(chosen + 1);
            if (car.EquippedPackage != selectedPackage)
            {
                car.FitPackage(selectedPackage);
                if (IsPlayer) RacingSeries.InstallPackage(selectedPackage);
            }
            if (IsPlayer && RacingSeries.InRace && now - parked < 3d)
            {
                AchievementProgress.Record(AchievementProgress.Stat.FastPitStops);
                PlayerPrefs.Save();
            }
            phase = Phase.Exit;
        }

        Vector3 position = body.position;
        waitingForMerge = false;
        // Confirm arrival on the next physics tick, after the kinematic move actually ran.
        while (Vector3.SqrMagnitude(position - route[waypoint]) < .0001f)
        {
            if (waypoint == MergeEnd)
            {
                if (MergeRunoutClear(position, 0f, speed)) Finish(now);
                else HoldForMerge();
                return;
            }
            if (phase == Phase.Exit && waypoint == MergeHold && !MergeRouteClear(position, MergeHold + 1, speed))
            {
                HoldForMerge();
                return;
            }
            if (waypoint++ == ServiceBay)
            {
                StopGuidedCar();
                parked = now;
                phase = Phase.WaitingForChoice;
                return;
            }
        }
        if (YieldInLane())
        {
            StopGuidedCar();
            return;
        }
        int stopAt = phase == Phase.Entry ? ServiceBay : -1;
        if (phase == Phase.Exit && waypoint >= MergeApproach && !MergeRouteClear(position, waypoint, speed))
        {
            if (waypoint > MergeHold)
            {
                // Traffic can change after the commitment point. Do not advance into a lost gap.
                HoldForMerge();
                return;
            }
            stopAt = MergeHold;
        }
        Vector3 target = route[waypoint];
        Vector3 heading = Vector3.ProjectOnPlane(target - position, Vector3.up);
        Vector3 next = Advance(position, waypoint, stopAt, ref speed, Time.fixedDeltaTime);
        // The through lane follows the sloping edge of the ramp beside the level bays.
        next = Surface(next, out var up);
        body.MovePosition(next);
        car.ShowPitSpeed(Vector3.Distance(position, next) / Time.fixedDeltaTime);
        if (heading.sqrMagnitude > .001f)
        {
            var facing = waypoint == MergeEnd ? Vector3.Slerp(heading.normalized, Forward, .7f) : heading;
            var orientation = Quaternion.LookRotation(Vector3.ProjectOnPlane(facing, up), up);
            body.MoveRotation(Quaternion.RotateTowards(body.rotation, orientation, 180f * Time.fixedDeltaTime));
        }
    }

    private void StopGuidedCar()
    {
        speed = 0f;
        car.ShowPitSpeed(0f);
    }

    private void HoldForMerge()
    {
        waitingForMerge = true;
        mergeWaitSeconds += Time.fixedDeltaTime;
        StopGuidedCar();
    }

    private static float SegmentLimit(int index)
    {
        if (index < 2) return EntryBendSpeed;
        if (index <= ServiceBay) return EntrySpeed;
        return index < MergeHold ? ExitSpeed : MergeSpeed;
    }

    private Vector3 Advance(Vector3 position, int index, int stopAt, ref float speed, float dt)
    {
        float targetSpeed = SegmentLimit(index);
        float distance = Vector3.Distance(position, route[index]);
        int last = index <= ServiceBay ? ServiceBay : MergeEnd;
        for (int node = index; node <= last; node++)
        {
            if (node > index) distance += Vector3.Distance(route[node - 1], route[node]);
            if (node == stopAt)
            {
                targetSpeed = Mathf.Min(targetSpeed, Mathf.Sqrt(2f * PlannedDeceleration * distance));
                break;
            }
            if (node == last) break;
            float nextLimit = SegmentLimit(node + 1);
            if (nextLimit < targetSpeed)
                targetSpeed = Mathf.Min(targetSpeed, Mathf.Sqrt(nextLimit * nextLimit + 2f * PlannedDeceleration * distance));
        }
        speed = Mathf.MoveTowards(speed, targetSpeed, (speed > targetSpeed ? LaneDeceleration : LaneAcceleration) * dt);
        return Vector3.MoveTowards(position, route[index], speed * dt);
    }

    private float SimulateSegment(ref Vector3 position, int index, int stopAt, ref float speed)
    {
        float dt = Time.fixedDeltaTime;
        int tick = 0;
        for (; tick < 500 && Vector3.SqrMagnitude(position - route[index]) >= .0001f; tick++)
            position = Advance(position, index, stopAt, ref speed, dt);
        return tick * dt;
    }

    private bool MergeRouteClear(Vector3 position, int firstSegment, float initialSpeed)
    {
        float start = 0f, segmentSpeed = initialSpeed;
        for (int i = firstSegment; i <= MergeEnd; i++)
        {
            Vector3 from = position;
            float duration = SimulateSegment(ref position, i, -1, ref segmentSpeed);
            if (i > MergeHold && duration > 0f && !MergeSegmentClear(from, position, start, duration)) return false;
            start += duration;
        }
        return MergeRunoutClear(position, start, segmentSpeed);
    }

    private bool MergeRunoutClear(Vector3 position, float start, float exitSpeed)
    {
        const float horizon = .6f;
        float distance = Mathf.Max(exitSpeed, MergeSpeed) * horizon + .5f * LaneAcceleration * horizon * horizon;
        return MergeSegmentClear(position, position + Forward * distance, start, horizon);
    }

    private bool MergeSegmentClear(Vector3 from, Vector3 to, float start, float duration)
    {
        Vector3 center = Quaternion.LookRotation(Forward) * shapeCenters[driverIndex];
        for (int i = 0; i < bodies.Length; i++)
        {
            // Kinematic pit traffic is already ordered by YieldInLane. A following
            // driver must never block its leader from merging back onto the track.
            if (i == driverIndex || drivers[i].PitGuided) continue;
            var other = bodies[i];
            Vector3 relative = other.position + other.rotation * shapeCenters[i] + other.velocity * start - (from + center);
            Vector3 movement = other.velocity * duration - (to - from);
            Vector2 a = new Vector2(relative.x, relative.z), v = new Vector2(movement.x, movement.z);
            float nearest = v.sqrMagnitude > .0001f ? Mathf.Clamp01(-Vector2.Dot(a, v) / v.sqrMagnitude) : 0f;
            float minSpacing = shapeRadii[driverIndex] + shapeRadii[i] + .8f;
            if (Mathf.Abs(relative.y + nearest * movement.y) <= shapeHalfHeights[driverIndex] + shapeHalfHeights[i] + .8f &&
                (a + nearest * v).sqrMagnitude < minSpacing * minSpacing) return false;
        }
        return true;
    }

    private void Finish(double now)
    {
        var forward = Quaternion.LookRotation(Forward);
        body.rotation = forward;
        car.SetRecoveryPose(body.position, forward);
        Release();
        if (!body.isKinematic) body.velocity = Forward * speed;
        car.ShowPitSpeed(speed);
        phase = Phase.Racing;
        finished = now;
        if (!IsPlayer)
        {
            car.GetComponent<CircuitAutopilot>().OnResetToTrack();
            return;
        }

        string title = UiLanguage.Format("换装 · {0}", PackageName(chosen));
        if ((int)packageBefore == chosen + 1) title += UiLanguage.Text("（未更换）");
        double splitFrom = pitSplitStart >= 0 ? pitSplitStart : entered;
        result = frozenReference > 0f
            ? UiLanguage.Format("{0} · {1} {2:+0.0;-0.0;0.0} 秒", title,
                UiLanguage.Text(measuredReference ? "实测损失" : "估算损失"), now - splitFrom - frozenReference)
            : UiLanguage.Format("{0} · 进出站用时 {1:0.0} 秒", title, now - entered);
        if (mergeWaitSeconds > .05f)
            result += UiLanguage.Format(" · 并线等待 {0:0.0} 秒", mergeWaitSeconds);
        RacingSeries.RecordPitResult(result);
    }

    private void Release()
    {
        body.isKinematic = kinematicBefore;
        body.detectCollisions = collisionsBefore;
        car.PitGuided = false;
    }

    private void OnDisable()
    {
        entryRequested = false;
        if (Guiding && body) Release();
        if (panel) panel.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (IsPlayer) display?.Dispose();
    }

    private bool CanApproach => isActiveAndEnabled && countdown.HasStarted && car.CanDrive &&
        (IsPlayer ? !hud.PlayerFinished : !car.HasFinishedRace) &&
        phase == Phase.Racing && Vector3.Dot(body.rotation * Vector3.forward, Forward) > .35f &&
        Vector3.Dot(body.velocity, Forward) >= -.05f && Mathf.Abs(body.position.y - (roadHeight + clearance)) < 4f;

    public bool ShowApproach => CanApproach && X(body.position) >= ApproachX && X(body.position) <= EntryEndX &&
        Z(body.position) >= -137f && Z(body.position) <= -84f;

    public bool CanEnter => ShowApproach && Time.timeScale > 0f &&
        X(body.position) >= EntryStartX;

    private Package packageBefore;

    public void TryEnter()
    {
        if (ShowApproach && !MustPit && Time.timeScale > 0f) entryRequested = !entryRequested;
    }

    private void BeginEntry(double now)
    {
        entryRequested = false;
        entered = now;
        choiceDeadline = entered + ChoiceTime;
        chosen = -1;
        mergeWaitSeconds = 0f;
        work = PlanService();
        float approachingSpeed = Mathf.Max(0f, Vector3.Dot(body.velocity, Forward));
        if (IsPlayer)
        {
            pitSplitStart = splits[0].ResetCount == car.ResetCount ? splits[0].Start : -1;
            frozenReference = pitSplitStart >= 0 ? ReferenceTime() : 0f;
            measuredReference = frozenReference > 0f;
            if (!measuredReference)
                frozenReference = pitSplitStart >= 0 ? EstimatedStraightTime(approachingSpeed) :
                    DriveTime(Mathf.Max(0f, SplitEndX - X(body.position)), approachingSpeed);
        }
        else
        {
            // Wet and technical races favor grip. Dry rivals vary their choices by driving style.
            var package = RacingSeries.Course == 2 ? Package.GripWheels :
                driverIndex == 1 ? Package.ArmoredShell :
                driverIndex == 3 || RacingSeries.Course == 1 ? Package.SprintBattery : Package.GripWheels;
            chosen = (int)package - 1;
        }
        packageBefore = car.EquippedPackage;
        // Settle into the speed-limited lane even on a late request during a boost.
        speed = Mathf.Min(approachingSpeed, 30f);
        collisionsBefore = body.detectCollisions;
        kinematicBefore = body.isKinematic;
        body.velocity = body.angularVelocity = Vector3.zero;
        body.detectCollisions = false;
        body.isKinematic = true;
        car.PitGuided = true;
        phase = Phase.Entry;
        waypoint = EntryWaypoint(body.position);
        if (!IsPlayer) return;
        PrepareCards();
        if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
        panel.gameObject.SetActive(true);
    }

    private void Update()
    {
        if (!SelectionOpen || Time.timeScale == 0f) return;
        LockDefaultIfExpired(Time.timeAsDouble);
        var keys = Keyboard.current;
        if (keys == null || !SelectionOpen) return;
        if (keys.digit1Key.wasPressedThisFrame || keys.numpad1Key.wasPressedThisFrame) SelectCard(0);
        else if (keys.digit2Key.wasPressedThisFrame || keys.numpad2Key.wasPressedThisFrame) SelectCard(1);
    }

    private void LockDefaultIfExpired(double now)
    {
        if (SelectionOpen && now >= choiceDeadline) Lock(first, true);
    }

    private void SelectCard(int index)
    {
        if (!SelectionOpen || Time.timeScale == 0f) return;
        if (Time.timeAsDouble >= choiceDeadline) Lock(first, true);
        else Lock(index == 0 ? first : second, false);
    }

    private void Lock(int selection, bool fromTimeout)
    {
        chosen = selection;
        usedDefault = fromTimeout;
        if (EventSystem.current && EventSystem.current.currentSelectedGameObject &&
            EventSystem.current.currentSelectedGameObject.transform.IsChildOf(panel))
            EventSystem.current.SetSelectedGameObject(null);
        panel.gameObject.SetActive(false);
    }

    private void PrepareCards()
    {
        subtitle.text = UiLanguage.Format("按 1 / 2 或点击选卡 · 剩余 {0} 圈", hud.RemainingLaps);
        defaultLabel.text = UiLanguage.Format("超时默认 1 · {0}　|　已装备 · {1}", PackageName(first), EquippedName(packageBefore));
        for (int i = 0; i < cardButtons.Length; i++)
        {
            int card = i == 0 ? first : second;
            var package = (Package)(card + 1);
            cardLabels[i, 0].text = PackageName(card) + (package == packageBefore ? UiLanguage.Text("（当前已装）") : "");
            car.PreviewPackage(package, out var before, out var after);
            string Row(string name, float a, float b) => Mathf.Approximately(a, b) ? "" :
                $"{name} {a * 100:0.#}% → {b * 100:0.#}%";
            var effects = new[]
            {
                Row(UiLanguage.Text("抓地"), before.Grip, after.Grip), Row(UiLanguage.Text("极速"), before.Speed, after.Speed),
                Row(UiLanguage.Text("氮气速度加成"), before.BoostBonus, after.BoostBonus), Row(UiLanguage.Text("氮气持续时间"), before.BoostDurationFactor, after.BoostDurationFactor),
                Row(UiLanguage.Text("碰撞推力"), before.Impulse, after.Impulse), Row(UiLanguage.Text("加速"), before.Acceleration, after.Acceleration)
            };
            var changed = System.Array.FindAll(effects, effect => effect.Length != 0);
            int middle = (changed.Length + 1) / 2;
            cardLabels[i, 1].text = changed.Length == 0 ? UiLanguage.Text("维持当前性能") : string.Join("   ", changed, 0, middle);
            cardLabels[i, 2].text = package == packageBefore ? UiLanguage.Text("不会重复叠加") :
                changed.Length > middle ? string.Join("   ", changed, middle, changed.Length - middle) : UiLanguage.Text("施工完成后生效");
        }
    }

    private void LateUpdate()
    {
        if (IsPlayer) display?.Refresh(drivers, countdown.HasStarted);
        if (!SelectionOpen) return;
        bool paused = Time.timeScale == 0f;
        timer.text = paused ? UiLanguage.Format("已暂停 · {0} 继续", PcPlayerWindow.PauseKeyLabel) : UiLanguage.Format("倒计时  {0:0.0} 秒", System.Math.Max(0, choiceDeadline - Time.timeAsDouble));
        foreach (var button in cardButtons) button.interactable = !paused;
    }

    public string ApproachText()
    {
        if (!ShowApproach) return "";
        double now = Time.timeAsDouble;
        if (now >= nextEstimate)
        {
            nextEstimate = now + .2;
            float forward = Mathf.Max(0f, Vector3.Dot(body.velocity, Forward));
            float approachDistance = Mathf.Max(0f, EntryStartX - X(body.position));
            float compareApproach = Mathf.Max(0f, SplitStartX - X(body.position));
            Vector3 simulatedEntry = body.position + Forward * approachDistance;
            float forwardAtEntry = approachDistance > 0f ? SpeedAfterDistance(forward, approachDistance) : forward;
            float actualApproach = (float)(splits[0].Start >= 0 ? now - splits[0].Start :
                DriveTime(approachDistance, forward) - DriveTime(compareApproach, forward));
            float reference = ReferenceTime();
            if (reference <= 0f)
                reference = EstimatedStraightTime(SpeedAfterDistance(forward, compareApproach));
            approachEstimate = Mathf.Max(0f, actualApproach + EstimateGuide(simulatedEntry, forwardAtEntry) - reference);
        }
        string entryText;
        if (MustPit)
            entryText = UiLanguage.Text("必须进站 · 自动引导");
        else if (entryRequested)
            entryText = UiLanguage.Text("已预约进站 · E 取消");
        else if (CanEnter)
            entryText = UiLanguage.Text("<color=#FFDA6A>E 进站</color>");
        else
            entryText = UiLanguage.Text("E 预约进站");
        return UiLanguage.Format("{0}\n剩余 {1} 圈 · 预计损失 {2:0.0} 秒（不含并线等待）", entryText, hud.RemainingLaps, approachEstimate);
    }

    private float EstimateGuide(Vector3 position, float initialSpeed)
    {
        float simulatedSpeed = Mathf.Min(initialSpeed, 30f);
        float time = 0f;
        for (int i = EntryWaypoint(position); i < route.Length; i++)
        {
            time += SimulateSegment(ref position, i, i <= ServiceBay ? ServiceBay : -1, ref simulatedSpeed);
            if (i != ServiceBay) continue;
            time = Mathf.Max(time, ChoiceTime) + Duration(PlanService());
            simulatedSpeed = 0f;
        }
        return time;
    }

    private int EntryWaypoint(Vector3 position)
    {
        int index = 0;
        while (index < 2 && X(position) > X(route[index])) index++;
        return index;
    }

    private float SpeedAfterDistance(float speedNow, float distance) =>
        Mathf.Min(car.PlayerForwardSpeedLimit, Mathf.Sqrt(speedNow * speedNow + 2f * car.DriveAcceleration * distance));

    private float EstimatedStraightTime(float forward) =>
        DriveTime(SplitEndX - SplitStartX, splits[0].Start >= 0 ? splits[0].StartSpeed : forward);

    private float DriveTime(float distance, float speedNow) =>
        TravelTime(distance, speedNow, Mathf.Max(1f, car.PlayerForwardSpeedLimit), Mathf.Max(.1f, car.DriveAcceleration));

    private static float TravelTime(float distance, float speedNow, float top, float acceleration)
    {
        speedNow = Mathf.Min(speedNow, top);
        float accelerating = (top * top - speedNow * speedNow) / (2f * acceleration);
        return distance < accelerating ? (Mathf.Sqrt(speedNow * speedNow + 2f * acceleration * distance) - speedNow) / acceleration :
            (top - speedNow) / acceleration + (distance - accelerating) / top;
    }

    public string StatusText()
    {
        if (phase == Phase.Racing) return Time.timeAsDouble - finished <= 6 ? result ?? "" : "";
        if (chosen < 0) return phase == Phase.WaitingForChoice ? UiLanguage.Text("已停稳 · 等待选卡") : UiLanguage.Text("进站减速 · 选择换装包");
        if (phase == Phase.Service)
        {
            string tasks = (work & MaintenanceAlert.Fuel) != 0 ? UiLanguage.Text("加油") : "";
            if ((work & MaintenanceAlert.Tyres) != 0) tasks += (tasks.Length > 0 ? " + " : "") + UiLanguage.Text("换胎");
            if ((work & MaintenanceAlert.Damage) != 0) tasks += (tasks.Length > 0 ? " + " : "") + UiLanguage.Text("修车");
            double remaining = System.Math.Max(0, serviceStart + Duration(work) - Time.timeAsDouble);
            return $"{tasks} · {remaining:0.0}s";
        }
        string action = waitingForMerge ? UiLanguage.Format("等待安全并线 · {0:0.0} 秒", mergeWaitSeconds) :
            phase == Phase.Exit ? UiLanguage.Text("正在出站") :
            usedDefault ? UiLanguage.Text("超时 · 已选默认") : UiLanguage.Text("已选换装 · 进站减速");
        return $"{action} · {PackageName(chosen)}";
    }
}
