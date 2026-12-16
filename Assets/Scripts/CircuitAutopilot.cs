using UnityEngine;

[RequireComponent(typeof(CarController), typeof(RaceStartCountdown))]
public sealed class CircuitAutopilot : MonoBehaviour
{
    [SerializeField] private Vector2[] centerline;
    [SerializeField, Min(0.1f)] private float rollingSpeed = 5f;
    [SerializeField, Min(0.1f)] private float cruiseSpeed = 19f;
    [SerializeField, Min(0.1f)] private float cornerSpeed = 9f;
    [SerializeField, Min(0.1f)] private float minimumLookAhead = 5f;
    [SerializeField, Min(0.1f)] private float maximumLookAhead = 11f;

    private RaceStartCountdown countdown;
    private CarController car;
    private AlderPitStop pit;
    private Transform[] grid;
    private CarController[] drivers;
    private Rigidbody[] bodies;
    private float[] halfLengths, halfWidths;
    private Vector2[] raceLine;
    private float[] segmentLengths;
    private float[] cornerLimits;
    private Vector2 trackAxes;
    private System.Random mistakes;
    private int station;
    private int passingDriver = -1;
    private float passingLane, laneShift, passDeadline, nextPass;
    private float nextMistake, mistakeEnds, recoveryShift;
    private float contactUntil, contactCooldown;
    private bool contactWithWall;
    private float launchUntil, launchLane;
    private float ownHalfLength = 5f;
    private MeshCollider recoverySurface;
    private float recoveryClearance;
    private int driverIndex, nitroBudget;
    private float nextNitroOpportunity, stalledTime;
    public bool BoostRequested { get; private set; }
    private bool started, passLaneBlocked, returningToLine, wet;
    private ContactLevel contactLevel;
    private DriverStyle style;

    private const float LaneHalfWidth = 9.3f;
    private const float LaneSeparation = 5.5f;
    private const float ReactionTime = 1.1f;

    private enum DriverStyle { Steady, Attacking, StraightLine }
    private enum ContactLevel { None, Brush, Impact, Heavy }

    public void ConfigureRace(Vector2[] racingLine, int course, Transform[] racers, int gridIndex,
        Vector2 axes, int seed, AlderPitStop pitStop)
    {
        if (racingLine == null || racingLine.Length < 4) return;
        if (centerline == null || centerline.Length == 0) centerline = racingLine;
        if (centerline.Length != racingLine.Length) return;
        raceLine = racingLine;
        grid = racers;
        drivers = new CarController[grid.Length];
        bodies = new Rigidbody[grid.Length];
        halfLengths = new float[grid.Length];
        halfWidths = new float[grid.Length];
        for (int i = 0; i < grid.Length; i++)
        {
            drivers[i] = grid[i].GetComponent<CarController>();
            bodies[i] = grid[i].GetComponent<Rigidbody>();
            var bodyCollider = grid[i].GetComponent<BoxCollider>();
            halfLengths[i] = bodyCollider ? bodyCollider.size.z * Mathf.Abs(grid[i].lossyScale.z) * .5f : 5f;
            halfWidths[i] = bodyCollider ? bodyCollider.size.x * Mathf.Abs(grid[i].lossyScale.x) * .5f : 2.3f;
        }

        trackAxes = axes;
        pit = pitStop;
        driverIndex = gridIndex;
        cruiseSpeed = car.HealthySpeed;
        nitroBudget = gridIndex == 2 ? 2 : 3;
        var circuit = GameObject.Find("COL_Alder_Track");
        recoverySurface = circuit ? circuit.GetComponent<MeshCollider>() : null;
        var ownBox = GetComponent<BoxCollider>();
        recoveryClearance = ownBox ? car.PitGroundClearance + .06f : 1.5f;
        style = gridIndex == 1 ? DriverStyle.Attacking :
            gridIndex == 3 ? DriverStyle.StraightLine : DriverStyle.Steady;
        ownHalfLength = halfLengths[gridIndex];
        wet = course == 2;
        mistakes = new System.Random(unchecked(seed * 31 + gridIndex * 1009));
        nextMistake = Time.fixedTime + 8f;
    }

    private bool Attacking => style == DriverStyle.Attacking;
    private bool StraightLine => style == DriverStyle.StraightLine;

    private void Awake()
    {
        countdown = GetComponent<RaceStartCountdown>();
        car = GetComponent<CarController>();
    }

    public void NotifyContact(float contactSpeed, bool wall)
    {
        float now = Time.fixedTime;
        var nextLevel = contactSpeed < 3f ? ContactLevel.Brush : contactSpeed < 8f ? ContactLevel.Impact : ContactLevel.Heavy;
        if ((now < contactUntil && (nextLevel < contactLevel ||
            nextLevel == contactLevel && (!wall || contactWithWall))) ||
            (now < contactCooldown && now >= contactUntil)) return;
        contactLevel = nextLevel;
        contactWithWall = wall;
        contactUntil = now + (nextLevel == ContactLevel.Brush ? .18f : nextLevel == ContactLevel.Impact ? .40f : wall ? 1.25f : .57f);
        contactCooldown = now + .44f;
    }

    public void OnResetToTrack()
    {
        passingDriver = -1;
        returningToLine = false;
        laneShift = 0f;
        nextPass = Time.fixedTime + 1f;
        contactLevel = ContactLevel.None;
        contactWithWall = false;
        contactUntil = mistakeEnds = stalledTime = 0f;
        contactCooldown = Time.fixedTime + .65f;
    }

    public bool TryRecoveryPosition(Vector3 checkpoint, Quaternion heading, out Vector3 position)
    {
        position = checkpoint;
        if (!recoverySurface || bodies == null) return true;
        Vector3 right = heading * Vector3.right, forward = heading * Vector3.forward;
        for (int row = 0; row < 5; row++)
        for (int lane = 0; lane < 3; lane++)
        {
            float side = lane == 0 ? 0f : (lane == 1 ? 1f : -1f) * (driverIndex % 2 == 0 ? -1f : 1f);
            Vector3 candidate = checkpoint - forward * (row * 12f) + right * (side * 6.4f);
            var ray = new Ray(candidate + Vector3.up * 15f, Vector3.down);
            if (!recoverySurface.Raycast(ray, out var hit, 30f) || Mathf.Abs(hit.point.y - checkpoint.y) > 6f) continue;
            candidate.y = hit.point.y + recoveryClearance;
            // Check both tire sides so a recovery doesn't place half the car beyond the asphalt.
            if (!recoverySurface.Raycast(new Ray(ray.origin + right * halfWidths[driverIndex], Vector3.down), out _, 30f) ||
                !recoverySurface.Raycast(new Ray(ray.origin - right * halfWidths[driverIndex], Vector3.down), out _, 30f)) continue;
            bool occupied = false;
            for (int i = 0; i < bodies.Length && !occupied; i++)
            {
                var other = bodies[i];
                if (i == driverIndex || !other || drivers[i].PitGuided) continue;
                Vector3 delta = other.position - candidate;
                Vector3 otherForward = other.rotation * Vector3.forward, otherRight = other.rotation * Vector3.right;
                float reachAcross = Mathf.Abs(Vector3.Dot(otherForward, right)) * halfLengths[i] +
                    Mathf.Abs(Vector3.Dot(otherRight, right)) * halfWidths[i];
                float reachAlong = Mathf.Abs(Vector3.Dot(otherForward, forward)) * halfLengths[i] +
                    Mathf.Abs(Vector3.Dot(otherRight, forward)) * halfWidths[i];
                occupied = Mathf.Abs(delta.y) < 3f &&
                    Mathf.Abs(Vector3.Dot(delta, right)) < halfWidths[driverIndex] + reachAcross + 1f &&
                    Mathf.Abs(Vector3.Dot(delta, forward)) < ownHalfLength + reachAlong + 1.5f;
            }
            if (occupied) continue;
            position = candidate;
            return true;
        }
        return false;
    }

    public void GetInputs(float speed, float maximumSpeed,
        out float throttle, out float steering, out float brake)
    {
        throttle = steering = brake = 0f;
        BoostRequested = false;
        if (centerline == null || centerline.Length < 4) return;
        if (segmentLengths == null) CachePathGeometry();

        Vector3 position = transform.position;
        var point = new Vector2(position.x, position.z);
        UpdateStation(point);
        Vector2 tangent = Tangent(station);
        Vector2 right = new Vector2(tangent.y, -tangent.x);
        float signedBend = Vector2.SignedAngle(tangent, Tangent(station + 4));
        float bend = Mathf.Abs(signedBend);
        float targetSpeed = rollingSpeed;
        Vector3 pitAim = default;
        bool enteringPit = pit && pit.TryGetAiApproach(driverIndex, out pitAim);
        bool nearPit = enteringPit || InPitStraight(point);
        float referenceLane = raceLine == null ? 0f : Vector2.Dot(centerline[station] - raceLine[station], right);
        float now = Time.fixedTime;
        Vector3 pathForward = new Vector3(tangent.x, 0f, tangent.y);
        float alignment = Vector3.Dot(transform.forward, pathForward);
        // A sideways impact can strand a driver across a bank, or leave a
        // queue with zero commanded throttle. Recover to an unoccupied checkpoint.
        bool stalled = countdown.HasStarted && !enteringPit && !car.PitGuided &&
            (speed < 1.2f || (alignment < -.2f && speed < 8f));
        stalledTime = stalled ? stalledTime + Time.fixedDeltaTime : 0f;
        if (stalledTime > 3f)
        {
            car.ResetCar();
            return;
        }
        bool hardWallHit = contactWithWall && contactLevel == ContactLevel.Heavy;
        bool heavyRecovery = hardWallHit && now < contactUntil;
        if (hardWallHit && now >= contactUntil &&
            now <= contactUntil + Time.fixedDeltaTime * 1.5f && (speed < 1.2f || alignment < .3f))
        {
            car.ResetCar();
            return;
        }
        bool contact = now < contactUntil;
        bool launching = false;
        bool yielding = false;
        bool sideBySide = false;

        if (countdown.HasStarted)
        {
            targetSpeed = PlanSpeed(speed, maximumSpeed, point, tangent, car.IsBoosting ? car.BoostSpeedFactor : 1f);
            if (grid != null)
            {
                float lane = Vector2.Dot(point - raceLine[station], right);
                if (!started)
                {
                    started = true;
                    launchLane = lane;
                    launchUntil = now + .85f;
                }
                launching = now < launchUntil;
                sideBySide = HasOverlap(point, tangent, right);
                yielding = TryYieldToPit(point, tangent, right, speed, out float mergeSpeed);
                UpdateTraffic(point, tangent, right, lane, referenceLane + laneShift, speed, targetSpeed, bend,
                    nearPit || yielding || contact || launching || sideBySide || now < mistakeEnds);
                int leader = FindLeader(point, tangent, right, speed, out float gap);
                if (leader >= 0)
                {
                    float length = ownHalfLength * 2f;
                    float clearance = gap - ownHalfLength - halfLengths[leader];
                    float pace = Mathf.InverseLerp(2f, cruiseSpeed, speed);
                    float comfortableGap = Attacking ? Mathf.Lerp(1f, 1.4f, pace) :
                        StraightLine ? Mathf.Lerp(1.2f, 1.7f, pace) : Mathf.Lerp(1.5f, 2f, pace);
                    float frontSpeed = ForwardSpeed(leader, tangent);
                    float followingDistance = Mathf.Lerp(1.6f, comfortableGap * length, Mathf.Clamp01(frontSpeed / 13f));
                    float followSpeed = frontSpeed + (clearance - followingDistance) * .70f;
                    bool emergency = (speed - frontSpeed) * ReactionTime > Mathf.Max(1f, clearance);
                    float crawl = leader == passingDriver && !passLaneBlocked && !emergency ? 1.6f : 0f;
                    if (emergency) followSpeed = Mathf.Min(followSpeed, frontSpeed);
                    targetSpeed = Mathf.Min(targetSpeed, Mathf.Max(crawl, followSpeed));
                }

                if (yielding) targetSpeed = Mathf.Min(targetSpeed, mergeSpeed);
                if (enteringPit) targetSpeed = Mathf.Min(targetSpeed, 21f);
                if (driverIndex > 0 && car.NitroAvailable && car.NitroUses < nitroBudget &&
                    now >= nextNitroOpportunity && !launching && !nearPit && !yielding && !contact && !sideBySide &&
                    !passLaneBlocked && !car.HasFinishedRace && now >= mistakeEnds &&
                    bend < (wet ? 4f : 6f) && alignment > .965f && speed > 20f &&
                    (leader < 0 || gap > Mathf.Max(35f, speed * 1.45f)))
                {
                    // Plan the actual boosted speed against the upcoming bend before spending charge.
                    float boosted = PlanSpeed(speed, maximumSpeed, point, tangent, car.BoostSpeedFactor);
                    BoostRequested = boosted > targetSpeed + (wet ? 3f : 1.5f) && boosted >= speed - .5f;
                    if (BoostRequested)
                    {
                        targetSpeed = boosted;
                        nextNitroOpportunity = now + (Attacking ? 14f : 19f);
                    }
                }
                if (passLaneBlocked) targetSpeed *= .85f;
                UpdateMistake(speed, bend, targetSpeed, sideBySide, car.HasFinishedRace || contact || nearPit || launching);
                if (now < mistakeEnds) targetSpeed *= .82f;
            }
        }
        if (contact)
        {
            if (heavyRecovery) targetSpeed = Mathf.Min(targetSpeed, Mathf.Lerp(3.5f, 7f, Mathf.Max(0f, alignment)));
            else targetSpeed *= contactLevel == ContactLevel.Brush ? .97f : contactLevel == ContactLevel.Impact ? .88f : .81f;
        }

        float cornerShift = !nearPit && Attacking
            ? -Mathf.Sign(signedBend) * Mathf.InverseLerp(12f, 43f, bend) * 1.1f
            : 0f;
        float laneTarget = passingDriver >= 0 ? passingLane - referenceLane : cornerShift;
        if (passLaneBlocked || heavyRecovery || (sideBySide && passingDriver < 0 && !returningToLine))
            laneTarget = laneShift;
        if (launching) laneTarget = launchLane - referenceLane;
        if (now < mistakeEnds && !nearPit && !sideBySide) laneTarget += recoveryShift;
        laneTarget = Mathf.Clamp(referenceLane + laneTarget, -LaneHalfWidth, LaneHalfWidth) - referenceLane;
        laneShift = Mathf.MoveTowards(laneShift, laneTarget,
            (nearPit ? 5f : passingDriver >= 0 ? 4f : 2.5f) * Time.fixedDeltaTime);

        float lookAhead = Mathf.Lerp(minimumLookAhead, maximumLookAhead, Mathf.Clamp01(speed / cruiseSpeed));
        float progress = Vector2.Dot(point - centerline[station], tangent);
        float distanceToTarget = Mathf.Max(0f, lookAhead + progress);
        int segment = station;
        for (int step = 0; step < centerline.Length - 1 && distanceToTarget > segmentLengths[segment]; step++)
        {
            distanceToTarget -= segmentLengths[segment];
            segment = Wrap(segment + 1);
        }
        Vector2 target = Vector2.Lerp(centerline[segment], centerline[Wrap(segment + 1)],
            distanceToTarget / segmentLengths[segment]);
        Vector2 ahead = Tangent(segment);
        target += new Vector2(ahead.y, -ahead.x) * laneShift;
        Vector2 direction = target - point;
        if (enteringPit) direction = new Vector2(pitAim.x, pitAim.z) - point;
        float angle = Vector3.SignedAngle(transform.forward, new Vector3(direction.x, 0f, direction.y), Vector3.up);
        steering = Mathf.Clamp(angle / 22f, -1f, 1f);
        if (sideBySide && bend > 18f)
        {
            float lane = Mathf.Abs(referenceLane + laneShift);
            if (lane > LaneHalfWidth * .66f) targetSpeed *= .92f;
        }

        float excess = speed - targetSpeed;
        brake = Mathf.InverseLerp(.65f, 6f, excess);
        if (brake == 0f)
        {
            float acceleration = wet ? .72f : StraightLine && bend < 9f && alignment > .96f ? 1f : .90f;
            float requestedSpeed = speed < targetSpeed ? Mathf.Lerp(speed, targetSpeed, acceleration) : targetSpeed;
            float driveLimit = maximumSpeed * (BoostRequested || car.IsBoosting ? car.BoostSpeedFactor : 1f);
            throttle = Mathf.Clamp01(requestedSpeed / Mathf.Max(driveLimit, .1f));
        }
    }

    private void CachePathGeometry()
    {
        segmentLengths = new float[centerline.Length];
        cornerLimits = new float[centerline.Length];
        for (int i = 0; i < centerline.Length; i++)
            segmentLengths[i] = Mathf.Max(.01f, Vector2.Distance(centerline[i], centerline[Wrap(i + 1)]));
        for (int i = 0; i < centerline.Length; i++)
        {
            float length = 0f;
            for (int sample = -4; sample < 4; sample++) length += segmentLengths[Wrap(i + sample)];
            float turn = Vector2.Angle(Tangent(i - 4), Tangent(i + 4)) * Mathf.Deg2Rad;
            // Calibrate the profile's tight-corner speed at a 22-metre reference radius.
            cornerLimits[i] = cornerSpeed * Mathf.Sqrt(length / (22f * Mathf.Max(.001f, turn)));
        }
    }

    private float PlanSpeed(float speed, float maximumSpeed, Vector2 point, Vector2 tangent, float speedFactor = 1f)
    {
        float limit = Mathf.Min(maximumSpeed, cruiseSpeed) * speedFactor;
        float cornerFactor = (wet ? .82f : 1f) * Mathf.Sqrt(car.ConditionGrip) *
            (car.EquippedPackage == CarController.PitPackage.GripWheels ? 1.07f : 1f);
        float deceleration = wet ? 15f : Attacking ? 22f : StraightLine ? 20f : 18f;
        float lookAhead = wet ? Mathf.Clamp(speed * 2.1f, 85f, 105f) :
            Mathf.Clamp(speed * (Attacking ? 1.4f : 1.65f), 60f, 80f);
        if (speedFactor > 1f) lookAhead += 15f;
        float offset = Mathf.Max(0f, Vector2.Dot(point - centerline[station], tangent));
        float distance = -offset;
        float target = Mathf.Min(limit, cornerLimits[station] * cornerFactor);
        for (int step = 1; step < centerline.Length; step++)
        {
            int segment = Wrap(station + step - 1);
            distance += segmentLengths[segment];
            if (distance > lookAhead) break;
            float safe = Mathf.Min(limit, cornerLimits[Wrap(segment + 1)] * cornerFactor);
            target = Mathf.Min(target, Mathf.Sqrt(safe * safe + 2f * deceleration * Mathf.Max(0f, distance)));
        }
        return target;
    }

    private void UpdateTraffic(Vector2 point, Vector2 tangent, Vector2 right, float lane, float commandedLane,
        float speed, float desiredSpeed, float bend, bool avoidPassing)
    {
        float now = Time.fixedTime;
        float defaultLane = Vector2.Dot(centerline[station] - raceLine[station], right);
        passLaneBlocked = false;
        if (passingDriver >= 0)
        {
            float gap = Vector2.Dot(Position(passingDriver) - point, tangent);
            float returnGap = ownHalfLength * 2f + halfLengths[passingDriver];
            bool alongside = Mathf.Abs(gap) < ownHalfLength + halfLengths[passingDriver];
            if ((!OnTrack(passingDriver) || gap < -returnGap || (!alongside && (avoidPassing || now >= passDeadline))) &&
                LaneClear(point, tangent, right, defaultLane - lane, speed))
            {
                passingDriver = -1;
                nextPass = now + 2f;
                returningToLine = true;
            }
            else
            {
                bool changingLanes = Mathf.Abs(passingLane - lane) > 1.1f;
                passLaneBlocked = changingLanes && !LaneClear(point, tangent, right, passingLane - lane, speed);
            }
            return;
        }
        if (returningToLine)
        {
            returningToLine = Mathf.Abs(defaultLane - commandedLane) > .3f;
            return;
        }
        if (avoidPassing || now < nextPass || bend > (Attacking ? 17f : StraightLine ? 8f : 11f)) return;

        int leader = FindLeader(point, tangent, right, speed, out float distance);
        if (leader < 0 || distance > Mathf.Max(Attacking ? 32f : StraightLine ? 29f : 25f, speed * ReactionTime)) return;
        float frontSpeed = ForwardSpeed(leader, tangent);
        float needed = Attacking ? 2.5f : StraightLine ? 3f : 4.2f;
        if (desiredSpeed - frontSpeed < needed || speed - frontSpeed < -.5f) return;

        float frontLane = lane + Vector2.Dot(Position(leader) - point, right);
        float firstSide = Mathf.Sign(-frontLane);
        if (Mathf.Abs(frontLane) < .1f) firstSide = Attacking ? -1f : 1f;
        for (int side = 0; side < 2; side++)
        {
            float candidate = frontLane + (side == 0 ? firstSide : -firstSide) * LaneSeparation;
            if (Mathf.Abs(candidate) > LaneHalfWidth || !LaneClear(point, tangent, right, candidate - lane, speed)) continue;
            passingDriver = leader;
            passingLane = candidate;
            passDeadline = now + 8f;
            return;
        }
        nextPass = now + .45f;
    }

    private int FindLeader(Vector2 point, Vector2 tangent, Vector2 right, float speed, out float gap)
    {
        gap = Mathf.Max(36f, speed * ReactionTime + ownHalfLength * 2f);
        int leader = -1;
        for (int i = 0; i < grid.Length; i++)
        {
            if (!OnTrack(i)) continue;
            Vector2 relative = Position(i) - point;
            float ahead = Vector2.Dot(relative, tangent);
            float lateral = Mathf.Abs(Vector2.Dot(relative, right));
            if (ahead <= 0f || ahead >= gap || lateral >= 4.6f) continue;
            gap = ahead;
            leader = i;
        }
        return leader;
    }

    private bool LaneClear(Vector2 point, Vector2 tangent, Vector2 right, float shift, float speed)
    {
        for (int i = 0; i < grid.Length; i++)
        {
            if (!OnTrack(i)) continue;
            Vector2 offset = Position(i) - point;
            float ahead = Vector2.Dot(offset, tangent);
            if (Mathf.Abs(Vector2.Dot(offset, right) - shift) >= 4.8f) continue;
            float projected = ahead + (ForwardSpeed(i, tangent) - speed) * ReactionTime;
            float clearance = ownHalfLength + halfLengths[i] + 3f;
            if (Mathf.Max(ahead, projected) > -clearance && Mathf.Min(ahead, projected) < clearance + 7f)
                return false;
        }
        return true;
    }

    private bool HasOverlap(Vector2 point, Vector2 tangent, Vector2 right)
    {
        for (int i = 0; i < grid.Length; i++)
        {
            if (!OnTrack(i)) continue;
            Vector2 offset = Position(i) - point;
            if (Mathf.Abs(Vector2.Dot(offset, tangent)) < ownHalfLength + halfLengths[i] &&
                Mathf.Abs(Vector2.Dot(offset, right)) < 7.5f) return true;
        }
        return false;
    }

    private bool TryYieldToPit(Vector2 point, Vector2 tangent, Vector2 right, float speed, out float mergeSpeed)
    {
        mergeSpeed = 0f;
        if (!pit || !pit.TryGetMergePoint(out var exit)) return false;
        Vector2 offset = new Vector2(exit.x, exit.z) - point;
        float gap = Vector2.Dot(offset, tangent);
        if (gap < 0f || gap > Mathf.Max(32f, speed * 1.45f) || Mathf.Abs(Vector2.Dot(offset, right)) > 6f) return false;
        // Slow toward the merge rather than applying the pit exit limit all at once.
        mergeSpeed = Mathf.Sqrt(100f + 2f * 15f * Mathf.Max(0f, gap - ownHalfLength * 2f));
        return true;
    }

    private void UpdateMistake(float speed, float bend, float targetSpeed, bool sideBySide, bool blocked)
    {
        if (blocked || passingDriver >= 0 || Time.fixedTime < nextMistake) return;
        float margin = wet || sideBySide ? 1.8f : 2.5f;
        if (bend < 20f || speed < targetSpeed + margin) return;
        nextMistake = Time.fixedTime + 7f;
        if (mistakes.NextDouble() >= (Attacking ? .36 : StraightLine ? .25 : .19)) return;
        mistakeEnds = Time.fixedTime + (Attacking ? .80f : .58f);
        recoveryShift = (mistakes.Next(2) == 0 ? -1f : 1f) * (Attacking ? 1.2f : .6f);
    }

    private bool InPitStraight(Vector2 point)
    {
        float x = point.x * trackAxes.x;
        float z = point.y * trackAxes.y;
        // Leave the main straight available while keeping the entry and exit merges clear.
        return z < -83f && ((x > -116f && x < -54f) || (x > 58f && x < 126f));
    }

    private bool OnTrack(int index) => grid[index] != transform && drivers[index] && !drivers[index].PitGuided;

    private Vector2 Position(int index) => new Vector2(bodies[index].position.x, bodies[index].position.z);
    private float ForwardSpeed(int index, Vector2 tangent)
    {
        Vector3 velocity = bodies[index].velocity;
        return Mathf.Max(0f, Vector2.Dot(new Vector2(velocity.x, velocity.z), tangent));
    }

    private void UpdateStation(Vector2 point)
    {
        float best = float.PositiveInfinity;
        int nearest = station;
        for (int offset = -4; offset <= 8; offset++)
        {
            int candidate = Wrap(station + offset);
            float distance = (centerline[candidate] - point).sqrMagnitude;
            if (distance >= best) continue;
            best = distance;
            nearest = candidate;
        }
        if (best > 625f)
        {
            for (int candidate = 0; candidate < centerline.Length; candidate++)
            {
                float distance = (centerline[candidate] - point).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                nearest = candidate;
            }
        }
        station = nearest;
    }

    private Vector2 Tangent(int index) => (centerline[Wrap(index + 1)] - centerline[Wrap(index - 1)]).normalized;
    private int Wrap(int index) => (index % centerline.Length + centerline.Length) % centerline.Length;
}
