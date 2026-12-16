using UnityEngine;

// Owns the tire forces for the PC player. The car controller still owns race state and inputs.
internal sealed class FourWheelDrive
{
    private const float FrontRoadCornerGain = .20f;
    private const float FullDryLaunchTorqueSpeed = 4.5f;
    private const float FullWetLaunchTorqueSpeed = 12f;
    private const float StoppedSpeed = .22f;
    private const float BrakeTapWindow = .28f;
    private const float GasTapWindow = .32f;
    private const float DriftInputBuffer = .18f;
    private const float SteeringReleaseWindow = .12f;
    private const float LiftOffWindow = .30f;
    private const float DriftTurnRadius = 16.5f;
    private const float MaxDriftAngle = 25f;
    private const float DriftEntryAngleRate = 55f;
    private const float DriftExitAngleRate = 65f;
    private const float MaxVisualSteer = 34f;
    private const float VisualSteerRate = 360f;
    private static readonly string[] WheelNames =
        { "Wheel_FrontLeft", "Wheel_FrontRight", "Wheel_RearLeft", "Wheel_RearRight" };

    private sealed class Tire
    {
        internal WheelCollider Collider;
        internal Transform Mesh;
        internal Vector3 VisualPivotOffset;
        internal Quaternion VisualOffset;
        internal bool Contact, Road;
        internal TrackSurface Ground;
        internal float Compression, Surface, Roll, VisualSteer;
        internal WheelHit Hit;
    }

    private readonly Rigidbody body;
    private readonly Tire[] tires = new Tire[4];
    private readonly float travel, antiRoll, wheelbase;
    private readonly float frontShare;
    private Vector3 roadNormal;
    private float contactGrip, drivenGrip, frontRoadGrip, rollingResistance, speedPenalty;
    private int driftDirection;
    private float driftAngle, brakeHeldTime, liftOffTime, steeringReleaseTime, driftEntryTime;
    private float driftSteeringBlend, appliedThrottle;
    private float gasReleasedTime = float.PositiveInfinity;
    private bool holding;
    internal float GroundClearance { get; }
    internal int GroundedWheels { get; private set; }
    internal int RoadWheels { get; private set; }
    internal float LooseContactFraction { get; private set; }
    internal bool OnRoad { get; private set; }
    internal bool Drifting => driftDirection != 0;
    internal float Slide => Mathf.Abs(driftAngle) / MaxDriftAngle;

    internal static FourWheelDrive Create(Rigidbody body, BoxCollider shell, float frontShare, float travelScale)
    {
        var visuals = new Transform[4];
        foreach (var node in body.GetComponentsInChildren<Transform>())
            for (int i = 0; i < visuals.Length; i++)
                if (node.name == WheelNames[i]) visuals[i] = node;

        var bounds = new Bounds[4];
        for (int i = 0; i < visuals.Length; i++)
        {
            if (visuals[i] && TryWheelBounds(body.transform, visuals[i], out bounds[i])) continue;
            Debug.LogWarning("Four-wheel drive disabled. Missing wheel mesh: " + WheelNames[i], body);
            return null;
        }
        if (bounds[1].center.x <= bounds[0].center.x || bounds[3].center.x <= bounds[2].center.x ||
            bounds[0].center.z <= bounds[2].center.z || bounds[1].center.z <= bounds[3].center.z)
        {
            Debug.LogWarning("Four-wheel drive disabled. Wheel positions do not match the chassis axes.", body);
            return null;
        }

        return new FourWheelDrive(body, shell, visuals, bounds, frontShare, travelScale);
    }

    private FourWheelDrive(Rigidbody body, BoxCollider shell, Transform[] visuals, Bounds[] bounds,
        float frontShare, float travelScale)
    {
        this.body = body;
        this.frontShare = Mathf.Clamp(frontShare, .1f, .9f);
        var root = body.transform;
        float radius = 0f, centerY = 0f, bottom = 0f;
        for (int i = 0; i < tires.Length; i++)
        {
            radius += bounds[i].extents.y * .25f;
            centerY += bounds[i].center.y * .25f;
            bottom += bounds[i].min.y * .25f;
        }

        GroundClearance = -bottom;
        wheelbase = (bounds[0].center.z + bounds[1].center.z - bounds[2].center.z - bounds[3].center.z) * .5f;
        // A longer stroke also softens the spring while keeping the same sag and damping ratios.
        travel = Mathf.Clamp(radius * .37f * travelScale, .15f, .38f);
        float spring = body.mass * 9.81f / (4f * travel * .30f);
        float damper = 2f * Mathf.Sqrt(spring * body.mass * .25f) * .83f;
        antiRoll = spring * travel * .85f;

        for (int i = 0; i < tires.Length; i++)
        {
            var mount = new GameObject(WheelNames[i] + "_Physics");
            mount.layer = root.gameObject.layer;
            mount.transform.SetParent(root, false);
            mount.transform.localPosition = bounds[i].center + Vector3.up * (travel * .50f);
            var wheel = mount.AddComponent<WheelCollider>();
            wheel.radius = bounds[i].extents.y;
            wheel.mass = body.mass * .022f;
            wheel.wheelDampingRate = .35f;
            wheel.suspensionDistance = travel;
            wheel.forceAppPointDistance = Mathf.Max(.05f, centerY - bottom - .12f);
            wheel.suspensionSpring = new JointSpring { spring = spring, damper = damper, targetPosition = .20f };
            // WheelColliders provide suspension. Drive supplies a separate, unified model for moving tire forces.
            wheel.forwardFriction = Curve(.28f, .65f, .76f, 0f);
            wheel.sidewaysFriction = Curve(.19f, .51f, .78f, 0f);
            tires[i] = new Tire
            {
                Collider = wheel, Mesh = visuals[i],
                VisualOffset = Quaternion.Inverse(root.rotation) * visuals[i].rotation,
                VisualPivotOffset = root.InverseTransformPoint(visuals[i].position) - bounds[i].center, Surface = 1f
            };
        }

        // Keep the bumper and body contacts, but give the wheels room to compress before the shell hits the road.
        if (shell)
        {
            float top = shell.center.y + shell.size.y * .5f;
            float hullBottom = Mathf.Min(top - .30f,
                Mathf.Max(shell.center.y - shell.size.y * .5f, bottom + radius * .58f));
            var size = shell.size;
            var center = shell.center;
            size.y = top - hullBottom;
            center.y = (top + hullBottom) * .5f;
            shell.size = size;
            shell.center = center;
        }
        body.centerOfMass = new Vector3(0f, centerY - radius * .18f, 0f);
        body.constraints &= ~(RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ);
        tires[0].Collider.ConfigureVehicleSubsteps(12f, 12, 3);
    }

    private static bool TryWheelBounds(Transform chassis, Transform mesh, out Bounds bounds)
    {
        bounds = default;
        bool found = false;
        foreach (var filter in mesh.GetComponentsInChildren<MeshFilter>(true))
        {
            if (!filter.sharedMesh) continue;
            Bounds b = filter.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                var corner = b.center + Vector3.Scale(b.extents,
                    new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                var local = chassis.InverseTransformPoint(filter.transform.TransformPoint(corner));
                if (!found) bounds = new Bounds(local, Vector3.zero);
                else bounds.Encapsulate(local);
                found = true;
            }
        }
        return found && bounds.extents.y > .08f;
    }

    private static WheelFrictionCurve Curve(float peakSlip, float slideSlip, float slideGrip, float stiffness) =>
        new WheelFrictionCurve
        {
            extremumSlip = peakSlip, extremumValue = 1,
            asymptoteSlip = slideSlip, asymptoteValue = slideGrip, stiffness = stiffness
        };

    internal void Sample()
    {
        GroundedWheels = 0;
        LooseContactFraction = 0f;
        contactGrip = drivenGrip = frontRoadGrip = 0f;
        float resistance = 0f, penalty = 0f;
        Vector3 normalSum = Vector3.zero;
        int onRoad = 0;
        for (int i = 0; i < tires.Length; i++)
        {
            var tire = tires[i];
            var wheel = tire.Collider;
            tire.Contact = wheel.GetGroundHit(out tire.Hit) && tire.Hit.collider &&
                tire.Hit.collider.attachedRigidbody == null && Vector3.Dot(tire.Hit.normal, Vector3.up) > .48f;
            tire.Road = false;
            tire.Ground = TrackSurface.Other;
            tire.Compression = 0f;
            if (tire.Contact)
            {
                GroundedWheels++;
                tire.Ground = TrackSurfaceInfo.AtWheelHit(tire.Hit);
                if (TrackSurfaceInfo.IsLoose(tire.Ground)) LooseContactFraction += .25f;
                tire.Road = TrackSurfaceInfo.IsRoad(tire.Ground);
                if (tire.Road) onRoad++;
                resistance += TrackSurfaceInfo.Resistance(tire.Ground) * .25f;
                penalty += TrackSurfaceInfo.SpeedPenalty(tire.Ground) * .25f;
                tire.Compression = Mathf.Clamp01(1f -
                    (-wheel.transform.InverseTransformPoint(tire.Hit.point).y - wheel.radius) / travel);
            }
            float grip = tire.Contact ? TrackSurfaceInfo.Grip(tire.Ground) : tire.Surface;
            tire.Surface = Mathf.MoveTowards(tire.Surface, grip, 4f * Time.fixedDeltaTime);
            if (!tire.Contact) continue;
            normalSum += tire.Hit.normal;
            contactGrip += tire.Surface * .25f;
            drivenGrip += tire.Surface * (i < 2 ? frontShare : 1f - frontShare) * .5f;
            if (i < 2 && tire.Road) frontRoadGrip += tire.Surface * .5f;
        }
        RoadWheels = onRoad;
        OnRoad = onRoad >= 2;
        rollingResistance = Mathf.MoveTowards(rollingResistance, resistance, 5f * Time.fixedDeltaTime);
        speedPenalty = Mathf.MoveTowards(speedPenalty, penalty, 4f * Time.fixedDeltaTime);
        roadNormal = GroundedWheels == 0 ? Vector3.up : Vector3.Slerp(Vector3.up, normalSum.normalized, .75f);
    }

    internal bool TryGetRearContact(int side, out WheelHit contact, out TrackSurface ground)
    {
        var tire = tires[side + 2];
        contact = tire.Hit;
        ground = tire.Ground;
        return tire.Contact;
    }

    internal bool TryGetKerbContact(out Vector3 point)
    {
        foreach (var tire in tires)
            if (tire.Contact && tire.Ground == TrackSurface.Kerb)
            {
                point = tire.Hit.point;
                return true;
            }
        point = default;
        return false;
    }

    internal bool UpdateDrift(bool brakeHeld, bool brakePressed, bool gasHeld, bool gasReleased,
        float throttle, float steering, float speed, bool enabled, float grip, float entrySpeed, float? inertiaAngle, float naturalAngle)
    {
        float dt = Time.fixedDeltaTime;
        int direction = steering >= 0f ? 1 : -1;
        float steeringAmount = Mathf.Abs(steering);
        float driftSpeed = entrySpeed * Mathf.Sqrt(Mathf.Max(.65f, grip));
        bool onPavement = enabled && OnRoad;
        bool atEntrySpeed = onPavement && speed >= driftSpeed;
        bool canEnter = atEntrySpeed && steeringAmount >= .30f;

        bool brakeTap = !brakeHeld && (brakePressed || (brakeHeldTime > 0f && brakeHeldTime <= BrakeTapWindow + .0001f));
        brakeHeldTime = brakeHeld ? brakeHeldTime + dt : 0f;
        bool braking = brakeHeld && (!canEnter || brakeHeldTime > BrakeTapWindow + .0001f);

        if (inertiaAngle.HasValue || !atEntrySpeed || brakeHeld) gasReleasedTime = float.PositiveInfinity;
        else if (gasReleased) gasReleasedTime = 0f;
        bool gasTap = gasHeld && gasReleasedTime <= GasTapWindow + .0001f;
        gasReleasedTime = gasHeld ? float.PositiveInfinity : gasReleasedTime + dt;

        if (inertiaAngle.HasValue || !atEntrySpeed || braking) driftEntryTime = 0f;
        else if (brakeTap || gasTap) driftEntryTime = DriftInputBuffer;
        else driftEntryTime = Mathf.Max(0f, driftEntryTime - dt);

        if (inertiaAngle.HasValue)
        {
            driftDirection = 0;
            liftOffTime = steeringReleaseTime = 0f;
        }
        else if (canEnter && driftEntryTime > 0f)
        {
            driftDirection = direction;
            liftOffTime = steeringReleaseTime = driftEntryTime = 0f;
        }
        else if (Drifting)
        {
            liftOffTime = throttle >= .18f ? 0f : liftOffTime + dt;
            steeringReleaseTime = driftDirection * steering >= .18f ? 0f : steeringReleaseTime + dt;
            if (!onPavement || braking || steeringReleaseTime >= SteeringReleaseWindow - .0001f ||
                speed < driftSpeed * .58f || liftOffTime >= LiftOffWindow)
                driftDirection = 0;
        }

        float driftSteering = Mathf.Clamp01(driftDirection * steering);
        float targetAngle = inertiaAngle ?? (driftSteering >= .18f
            ? driftDirection * Mathf.Lerp(14f, MaxDriftAngle, driftSteering) * Mathf.Lerp(.65f, 1f, throttle)
            : 0f);
        // Automatic high-speed slip changes the pose, without the tight radius
        // assist reserved for intentional brake and lift-off drifts.
        bool turningIntoDrift = targetAngle != 0f;
        if (!Drifting && !inertiaAngle.HasValue && onPavement && !brakeHeld) targetAngle = naturalAngle;
        float angleRate = turningIntoDrift ? DriftEntryAngleRate : DriftExitAngleRate;
        driftAngle = Mathf.MoveTowards(driftAngle, targetAngle, angleRate * dt);
        // The line tightens early while the chassis builds its sideslip progressively.
        float targetBlend = turningIntoDrift ? (inertiaAngle.HasValue ? .65f : 1f) : 0f;
        driftSteeringBlend = Mathf.MoveTowards(driftSteeringBlend, targetBlend,
            dt * (turningIntoDrift ? 7f : 5f));

        return braking;
    }

    internal float SpeedFactor(Vector3 forward) => (1f - speedPenalty) *
        (OnRoad ? TrackSurfaceInfo.GradeSpeedFactor(roadNormal, forward) : 1f);

    internal void Drive(float requestedDrive, float steering, bool braking, float speedLimit,
        float reverseLimit, float acceleration, float brakes, float coast, float tireGrip, float conditionGrip,
        float surfaceGrip, float cornerGrip, bool impacted, float impactRecovery, bool keyboardCoastTurn, bool frontGripEnabled)
    {
        if (GroundedWheels == 0) return;
        float dt = Time.fixedDeltaTime;
        Vector3 forward = Vector3.ProjectOnPlane(body.rotation * Vector3.forward, roadNormal).normalized;
        Vector3 velocity = Vector3.ProjectOnPlane(body.velocity, roadNormal);
        float speed = velocity.magnitude;
        bool rolling = speed > StoppedSpeed;
        bool reversing = rolling ? Vector3.Dot(forward, velocity) < -StoppedSpeed : requestedDrive < 0f;
        float direction = reversing ? -1f : 1f;
        Vector3 pathHeading = rolling ? velocity / speed : forward * direction;
        bool changingDirection = rolling && requestedDrive * direction < -.01f;

        float grip = Mathf.Clamp(tireGrip, .7f, 1.45f) * conditionGrip * surfaceGrip;
        float longitudinalGrip = 30f * grip * contactGrip;
        float motorGrip = 30f * grip * drivenGrip;
        float forwardThrottle = !braking && brakeHeldTime <= 0f ? Mathf.Clamp01(requestedDrive) : 0f;
        bool settlingDrift = Drifting || Mathf.Abs(driftAngle) > .5f;
        appliedThrottle = settlingDrift && forwardThrottle > appliedThrottle
            ? Mathf.MoveTowards(Mathf.Max(appliedThrottle, forwardThrottle * .40f), forwardThrottle, dt * 3.5f)
            : forwardThrottle;
        float alongPath;
        if (braking || changingDirection)
            alongPath = -Mathf.Min(brakes, longitudinalGrip);
        else if (brakeHeldTime > 0f && requestedDrive >= 0f)
            alongPath = -Mathf.Min(brakes * .10f, longitudinalGrip);
        else if (Mathf.Abs(requestedDrive) <= .01f)
            alongPath = -speed * coast * Mathf.Lerp(1f, .28f, Slide);
        else
        {
            float limit = reversing ? reverseLimit : speedLimit * SpeedFactor(forward);
            float throttle = reversing ? Mathf.Abs(requestedDrive) : appliedThrottle;
            float power = acceleration * throttle * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 7f, limit - speed));
            if (!reversing)
            {
                float wet = Mathf.InverseLerp(1f, .8f, surfaceGrip);
                float fullTorqueSpeed = Mathf.Lerp(FullDryLaunchTorqueSpeed, FullWetLaunchTorqueSpeed, wet);
                float launchBlend = Mathf.SmoothStep(0f, 1f, speed / fullTorqueSpeed);
                power *= Mathf.Lerp(Mathf.Lerp(.83f, .78f, wet), 1f, launchBlend);
            }
            power *= Mathf.Lerp(1f, .34f, impactRecovery);
            alongPath = Mathf.Min(power, motorGrip) - Mathf.Max(0f, speed - limit) * .55f;
        }
        alongPath = Mathf.Max(alongPath - speed * rollingResistance, -speed / dt);
        SetWheelHold(braking && speed < StoppedSpeed);

        float steeringAngle = steering * Mathf.Lerp(32f, 15.5f, Mathf.InverseLerp(7f, 45f, speed));
        float curvature = Mathf.Tan(steeringAngle * Mathf.Deg2Rad) / Mathf.Max(1f, wheelbase);
        // Motoring and braking still share tire grip with the turn. Passive lift-off drag is
        // not a full brake application, so it must not use up that same grip budget.
        float gripDemand = Mathf.Abs(alongPath);
        if (keyboardCoastTurn && !braking && !changingDirection && !impacted)
        {
            float highSpeed = Mathf.InverseLerp(33f, 51f, speed);
            float wet = Mathf.InverseLerp(1f, .8f, surfaceGrip);
            float dragShare = Mathf.Lerp(.34f, .58f, highSpeed) + .12f * wet;
            float response = Mathf.InverseLerp(4f, 14f, speed) * Mathf.InverseLerp(.08f, .70f, Mathf.Abs(steering));
            gripDemand *= Mathf.Lerp(1f, dragShare, response);
        }
        float longitudinalLoad = Mathf.Clamp01(gripDemand / Mathf.Max(.01f, longitudinalGrip));
        float slipAngle = Mathf.Abs(driftAngle);
        float deepSlip = Mathf.InverseLerp(16f, MaxDriftAngle, slipAngle);
        float lateralGrip = 27f * grip * contactGrip * Mathf.Lerp(1f, cornerGrip, contactGrip) *
            Mathf.Sqrt(1f - .8f * longitudinalLoad * longitudinalLoad);
        if (frontGripEnabled && !settlingDrift && driftSteeringBlend <= .001f && RoadWheels >= 3 && !impacted &&
            !braking && brakeHeldTime <= 0f && !changingDirection && !reversing)
        {
            // Let the grounded front axle carry more of a normal turn; don't add grip to a
            // powerslide or a collision recovery. Taper the gain at high speeds and in the wet.
            float rollingGrip = Mathf.InverseLerp(6f, 19f, speed) *
                Mathf.Lerp(1f, .72f, Mathf.InverseLerp(40f, 55f, speed));
            float steeringLoad = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.15f, .72f, Mathf.Abs(steering)));
            float wetScale = Mathf.Lerp(.66f, 1f, Mathf.InverseLerp(.8f, 1f, surfaceGrip));
            lateralGrip *= 1f + FrontRoadCornerGain * frontRoadGrip * rollingGrip * steeringLoad * wetScale;
        }
        if (OnRoad) lateralGrip *= TrackSurfaceInfo.BankGripFactor(roadNormal, body.rotation * Vector3.right, steering);
        lateralGrip *= Mathf.Lerp(1f, .58f, impactRecovery);

        // Deliberate powerslides get a tighter steering radius on pavement at racing speed.
        float driftBlend = OnRoad && !impacted ? driftSteeringBlend : 0f;
        float driftCurvature = Mathf.Sign(steering) * Mathf.Max(Mathf.Abs(curvature), Mathf.Abs(steering) / DriftTurnRadius);
        float driftGrip = speed * speed / DriftTurnRadius * Mathf.Clamp01(grip * contactGrip);
        float turnLimit = Mathf.Lerp(lateralGrip, Mathf.Max(lateralGrip, driftGrip), driftBlend);
        float lateralDemand = speed * speed * direction * Mathf.Lerp(curvature, driftCurvature, driftBlend);
        float lateral = Mathf.Clamp(lateralDemand, -turnLimit, turnLimit);
        float yawRate = rolling ? lateral / speed * Mathf.Lerp(1f, .36f, impactRecovery) : 0f;

        // Turn the travel vector independently of its length. A drift changes heading without braking the car.
        Vector3 nextPath = Quaternion.AngleAxis(yawRate * dt * Mathf.Rad2Deg, roadNormal) * pathHeading;
        Vector3 nextVelocity = nextPath * (speed + alongPath * dt);
        // Integrate the planar tire step before PhysX solves suspension and collisions.
        if (nextVelocity != velocity) body.velocity += nextVelocity - velocity;
        float driftPose = Mathf.Max(driftBlend, Mathf.InverseLerp(2f, 9f, slipAngle));
        for (int i = 0; i < tires.Length; i++)
        {
            var tire = tires[i];
            var wheel = tire.Collider;
            wheel.steerAngle = i < 2 ? steeringAngle - driftAngle * Mathf.Lerp(.50f, .90f, deepSlip) : 0f;
            UpdateTireVisualMotion(tire, i < 2, direction, driftPose, dt);
        }

        Vector3 desiredHeading = Quaternion.AngleAxis(driftAngle, roadNormal) * nextPath * direction;
        float headingError = Vector3.SignedAngle(forward, desiredHeading, roadNormal) * Mathf.Deg2Rad;
        float currentYaw = Vector3.Dot(body.angularVelocity, roadNormal);
        float driftYawBlend = Mathf.Max(driftBlend, Mathf.InverseLerp(0f, 15f, slipAngle));
        float headingResponse = Mathf.Lerp(11f, 9.5f, driftYawBlend);
        float yawResponse = Mathf.Lerp(16f, 14f, driftYawBlend);
        float yawLimit = Mathf.Lerp(56f, 42f, driftYawBlend);
        float targetYaw = yawRate + headingResponse * headingError;
        if (impactRecovery > 0f)
        {
            // Let contact-induced yaw play out before the tyres steer the chassis
            // back into line. Damping keeps the spin recoverable as grip returns.
            targetYaw = Mathf.Lerp(targetYaw, currentYaw * .70f + yawRate, impactRecovery);
            yawResponse = Mathf.Lerp(yawResponse, 5f, impactRecovery);
            yawLimit = Mathf.Lerp(yawLimit, 16f, impactRecovery);
        }
        float yawAcceleration = Mathf.Clamp((targetYaw - currentYaw) * yawResponse, -yawLimit, yawLimit);
        body.AddTorque(roadNormal * (yawAcceleration * Mathf.Clamp01(grip * contactGrip)), ForceMode.Acceleration);

        body.AddForce(-Vector3.up * Mathf.Min(7f, speed * speed * .003f), ForceMode.Acceleration);
        StabilizeAxle(0, 1);
        StabilizeAxle(2, 3);
    }

    private void UpdateTireVisualMotion(Tire tire, bool front, float direction, float driftPose, float dt)
    {
        // Suspension and the handling solver still own the collider. These angles only move the mesh.
        var wheel = tire.Collider;
        float steer = wheel.steerAngle;
        if (!tire.Contact)
        {
            tire.VisualSteer = Mathf.MoveTowards(tire.VisualSteer, steer, VisualSteerRate * dt);
            return;
        }

        Vector3 normal = tire.Hit.normal;
        Vector3 up = body.rotation * Vector3.up;
        Vector3 ahead = body.rotation * Vector3.forward;
        Vector3 localMotion = Vector3.ProjectOnPlane(body.GetPointVelocity(tire.Hit.point), normal);
        if (front && localMotion.sqrMagnitude > .25f)
        {
            // Use each tire's own direction of travel, including the body's rotation.
            // Reverse the motion vector when backing up so the mesh can't turn 180 degrees.
            Vector3 tangent = Vector3.ProjectOnPlane(localMotion * direction, up);
            float trackAngle = Vector3.SignedAngle(ahead, tangent, up);
            float followMotion = Mathf.InverseLerp(.5f, 4f, localMotion.magnitude) * (1f - driftPose);
            steer = Mathf.Lerp(steer, Mathf.Clamp(trackAngle, -MaxVisualSteer, MaxVisualSteer), followMotion);
        }
        tire.VisualSteer = Mathf.MoveTowards(tire.VisualSteer, steer, VisualSteerRate * dt);
        Vector3 heading = Quaternion.AngleAxis(tire.VisualSteer, up) * ahead;
        heading = Vector3.ProjectOnPlane(heading, normal).normalized;
        float rollingSpeed = Vector3.Dot(localMotion, heading);
        tire.Roll = Mathf.Repeat(tire.Roll + rollingSpeed * dt * Mathf.Rad2Deg / wheel.radius, 360f);
    }

    private void SetWheelHold(bool hold)
    {
        if (holding == hold) return;
        holding = hold;
        foreach (var tire in tires)
        {
            tire.Collider.brakeTorque = hold ? 18000f : 0f;
            tire.Collider.forwardFriction = Curve(.28f, .65f, .76f, hold ? 1.5f : 0f);
            tire.Collider.sidewaysFriction = Curve(.19f, .51f, .78f, hold ? 1.5f : 0f);
        }
    }

    private void StabilizeAxle(int leftIndex, int rightIndex)
    {
        var left = tires[leftIndex];
        var right = tires[rightIndex];
        float force = (left.Compression - right.Compression) * antiRoll;
        if (left.Contact) body.AddForceAtPosition(body.transform.up * force, left.Collider.transform.position);
        if (right.Contact) body.AddForceAtPosition(-body.transform.up * force, right.Collider.transform.position);
    }

    internal void Idle(bool hold, bool resetInputs = true)
    {
        driftDirection = 0;
        driftAngle = liftOffTime = steeringReleaseTime = driftEntryTime = 0f;
        driftSteeringBlend = appliedThrottle = 0f;
        if (resetInputs)
        {
            brakeHeldTime = 0f;
            gasReleasedTime = float.PositiveInfinity;
        }
        SetWheelHold(hold);
        foreach (var tire in tires)
        {
            tire.Collider.steerAngle = 0f;
            tire.VisualSteer = 0f;
        }
    }

    internal void UpdateVisuals()
    {
        foreach (var tire in tires)
        {
            if (!tire.Mesh) continue;
            tire.Collider.GetWorldPose(out var position, out _);
            Quaternion rotation = tire.Collider.transform.rotation * Quaternion.Euler(0f, tire.VisualSteer, 0f) *
                Quaternion.Euler(tire.Roll, 0f, 0f);
            tire.Mesh.SetPositionAndRotation(position + rotation * tire.VisualPivotOffset, rotation * tire.VisualOffset);
        }
    }

    internal string DebugWheels()
    {
        string result = "";
        for (int i = 0; i < tires.Length; i++)
        {
            var tire = tires[i];
            result += $"\n{WheelNames[i]}  " +
                (tire.Contact ? $"Slip {tire.Hit.forwardSlip:0.00}/{tire.Hit.sidewaysSlip:0.00}" : "Air");
        }
        return result;
    }
}

