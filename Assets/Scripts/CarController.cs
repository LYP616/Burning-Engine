using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody))]
public class CarController : MonoBehaviour
{
    [Header("Speed (m/s)")]
    [SerializeField] private float maxForwardSpeed = 25f;
    [SerializeField] private float maxReverseSpeed = 8f;
    [SerializeField] private float acceleration = 18f;
    [SerializeField] private float braking = 30f;
    [SerializeField] private float coastingDeceleration = 8f;
    [SerializeField] private float handbrakeDeceleration = 45f;

    [Header("Handling")]
    [SerializeField] private float turnSpeed = 110f;
    [SerializeField] private float lateralGrip = 8f;
    [SerializeField, Min(.01f)] private float pavedCoastDamping = .86f;
    private const float NaturalDriftRatio = .70f;
    [SerializeField, Min(0f)] private float naturalDriftHold = .12f;

    [Header("PC four-wheel drive")]
    [SerializeField] private bool useFourWheelDrive;
    [SerializeField, Range(.1f, .9f)] private float frontDriveShare = .45f;
    [SerializeField, Min(1f)] private float fourWheelAcceleration = 19f;
    [SerializeField, Range(.75f, 1.6f)] private float fourWheelCornerGrip = 1.25f;
    [SerializeField, Range(.55f, 1.15f)] private float fourWheelKeyboardSteeringSensitivity = .90f;
    [SerializeField, Min(0f)] private float fourWheelDriftSpeed = 11f;
    [SerializeField, Range(.8f, 1.3f)] private float fourWheelSuspensionTravelScale = 1.12f;
    private FourWheelDrive fourWheelDrive;

    [Header("Race model")]
    [SerializeField] private GameObject formulaModel;

    public const float NitroCooldown = 3f;
    private const float NitroDuration = 2f;
    [Header("Nitro")]
    [SerializeField, Min(1f)] private float nitroThrustMultiplier = 1.5f;

    [Header("Debug")]
    [SerializeField] private bool showDebugOverlay;

    [Header("Ground Detection")]
    [SerializeField] private LayerMask groundLayers = ~0;
    [SerializeField] private float groundCheckDistance = 1.25f;
    [SerializeField, Range(0f, 89f)] private float maxGroundSlope = 50f;

    [Header("Recovery")]
    [SerializeField] private bool resetToStartingPose;
    [SerializeField] private Vector2 trackHalfExtents = new Vector2(44f, 35f);

    private Rigidbody carRigidbody;
    private CircuitAutopilot autopilot;
    private Vector3 startingPosition;
    private Quaternion startingRotation;
    private readonly RaycastHit[] groundHits = new RaycastHit[16];
    private float throttleInput;
    private bool keyboardThrottle;
    private float steeringInput;
    private bool keyboardSteeringHeld;
    private bool keyboardSteeringActive;
    private bool handbrakeInput;
    private bool brakePressedSincePhysics;
    private bool gasPedalHeld, gasReleasedSincePhysics;
    private const float BrakeDriftMinSpeed = 3f;
    private const float BrakeDriftMinSteering = .2f;
    private const float ReverseStopSpeed = .22f;
    private const float ReverseEngageDelay = .10f;
    private bool reverseInput, reverseEngaged, movingBackward;
    private float reverseStopTime;
    private bool boostInput;
    private bool nitroPressed;
    private int nitroCount = RacingSeries.NitroCapacity;
    private float boostUntil, nitroReady;
    public int NitroCount => nitroCount;
    public int NitroUses { get; private set; }
    public float NitroCooldownLeft => Mathf.Max(0f, nitroReady - Time.fixedTime);
    public bool NitroAvailable => nitroCount > 0 && NitroCooldownLeft <= 0f && !boosting &&
        CanDrive && !PitGuided && !finishedRace;
    private bool boosting;
    private NitroEffects nitroEffects;
    private TireSmokeEffects tireSmoke;
    private RaceContactEffects contactEffects;
    private BoxCollider chassisCollider;
    private PhysicMaterial originalContact, coastContact;
    private bool pavedGround, usingCoastContact;
    private TrackSurface groundSurface;
    private Vector3 groundPoint, groundNormal;
    private Vector3 velocityBeforeContact;
    private float scrapeReady, kerbReady, impactReady;
    private RaceBodyDamage bodyDamage;
    private float fuel = 1f;
    private float stuckSeconds;
    private float displayedSpeed;
    [Header("Upgrade slots")]
    [SerializeField] private CarUpgradePart upgradeSlot1;
    [SerializeField] private CarUpgradePart upgradeSlot2;
    [SerializeField] private CarUpgradePart upgradeSlot3;

    private CarBuildStats build;
    private RaceCondition condition;
    public float BodyCondition => condition?.Body ?? 1f;
    public float TyreCondition => condition?.Tyres ?? 1f;
    public MaintenanceAlert ConditionAlerts => condition?.Alerts ?? MaintenanceAlert.None;

    internal void EnableRaceCondition(float lapLength, float gridTopSpeed)
    {
        condition = new RaceCondition(lapLength);
        if (autopilot) maxForwardSpeed = gridTopSpeed;
        else nitroCount = RacingSeries.NitroStock;
    }

    internal void ServiceRaceCondition(MaintenanceAlert services)
    {
        condition?.Service(services);
        if ((services & MaintenanceAlert.Damage) != 0) bodyDamage?.Repair();
    }

    internal float ConditionGrip => condition?.GripFactor ?? 1f;
    private float TyreGrip => build.Grip * ConditionGrip;
    private bool CanDamageCondition => CanDrive && !PitGuided && !finishedRace;
    private RacingSeries.Chassis frame;
    private float carLength, followTime, coilReady, driftTime, generatorReady, exitBoostUntil;
    public float ServiceDuration(float seconds) => build.Service(seconds);
    public float BoostSpeedFactor => 1f + build.BoostBonus;
    private Transform[] opponents;

    private float surfaceGrip = 1f;
    private readonly CornerExitAssist cornerExit = new CornerExitAssist();
    private readonly InertiaDrift inertiaDrift = new InertiaDrift();
    private float cornerAssistUntil, cornerContactUntil;
    public void SetRaceSurface(float grip) => surfaceGrip = grip;
    public void ConfigureGrid(Transform[] grid) => opponents = grid;
    internal void BindContactEffects(RaceContactEffects effects) => contactEffects = effects;
    public void ConfigureCornerGuide(Vector2[] alignment) => cornerExit.Configure(alignment);

    private bool Drafting()
    {
        if (opponents == null || displayedSpeed < 1f) return false;
        foreach (Transform rival in opponents)
        {
            if (!rival || rival == transform || Vector3.Dot(rival.forward, transform.forward) < .85f) continue;
            Vector3 gap = transform.InverseTransformPoint(rival.position);
            if (gap.z >= carLength && gap.z <= 3f * carLength && Mathf.Abs(gap.x) < 3.5f && Mathf.Abs(gap.y) < 2.5f) return true;
        }
        return false;
    }

    public float Grip => lateralGrip * TyreGrip;
    public float DriveAcceleration => (fourWheelDrive != null ? fourWheelAcceleration : acceleration) * build.Acceleration * (condition?.AccelerationFactor ?? 1f);
    public float IncomingImpulse => build.Impulse;
    public enum PitPackage { None, GripWheels, SprintBattery, ArmoredShell }
    public PitPackage EquippedPackage { get; private set; }
    public void FitPackage(PitPackage package)
    {
        EquippedPackage = package;
        build = CarBuildStats.Calculate(frame, package, upgradeSlot1, upgradeSlot2, upgradeSlot3);
    }
    public void PreviewPackage(PitPackage package, out CarBuildStats current, out CarBuildStats preview)
    {
        current = build;
        preview = CarBuildStats.Calculate(frame, package, upgradeSlot1, upgradeSlot2, upgradeSlot3);
    }
    public bool PitGuided { get; set; }
    public void ShowPitSpeed(float metresPerSecond) => displayedSpeed = metresPerSecond * 3.6f;
    public float PitGroundClearance => fourWheelDrive != null ? fourWheelDrive.GroundClearance :
        carRigidbody.position.y - chassisCollider.bounds.min.y;
    internal float HealthySpeed => maxForwardSpeed * build.Speed;
    public float RacingSpeed => HealthySpeed * (condition?.SpeedFactor ?? 1f);
    public float PlayerForwardSpeedLimit => RacingSpeed;
    public bool UsesPitStrategy { get; set; }

    public bool IsGrounded { get; private set; }
    public bool CanDrive { get; set; } = true;
    private bool finishedRace;
    public bool HasFinishedRace => finishedRace;
    public int ResetCount { get; private set; }
    public bool IsBoosting => boosting;
    private bool pendingRecovery;
    public HoldResetInput ResetIcon { get; set; }
    public float NitroChargeNormalized => (float)nitroCount / RacingSeries.NitroCapacity;
    public float FuelNormalized => condition?.Fuel ?? fuel;
    public float SpeedKmh => displayedSpeed;
    public string GearLabel => displayedSpeed < 2f ? "N" : movingBackward ? "R" :
        Mathf.Clamp(Mathf.CeilToInt(displayedSpeed / 22f), 1, 5).ToString();
    public bool NeedsReset => transform.position.y < -2f ||
        IsOutsideTrack(transform.position) || stuckSeconds > 3f;

    private bool IsOutsideTrack(Vector3 position) =>
        Mathf.Abs(position.x) > trackHalfExtents.x || Mathf.Abs(position.z) > trackHalfExtents.y;

    private void Awake()
    {
        carRigidbody = GetComponent<Rigidbody>();
        autopilot = GetComponent<CircuitAutopilot>();
        if (!autopilot) automaticThrottle = PlayerPrefs.GetInt("Alder.AutoThrottle",0) != 0;
        if (!autopilot && RacingSeries.InRace)
        {
            frame = RacingSeries.Frame;
            upgradeSlot1 = RacingSeries.Slot(0);
            upgradeSlot2 = RacingSeries.Slot(1);
            upgradeSlot3 = RacingSeries.Slot(2);
            FitPackage(RacingSeries.InstalledPackage);
        }
        else FitPackage(PitPackage.None);
        carRigidbody.mass *= build.Mass;
        chassisCollider = GetComponent<BoxCollider>();
        if (!autopilot && formulaModel && LobbyVehicleSwitcher.UsesFormula)
            LobbyVehicleSwitcher.FitFormula(formulaModel, transform.Find("MyCar"), chassisCollider);
        if (chassisCollider) originalContact = chassisCollider.sharedMaterial;
        if (useFourWheelDrive && !autopilot && !TouchControls)
            fourWheelDrive = FourWheelDrive.Create(carRigidbody, chassisCollider, frontDriveShare, fourWheelSuspensionTravelScale);
        carLength = chassisCollider ? chassisCollider.size.z * Mathf.Abs(transform.lossyScale.z) : 4f;
        nitroEffects = gameObject.AddComponent<NitroEffects>();
        if (!autopilot) tireSmoke = gameObject.AddComponent<TireSmokeEffects>();
        startingPosition = carRigidbody.position;
        startingRotation = carRigidbody.rotation;
    }

    [Header("Player controls")]
    [SerializeField] private bool automaticThrottle;
    private const float ManualLaunchAccelerationFactor = 1.74f;
    private const float ManualRollingAccelerationFactor = 1.14f;
    private const float ManualLaunchFullSpeed = 25f;
    private const float ManualLaunchEndSpeed = 46f;
    private const float KeyboardBrakeFactor = 1.22f;
    private const float KeyboardSteerPressRate = 12f;
    private const float KeyboardSteerReleaseRate = 15f;
    private const float KeyboardCounterSteerRate = 18f;
    private const float KeyboardHighSpeedSteerFactor = .53f;
    [SerializeField] private bool touchStick;
    [SerializeField] private bool previewTouchControls;
    private Vector2 stickInput;
    private Vector3 stickRight = Vector3.right;
    private float resetHeld;
    private float steering;
    private float slide;
    private float naturalHold;
    private int naturalDirection;
    private bool naturalDrifting;
    private float impactUntil;
    private float lastSteer;
    private float exitUntil;
    private bool TouchControls => Application.isMobilePlatform || previewTouchControls;
    public bool AutoThrottleEnabled => automaticThrottle;
    public bool ShowDesktopControlHints => !TouchControls && !finishedRace && (!autopilot || !autopilot.isActiveAndEnabled);
    public bool UsesTapDrift => fourWheelDrive != null;

    private void Update()
    {
        if (finishedRace || (autopilot != null && autopilot.isActiveAndEnabled)) return;
        var keys = Keyboard.current;
        var pad = Gamepad.current;
        if (keys?.tKey.wasPressedThisFrame == true || pad?.startButton.wasPressedThisFrame == true)
            automaticThrottle = !automaticThrottle;

        keyboardThrottle = keys?.wKey.isPressed == true;
        float manualThrottle = keyboardThrottle ? 1f : pad?.rightTrigger.ReadValue() ?? 0f;
        bool gasPressed = manualThrottle >= .18f;
        gasReleasedSincePhysics |= (gasPedalHeld && !gasPressed) ||
            (keyboardThrottle && keys?.wKey.wasReleasedThisFrame == true);
        gasPedalHeld = gasPressed;
        throttleInput = TouchControls || automaticThrottle ? 1f : manualThrottle;
        steeringInput = pad?.leftStick.x.ReadValue() ?? 0f;
        bool left = keys?.aKey.isPressed == true;
        bool right = keys?.dKey.isPressed == true;
        keyboardSteeringHeld = left || right;
        if (keyboardSteeringHeld) steeringInput = (right ? 1f : 0f) - (left ? 1f : 0f);
        reverseInput = keys?.sKey.isPressed == true;
        bool brakeHeld = reverseInput || pad?.buttonSouth.isPressed == true;
        brakePressedSincePhysics |= (brakeHeld && !handbrakeInput) ||
            keys?.sKey.wasPressedThisFrame == true || pad?.buttonSouth.wasPressedThisFrame == true;
        handbrakeInput = brakeHeld;
        bool boostHeld = keys?.spaceKey.isPressed == true || pad?.buttonWest.isPressed == true;
        bool pressed = keys?.spaceKey.wasPressedThisFrame == true || pad?.buttonWest.wasPressedThisFrame == true;
        bool reset = keys?.rKey.isPressed == true || pad?.buttonNorth.isPressed == true ||
            (ResetIcon != null && ResetIcon.Held);
        stickInput = Vector2.zero;
        if (TouchControls && Touchscreen.current != null)
        {
            foreach (var touch in Touchscreen.current.touches)
            {
                if (!touch.press.isPressed) continue;
                Vector2 origin = touch.startPosition.ReadValue();
                origin.y = Screen.height - origin.y;
                if (StickRect().Contains(origin))
                {
                    if (touchStick)
                    {
                        if (touch.press.wasPressedThisFrame)
                        {
                            Camera view = Camera.main;
                            stickRight = view ? Vector3.ProjectOnPlane(view.transform.right, Vector3.up).normalized : Vector3.right;
                        }
                        Rect stick = StickRect();
                        Vector2 position = touch.position.ReadValue();
                        Vector2 offset = new Vector2(position.x - stick.center.x, position.y - (Screen.height - stick.center.y));
                        stickInput = Vector2.ClampMagnitude(offset / (stick.height * .5f), 1f);
                        steeringInput = SteerToDirection(stickInput);
                    }
                    else steeringInput = PadRect(0).Contains(origin) ? -1f : 1f;
                }
                handbrakeInput |= PadRect(2).Contains(origin);
                if (PadRect(3).Contains(origin))
                {
                    boostHeld = true;
                    pressed |= touch.press.wasPressedThisFrame;
                }
                reset |= !ResetIcon && PadRect(4).Contains(origin);
            }
        }
        if (pressed || (boostHeld && !boostInput)) RequestNitro();
        boostInput = boostHeld;
        if (reset && CanDrive && !PitGuided)
        {
            float previous = resetHeld;
            resetHeld += Time.deltaTime;
            if (previous < .75f && resetHeld >= .75f) ResetCar();
        }
        else resetHeld = 0f;
    }

    internal void RequestNitro()
    {
        if (NitroAvailable && Time.timeScale > 0f) nitroPressed = true;
    }

    private Rect StickRect()
    {
        Rect stick = PadRect(0);
        stick.width *= 2;
        return stick;
    }

    private float SteerToDirection(Vector2 direction)
    {
        if (direction.sqrMagnitude < .0225f) return 0f;
        Vector3 up = Vector3.Cross(stickRight, Vector3.up);
        Vector3 target = stickRight * direction.x + up * direction.y;
        float angle = Vector3.SignedAngle(transform.forward, target, Vector3.up);
        return Mathf.Clamp(angle / 45f, -1f, 1f);
    }

    private Rect PadRect(int index)
    {
        Rect safe = Screen.safeArea;
        float unit = Mathf.Min(safe.width / 8f, safe.height / 5f);
        float bottom = Screen.height - safe.yMin - unit * 1.2f;
        float x = index < 2 ? safe.xMin + (.2f + index) * unit :
            safe.xMax - (index == 2 ? 2.2f : 1.2f) * unit;
        return new Rect(x, bottom - (index == 4 ? unit * 1.1f : 0f), unit, unit);
    }

    private void FixedUpdate()
    {
        bool requested = nitroPressed;
        nitroPressed = false;
        if (boosting && Time.fixedTime >= boostUntil) SetBoost(false);
        if (PitGuided)
        {
            fourWheelDrive?.Idle(false);
            UseCoastContact(false);
            ResetReverse();
            movingBackward = false;
            followTime = driftTime = exitBoostUntil = 0f;
            ClearSlide();
            SetBoost(false);
            return;
        }
        Vector3 verticalVelocity = Vector3.Project(carRigidbody.velocity, Vector3.up);
        velocityBeforeContact = carRigidbody.velocity;
        Vector3 flatVelocity = carRigidbody.velocity - verticalVelocity;
        Vector3 planarForward = fourWheelDrive != null
            ? Vector3.ProjectOnPlane(carRigidbody.rotation * Vector3.forward, Vector3.up).normalized
            : transform.forward;
        float forwardSpeed = Vector3.Dot(flatVelocity, planarForward);
        movingBackward = forwardSpeed < -ReverseStopSpeed;
        displayedSpeed = flatVelocity.magnitude * 3.6f;
        if (fourWheelDrive != null)
        {
            fourWheelDrive.Sample();
            IsGrounded = fourWheelDrive.GroundedWheels > 0;
            pavedGround = fourWheelDrive.OnRoad;
        }
        else IsGrounded = CheckGrounded();
        if (!CanDrive)
        {
            UseCoastContact(false);
            ResetReverse();
            ClearSlide();
            SetBoost(false);
            if (fourWheelDrive != null)
            {
                fourWheelDrive.Idle(true);
                displayedSpeed = 0f;
                return;
            }
            // Keep gravity active while preventing a rolling start.
            carRigidbody.velocity = verticalVelocity;
            carRigidbody.angularVelocity = Vector3.zero;
            displayedSpeed = 0f;
            return;
        }
        bool automatic = autopilot != null && autopilot.isActiveAndEnabled;
        if (automatic && (NeedsReset || pendingRecovery))
        {
            ResetCar();
            return;
        }

        float automaticBrake = 0f;
        if (automatic)
        {
            int resetBefore = ResetCount;
            autopilot.GetInputs(flatVelocity.magnitude, RacingSpeed,
                out throttleInput, out steeringInput, out automaticBrake);
            if (pendingRecovery || ResetCount != resetBefore) return;
            handbrakeInput = false;
            requested = autopilot.BoostRequested;
        }

        float driveInput = throttleInput;
        float impactRecovery = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((impactUntil - Time.time) / .28f));
        bool desktopKeyboard = !automatic && !finishedRace && !TouchControls;
        float handlingSpeed = fourWheelDrive != null ? flatVelocity.magnitude : forwardSpeed;
        Vector3 planarRight = fourWheelDrive != null ? Vector3.Cross(Vector3.up, planarForward) : transform.right;
        float sidewaysSpeed = Vector3.Dot(flatVelocity, planarRight);
        float signedSlipAngle = Mathf.Atan2(sidewaysSpeed, Mathf.Max(1f, forwardSpeed)) * Mathf.Rad2Deg;
        bool inertiaEligible = fourWheelDrive != null && fourWheelDrive.RoadWheels >= 3 && !fourWheelDrive.Drifting &&
            UsesPitStrategy && desktopKeyboard && !automaticThrottle && surfaceGrip >= .95f && !handbrakeInput &&
            !boosting && !requested && !movingBackward && forwardSpeed > ReverseStopSpeed && Time.time >= impactUntil &&
            Time.fixedTime >= cornerContactUntil && (keyboardThrottle || driveInput <= .01f);
        int keyboardTurn = keyboardSteeringHeld && Mathf.Abs(steeringInput) > .5f ? (int)Mathf.Sign(steeringInput) : 0;
        inertiaDrift.Tick(inertiaEligible, keyboardThrottle, keyboardTurn, handlingSpeed,
            signedSlipAngle, Time.fixedTime, Time.fixedDeltaTime);
        float steeringLoad = Mathf.Min(Mathf.Abs(steeringInput), Mathf.Abs(steering));
        if (pavedGround && !automatic && !finishedRace && !handbrakeInput && driveInput >= 0f &&
            Time.time >= impactUntil && !inertiaDrift.Active)
            UpdateNaturalDrift(forwardSpeed, steeringLoad);
        else ResetNaturalDrift();
        float driftLoad = naturalDrifting ? Mathf.InverseLerp(.32f, .92f, steeringLoad) *
            Mathf.Lerp(1f, 1.55f, 1f - (condition?.GripFactor ?? 1f)) : 0f;
        bool handbraking = fourWheelDrive != null
            ? fourWheelDrive.UpdateDrift(handbrakeInput, brakePressedSincePhysics, gasPedalHeld, gasReleasedSincePhysics,
                driveInput, steeringInput, handlingSpeed,
                desktopKeyboard && forwardSpeed > ReverseStopSpeed && Time.time >= impactUntil,
                surfaceGrip * TyreGrip * fourWheelCornerGrip, fourWheelDriftSpeed,
                inertiaDrift.Active ? (float?)inertiaDrift.TargetAngle : null, 11f * driftLoad * Mathf.Sign(steering))
            : handbrakeInput;
        brakePressedSincePhysics = gasReleasedSincePhysics = false;
        if (!automatic && !finishedRace && reverseInput && handbraking)
        {
            // S overrides both W and auto throttle. Keep the brake applied until the car settles.
            if (forwardSpeed > ReverseStopSpeed) ResetReverse();
            if (!reverseEngaged)
            {
                reverseStopTime = IsGrounded && flatVelocity.sqrMagnitude <= ReverseStopSpeed * ReverseStopSpeed
                    ? reverseStopTime + Time.fixedDeltaTime : 0f;
                reverseEngaged = IsGrounded && (movingBackward || reverseStopTime >= ReverseEngageDelay);
            }
            driveInput = reverseEngaged ? -1f : 0f;
            handbraking = !reverseEngaged;
        }
        else ResetReverse();

        bool launchNitro = requested && NitroAvailable && driveInput >= 0f && !handbraking && !handbrakeInput &&
            !movingBackward && IsGrounded && automaticBrake <= .01f;
        if (launchNitro)
        {
            nitroCount--;
            NitroUses++;
            boostUntil = Time.fixedTime + NitroDuration * build.BoostDurationFactor;
            nitroReady = Time.fixedTime + NitroCooldown;
            if (!automatic && RacingSeries.InRace) RacingSeries.UpdateNitroStock(nitroCount, spent: true);
            SetBoost(true);
        }
        if (!automatic && boosting && !handbraking && !handbrakeInput && !movingBackward && driveInput >= 0f)
            driveInput = 1f;
        bool applyBoost = boosting && driveInput > 0f && !handbraking && !movingBackward;
        if (build.Coil)
        {
            followTime = IsGrounded && !movingBackward && Drafting() ? followTime + Time.fixedDeltaTime : 0f;
            if (followTime >= 2f && Time.fixedTime >= coilReady)
            {
                RefillNitro(1);
                coilReady = Time.fixedTime + 5f;
                followTime = 0f;
            }
        }
        if (!IsGrounded)
        {
            fourWheelDrive?.Idle(false, resetInputs: false);
            UseCoastContact(false);
            ResetNaturalDrift();
            CancelCornerExit();
            driftTime = 0f;
            UpdateSlide(0f);
            if (tireSmoke) tireSmoke.Interrupt();
            return;
        }


        if (condition == null && !finishedRace && Mathf.Abs(driveInput) > 0.01f)
            fuel = Mathf.Max(0f, fuel - Mathf.Abs(driveInput) * Time.fixedDeltaTime / 300f);

        if (contactEffects && !automatic && !finishedRace && flatVelocity.sqrMagnitude >= 25f &&
            Time.fixedTime >= kerbReady)
        {
            Vector3 point = groundPoint;
            bool onKerb = fourWheelDrive != null
                ? fourWheelDrive.TryGetKerbContact(out point) : groundSurface == TrackSurface.Kerb;
            if (onKerb)
            {
                contactEffects.PlayKerb(point, flatVelocity.magnitude);
                kerbReady = Time.fixedTime + .095f;
            }
        }

        stuckSeconds = Mathf.Abs(driveInput) > 0.6f && flatVelocity.magnitude < 0.5f
            ? stuckSeconds + Time.fixedDeltaTime : 0f;

        float forwardLimit = automatic ? RacingSpeed : PlayerForwardSpeedLimit;
        if (fourWheelDrive == null)
        {
            forwardLimit *= 1f - TrackSurfaceInfo.SpeedPenalty(groundSurface);
            if (TrackSurfaceInfo.IsRoad(groundSurface))
                forwardLimit *= TrackSurfaceInfo.GradeSpeedFactor(groundNormal, planarForward);
        }
        if (launchNitro)
        {
            // A single launch impulse, bounded by the current surface and damage limit.
            float limit = forwardLimit * BoostSpeedFactor;
            if (fourWheelDrive != null) limit *= fourWheelDrive.SpeedFactor(planarForward);
            float push = Mathf.Clamp(limit - flatVelocity.magnitude, 0f, RacingSpeed * .22f);
            carRigidbody.velocity += planarForward * push;
            forwardSpeed += push;
        }

        float targetSpeed = driveInput >= 0f
            ? driveInput * forwardLimit
            : driveInput * maxReverseSpeed;
        if (applyBoost) targetSpeed *= BoostSpeedFactor;

        bool brakingNow = Mathf.Abs(driveInput) > 0.01f
            && Mathf.Abs(forwardSpeed) > 0.01f
            && Mathf.Sign(driveInput) != Mathf.Sign(forwardSpeed);
        if (brakingNow) targetSpeed = 0f;
        float exitGain = Time.fixedTime < exitBoostUntil ? 1.15f : Time.fixedTime < cornerAssistUntil ? 1.07f : 1f;
        float speedChange = Mathf.Abs(driveInput) < 0.01f
            ? coastingDeceleration
            : brakingNow ? braking : DriveAcceleration * exitGain;
        if (desktopKeyboard && !automaticThrottle && keyboardThrottle &&
            driveInput > 0f && !handbraking && !applyBoost)
        {
            // W cancels reverse promptly and pulls harder out of corners without lifting the speed cap.
            if (brakingNow) speedChange *= KeyboardBrakeFactor;
            else if (forwardSpeed < targetSpeed)
            {
                float blend = Mathf.InverseLerp(ManualLaunchFullSpeed, ManualLaunchEndSpeed, forwardSpeed);
                speedChange *= Mathf.Lerp(ManualLaunchAccelerationFactor, ManualRollingAccelerationFactor, blend);
            }
        }
        if (applyBoost && !brakingNow) speedChange *= nitroThrustMultiplier;

        if (automaticBrake > 0f)
        {
            targetSpeed = 0f;
            speedChange = Mathf.Lerp(coastingDeceleration, braking, automaticBrake);
        }
        else if (handbraking)
        {
            targetSpeed = 0f;
            speedChange = handbrakeDeceleration * (Mathf.Abs(steeringInput) > BrakeDriftMinSteering ? .22f :
                desktopKeyboard && reverseInput ? KeyboardBrakeFactor : 1f);
        }
        bool rollingOnPavement = fourWheelDrive == null && desktopKeyboard && pavedGround && chassisCollider && forwardSpeed > .10f &&
            Mathf.Abs(driveInput) < .01f && !handbraking && !applyBoost && Time.time >= impactUntil;
        UseCoastContact(rollingOnPavement);
        if (rollingOnPavement)
        {
            // While rolling, let one controller set the slowing rate instead of adding contact friction again.
            float damping = pavedCoastDamping + .35f * Mathf.Max(0f, 1f - surfaceGrip);
            forwardSpeed *= Mathf.Exp(-damping * Time.fixedDeltaTime);
        }
        else if (fourWheelDrive == null)
        {
            forwardSpeed = Mathf.MoveTowards(forwardSpeed, targetSpeed, speedChange * Time.fixedDeltaTime);
            forwardSpeed *= 1f - Mathf.Clamp01(TrackSurfaceInfo.Resistance(groundSurface) * Time.fixedDeltaTime);
        }
        if (Mathf.Abs(forwardSpeed) < 0.05f) forwardSpeed = 0f;
        if (desktopKeyboard && keyboardSteeringHeld)
            keyboardSteeringActive = true;
        else if (!desktopKeyboard || Mathf.Abs(steeringInput) > .001f || steering == 0f)
            keyboardSteeringActive = false;
        bool normalFourWheelKeyboardTurn = fourWheelDrive != null && keyboardSteeringActive && !handbraking;
        bool keyboardCoastTurn = normalFourWheelKeyboardTurn && desktopKeyboard && !automaticThrottle &&
            keyboardTurn != 0 && Mathf.Abs(driveInput) <= .01f && !handbrakeInput && !boosting &&
            forwardSpeed > 4f && fourWheelDrive.RoadWheels >= 3 && !inertiaDrift.Active &&
            !fourWheelDrive.Drifting && fourWheelDrive.Slide < .06f &&
            Time.time >= impactUntil && Time.fixedTime >= cornerContactUntil;
        float steerRate = fourWheelDrive != null ? 8f : 5f;
        if (keyboardSteeringActive)
        {
            if (steeringInput == 0f) steerRate = KeyboardSteerReleaseRate;
            else if (steering * steeringInput < 0f) steerRate = KeyboardCounterSteerRate;
            else steerRate = normalFourWheelKeyboardTurn
                ? (keyboardCoastTurn ? 16f : 10f) * fourWheelKeyboardSteeringSensitivity : KeyboardSteerPressRate;
        }
        steering = Mathf.MoveTowards(steering, steeringInput, Time.fixedDeltaTime * steerRate * build.Steering * (condition?.SteeringFactor ?? 1f));
        bool deliberateDrift;
        if (fourWheelDrive != null)
        {
            deliberateDrift = fourWheelDrive.Drifting;
            slide = fourWheelDrive.Slide;
        }
        else
        {
            deliberateDrift = handbraking && Mathf.Abs(steering) > BrakeDriftMinSteering && forwardSpeed > BrakeDriftMinSpeed;
            float cornerSlip = Mathf.Min(.86f, driftLoad * .62f);
            UpdateSlide(deliberateDrift ? 1f : cornerSlip);
            float slipAngle = slide * 19f * Mathf.Deg2Rad;
            float slipVelocity = -steering * Mathf.Tan(slipAngle) * Mathf.Max(0f, forwardSpeed);
            // Countersteer a large slide after an AI contact. Without this
            // correction a slow car on worn tires can keep circling across a bank.
            float correction = automatic && pavedGround && Time.time >= impactUntil
                ? Mathf.Max(Grip, Mathf.Abs(sidewaysSpeed) * 3f) : Grip;
            sidewaysSpeed = Mathf.MoveTowards(sidewaysSpeed, slipVelocity,
                correction * surfaceGrip * TrackSurfaceInfo.BankGripFactor(groundNormal, planarRight, steering) *
                (1f - .3f * slide) *
                (TrackSurfaceInfo.IsLoose(groundSurface) ? TrackSurfaceInfo.Grip(groundSurface) : 1f) * Time.fixedDeltaTime);
        }
        if (tireSmoke)
        {
            float actualSlipAngle = Mathf.Atan2(Mathf.Abs(sidewaysSpeed), Mathf.Max(1f, Mathf.Abs(forwardSpeed))) * Mathf.Rad2Deg;
            float visibleSlip = inertiaDrift.Active ? Mathf.InverseLerp(4f, 16f, actualSlipAngle) :
                Mathf.Min(slide, Mathf.InverseLerp(.8f, 14f, actualSlipAngle));
            if (!automatic && !finishedRace && Time.time >= impactUntil)
            {
                float cornerLoad = 0f;
                if (fourWheelDrive != null && !handbraking && !movingBackward && !naturalDrifting &&
                    !inertiaDrift.Active && slide < .16f)
                {
                    cornerLoad = Mathf.InverseLerp(.15f, .70f, steeringLoad) * Mathf.InverseLerp(6f, 18f, forwardSpeed);
                }
                tireSmoke.UpdateContact(visibleSlip, flatVelocity.magnitude, handbraking && forwardSpeed > 6f,
                    surfaceGrip < .95f, groundLayers, groundCheckDistance, fourWheelDrive, cornerLoad);
            }
            else tireSmoke.Interrupt();
        }

        if (build.Generator)
        {
            if (deliberateDrift && Time.time >= impactUntil) driftTime += Time.fixedDeltaTime;
            else
            {
                if (driftTime + .0001f >= .6f && !handbraking && handlingSpeed > 3f &&
                    Time.time >= impactUntil && Time.fixedTime >= generatorReady)
                {
                    exitBoostUntil = Time.fixedTime + 1f;
                    generatorReady = Time.fixedTime + 3f;
                    CancelCornerExit();
                }
                driftTime = 0f;
            }
        }
        if (inertiaDrift.Active || !desktopKeyboard || !pavedGround || driveInput < 0f || applyBoost ||
            (handbraking && !deliberateDrift) || Time.time < impactUntil ||
            Time.fixedTime < cornerContactUntil ||
            Time.fixedTime < exitBoostUntil)
            CancelCornerExit();
        else if (cornerExit.Tick(carRigidbody.position, transform.forward, naturalDrifting || deliberateDrift, steering,
            !handbraking && handlingSpeed < forwardLimit - .4f ? driveInput : 0f, handlingSpeed, sidewaysSpeed, slide,
            Time.fixedDeltaTime, Time.fixedTime))
        {
            cornerAssistUntil = Time.fixedTime + .30f;
            exitUntil = Time.time + .45f;
        }
        if (lastSteer > .25f && Mathf.Abs(steering) <= .25f && flatVelocity.sqrMagnitude > 16f)
            exitUntil = Time.time + .45f;
        lastSteer = Mathf.Abs(steering);
        if (condition != null && !finishedRace)
        {
            float drift = fourWheelDrive != null ? Mathf.Max(fourWheelDrive.Slide,
                fourWheelDrive.Drifting || inertiaDrift.Active ? .55f : 0f) :
                deliberateDrift || naturalDrifting ? Mathf.Max(.55f, slide) : 0f;
            float looseContact = fourWheelDrive != null ? fourWheelDrive.LooseContactFraction :
                TrackSurfaceInfo.IsLoose(groundSurface) ? 1f : 0f;
            condition.Tick(Time.fixedDeltaTime, flatVelocity.magnitude,
                handbraking || automaticBrake > .05f ? 0f : Mathf.Abs(driveInput), drift, looseContact);
        }
        if (fourWheelDrive != null)
        {
            float traction = DriveAcceleration * (inertiaDrift.Active ? inertiaDrift.DriveScale(handlingSpeed) : exitGain);
            if (desktopKeyboard && !automaticThrottle && keyboardThrottle && !applyBoost)
                traction *= Mathf.Lerp(1.16f, 1f, Mathf.InverseLerp(12f, 26f, handlingSpeed));
            if (applyBoost) traction *= nitroThrustMultiplier;
            float brakeRate = handbraking ? handbrakeDeceleration : braking;
            bool aiBraking = automaticBrake > .05f;
            if (aiBraking) brakeRate *= automaticBrake;
            float wheelSteering = normalFourWheelKeyboardTurn ? steering * fourWheelKeyboardSteeringSensitivity : steering;
            float coast = inertiaDrift.Preparing && keyboardTurn != 0 ? pavedCoastDamping * .48f : pavedCoastDamping;
            fourWheelDrive.Drive(driveInput, wheelSteering, handbraking || aiBraking,
                forwardLimit * (applyBoost ? BoostSpeedFactor : 1f), maxReverseSpeed, traction,
                brakeRate, coast, build.Grip, condition?.GripFactor ?? 1f, surfaceGrip, fourWheelCornerGrip, Time.time < impactUntil,
                impactRecovery, keyboardCoastTurn, !automatic && !finishedRace && !inertiaDrift.Active);
            velocityBeforeContact = carRigidbody.velocity;
            return;
        }
        float speedRatio = Mathf.Clamp01(Mathf.Abs(forwardSpeed) / 4f);
        float highSpeedSteering = Mathf.Lerp(1f, keyboardSteeringActive ? KeyboardHighSpeedSteerFactor : .45f,
            Mathf.Clamp01(Mathf.Abs(forwardSpeed) / maxForwardSpeed));
        float reverseDirection = forwardSpeed < 0f ? -1f : 1f;
        float yaw = steering * (1f + slide * .45f) * turnSpeed * speedRatio * highSpeedSteering * reverseDirection * Time.fixedDeltaTime;
        Quaternion nextRotation = carRigidbody.rotation * Quaternion.Euler(0f, yaw, 0f);
        if (impactRecovery > 0f)
        {
            float physicsYaw = carRigidbody.angularVelocity.y;
            float requestedYaw = yaw * Mathf.Deg2Rad / Time.fixedDeltaTime;
            float yawChange = Mathf.Lerp(physicsYaw * .88f, requestedYaw, 1f - impactRecovery) - physicsYaw;
            carRigidbody.AddTorque(Vector3.up * yawChange, ForceMode.VelocityChange);
            nextRotation = Quaternion.Euler(0f, yaw * (1f - impactRecovery), 0f) * carRigidbody.rotation;
        }
        else carRigidbody.MoveRotation(nextRotation);

        Quaternion travelRotation = Quaternion.Slerp(nextRotation, carRigidbody.rotation, slide);
        Vector3 drivingVelocity = travelRotation * Vector3.forward * forwardSpeed + nextRotation * Vector3.right * sidewaysSpeed;
        Vector3 coastingVelocity = Vector3.MoveTowards(flatVelocity, Vector3.zero, (handbraking ? 16f : 5.5f) * Time.fixedDeltaTime);
        carRigidbody.velocity = Vector3.Lerp(drivingVelocity, coastingVelocity, impactRecovery) + verticalVelocity;
        velocityBeforeContact = carRigidbody.velocity;
    }

    private void LateUpdate()
    {
        fourWheelDrive?.UpdateVisuals();
        bodyDamage?.Animate(Time.deltaTime, condition?.OnFire == true);
    }

    private void ResetReverse()
    {
        reverseStopTime = 0f;
        reverseEngaged = false;
    }

    private void UpdateSlide(float target)
    {
        slide = Mathf.MoveTowards(slide, target, Time.fixedDeltaTime * (slide < target ? 5f : 3f));
    }

    private void ClearSlide()
    {
        if (tireSmoke) tireSmoke.Clear();
        brakePressedSincePhysics = gasReleasedSincePhysics = false;
        inertiaDrift.Reset();
        ResetNaturalDrift();
        CancelCornerExit();
        slide = 0f;
    }

    private void CancelCornerExit()
    {
        cornerExit.Reset();
        cornerAssistUntil = 0f;
    }

    private void UpdateNaturalDrift(float speed, float steeringLoad)
    {
        int direction = steeringInput > 0f ? 1 : -1;
        if (naturalDirection != direction) ResetNaturalDrift();

        float minimumSpeed = RacingSpeed * (naturalDrifting ? .60f : NaturalDriftRatio);
        float minimumLoad = naturalDrifting ? .24f : .56f;
        if (speed < minimumSpeed || steeringLoad < minimumLoad || steering * steeringInput <= 0f)
        {
            ResetNaturalDrift();
            return;
        }

        if (naturalDrifting) return;
        naturalDirection = direction;
        naturalHold += Time.fixedDeltaTime;
        naturalDrifting = naturalHold + .0001f >= naturalDriftHold;
    }

    private void ResetNaturalDrift()
    {
        naturalHold = 0f;
        naturalDirection = 0;
        naturalDrifting = false;
    }

    private void UseCoastContact(bool enabled)
    {
        if (usingCoastContact == enabled || !chassisCollider) return;
        if (enabled && !coastContact)
        {
            coastContact = originalContact ? Instantiate(originalContact) : new PhysicMaterial();
            coastContact.name = "Player rolling contact";
            coastContact.staticFriction = coastContact.dynamicFriction = 0f;
            coastContact.frictionCombine = PhysicMaterialCombine.Multiply;
        }
        chassisCollider.sharedMaterial = enabled ? coastContact : originalContact;
        usingCoastContact = enabled;
    }

    public void Launch(float speed)
    {
        if (speed <= 0f) return;
        Vector3 forward = Vector3.ProjectOnPlane(carRigidbody.rotation * Vector3.forward, Vector3.up).normalized;
        float current = Vector3.Dot(carRigidbody.velocity, forward);
        carRigidbody.velocity += forward * Mathf.Max(0f, Mathf.Min(speed, maxForwardSpeed) - current);
    }

    public bool RefillNitro(int charges)
    {
        if (charges <= 0 || nitroCount >= RacingSeries.NitroCapacity) return false;
        nitroCount = Mathf.Min(RacingSeries.NitroCapacity, nitroCount + charges);
        if (!autopilot && RacingSeries.InRace) RacingSeries.UpdateNitroStock(nitroCount, spent: false);
        return true;
    }

    private void SetBoost(bool active)
    {
        if (boosting == active) return;
        boosting = active;
        nitroEffects.SetActiveBoost(active);
    }

    private void OnDisable()
    {
        fourWheelDrive?.Idle(false);
        UseCoastContact(false);
        ClearSlide();
        SetBoost(false);
    }

    private void OnDestroy()
    {
        if (coastContact) Destroy(coastContact);
        bodyDamage?.Dispose();
    }

    public void ContinueAfterFinish(CircuitAutopilot guide)
    {
        fourWheelDrive?.Idle(false);
        UseCoastContact(false);
        finishedRace = true;
        autopilot = guide;
        boostInput = false;
        ClearSlide();
        SetBoost(false);
    }

    private float ImpactRetention(float speed) =>
        1f - Mathf.Lerp(.20f, .50f, Mathf.InverseLerp(6.5f, 24f, speed)) * IncomingImpulse;

    private void OnCollisionEnter(Collision collision)
    {
        if (!TrySideContact(collision, out var normal, out var point, out var hitSpeed)) return;
        var otherBody = collision.rigidbody;
        CarController rival = otherBody ? otherBody.GetComponent<CarController>() : null;
        if (rival && rival.PitGuided) return;
        BlockCornerOnSideContact();
        Vector3 velocity = carRigidbody.velocity;
        Vector3 tangent = Vector3.ProjectOnPlane(Vector3.ProjectOnPlane(velocity, Vector3.up), normal);
        bool wall = !otherBody || otherBody.isKinematic;
        bool racingAi = autopilot && autopilot.isActiveAndEnabled;
        if (wall)
        {
            bool heavy = hitSpeed >= 6.5f;
            if (heavy && CanDamageCondition) condition?.RecordImpact(hitSpeed, IncomingImpulse, Time.fixedTime);
            if (!heavy && hitSpeed < .48f && tangent.sqrMagnitude < 36f) return;
            if (racingAi) autopilot.NotifyContact(heavy ? Mathf.Max(9f, hitSpeed) : Mathf.Min(hitSpeed, 5f), true);
            float strength = Mathf.InverseLerp(heavy ? 7f : .5f, heavy ? 27f : 9f, hitSpeed);
            // Keep the solver's rotation and tangential motion. Discard the wall-normal
            // rebound and dissipate more sliding energy when the incoming hit is harder.
            float upward = Mathf.Min(velocity.y, Mathf.Max(.85f, velocityBeforeContact.y));
            if (Time.fixedTime >= impactReady || (heavy && Time.time >= impactUntil))
            {
                // Keep the component along the wall, never add speed to a head-on stop.
                if (heavy)
                    tangent = Vector3.ClampMagnitude(tangent,
                        Vector3.ProjectOnPlane(velocityBeforeContact, Vector3.up).magnitude * ImpactRetention(hitSpeed));
                else tangent *= 1f - Mathf.Lerp(.01f, .045f, strength) * IncomingImpulse;
                impactReady = Time.fixedTime + .115f;
                if (heavy)
                {
                    BeginImpact(Mathf.Lerp(.21f, .40f, strength), point, normal, strength);
                }
            }
            carRigidbody.velocity = tangent + Vector3.up * upward;
            if (contactEffects && (heavy || Time.fixedTime >= scrapeReady))
            {
                contactEffects.PlayRail(this, point, normal, tangent, heavy, Mathf.Max(strength, tangent.magnitude * .022f));
                scrapeReady = Time.fixedTime + .145f;
            }
            return;
        }

        if (hitSpeed < .42f) return;
        Vector3 planarImpulse = Vector3.ProjectOnPlane(collision.impulse, Vector3.up);
        float impulseSpeed = planarImpulse.magnitude / carRigidbody.mass;
        if (IncomingImpulse < 1f)
        {
            Vector3 reduction = Vector3.ClampMagnitude(planarImpulse / carRigidbody.mass, 6.5f) * (1f - IncomingImpulse);
            float separation = Mathf.Max(0f, Vector3.Dot(carRigidbody.velocity - otherBody.velocity, normal));
            // Armor can absorb part of the shove, but never send the car back into the other body.
            carRigidbody.velocity -= Vector3.ProjectOnPlane(reduction, normal) +
                normal * Mathf.Clamp(Vector3.Dot(reduction, normal), 0f, separation);
        }
        float severity = Mathf.Max(hitSpeed, impulseSpeed);
        if (CanDamageCondition) condition?.RecordImpact(severity, IncomingImpulse, Time.fixedTime);
        if (racingAi) autopilot.NotifyContact(severity, false);
        if (severity >= 6.5f && Time.fixedTime >= impactReady)
        {
            float strength = Mathf.InverseLerp(6.5f, 24f, severity);
            Vector3 planar = Vector3.ProjectOnPlane(carRigidbody.velocity, Vector3.up);
            // Keep transferred momentum for a stationary car, but suppress a reversal
            // of an approaching car caused by the contact solver.
            if (Vector3.Dot(velocityBeforeContact, normal) < -.25f)
                planar -= normal * Mathf.Max(0f, Vector3.Dot(planar, normal));
            carRigidbody.velocity = planar * ImpactRetention(severity) + Vector3.up * carRigidbody.velocity.y;
            BeginImpact(Mathf.Lerp(.16f, .31f, strength), point, normal, strength);
            impactReady = Time.fixedTime + .10f;
        }
        if (contactEffects && rival) contactEffects.PlayCar(this, rival, point, severity);
        else if (contactEffects && severity >= 3f)
            contactEffects.PlayRail(this, point, normal, tangent, severity >= 6.5f, Mathf.InverseLerp(3f, 24f, severity));
    }

    private void OnCollisionStay(Collision collision)
    {
        if (!TrySideContact(collision, out var normal, out var point, out _) ||
            (collision.rigidbody && !collision.rigidbody.isKinematic)) return;
        BlockCornerOnSideContact();
        Vector3 velocity = carRigidbody.velocity;
        float separatingSpeed = Vector3.Dot(velocity, normal);
        if (separatingSpeed > 0f && Vector3.Dot(velocityBeforeContact, normal) < -.25f)
            carRigidbody.velocity = velocity - normal * separatingSpeed;
        if (!contactEffects || Time.fixedTime < scrapeReady) return;
        Vector3 tangent = Vector3.ProjectOnPlane(Vector3.ProjectOnPlane(carRigidbody.velocity, Vector3.up), normal);
        if (tangent.sqrMagnitude < 49f) return;
        contactEffects.PlayRail(this, point, normal, tangent, false, tangent.magnitude * .022f);
        scrapeReady = Time.fixedTime + .145f;
    }

    private bool TrySideContact(Collision collision, out Vector3 normal, out Vector3 point, out float speed)
    {
        normal = point = Vector3.zero;
        speed = 0f;
        if (!CanDrive || PitGuided) return false;
        var surface = TrackSurfaceInfo.MaterialOf(collision.collider);
        if (TrackSurfaceInfo.IsRoad(surface) || TrackSurfaceInfo.IsLoose(surface)) return false;
        bool found = false;
        for (int i = 0; i < collision.contactCount; i++)
        {
            var contact = collision.GetContact(i);
            if (Mathf.Abs(contact.normal.y) >= .55f) continue;
            Vector3 planarNormal = Vector3.ProjectOnPlane(contact.normal, Vector3.up).normalized;
            float candidate = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, planarNormal));
            if (found && candidate <= speed) continue;
            found = true;
            speed = candidate;
            normal = planarNormal;
            point = contact.point;
        }
        if (found)
        {
            // Average the same face on a multi-point contact so a centered impact
            // dents the center instead of picking whichever corner PhysX listed first.
            Vector3 sum = Vector3.zero;
            int points = 0;
            for (int i = 0; i < collision.contactCount; i++)
            {
                var contact = collision.GetContact(i);
                if (Vector3.Dot(contact.normal, normal) < .92f) continue;
                sum += contact.point;
                points++;
            }
            if (points > 0) point = sum / points;
        }
        return found;
    }

    private void BlockCornerOnSideContact()
    {
        if (finishedRace || (autopilot && autopilot.isActiveAndEnabled)) return;
        cornerContactUntil = Time.fixedTime + .15f;
        CancelCornerExit();
    }

    private void BeginImpact(float duration, Vector3 point, Vector3 normal, float strength)
    {
        impactUntil = Mathf.Max(impactUntil, Time.time + duration);
        UseCoastContact(false);
        inertiaDrift.Reset();
        ResetNaturalDrift();
        CancelCornerExit();
        driftTime = 0f;
        if (!CanDamageCondition || !chassisCollider) return;
        if (bodyDamage == null) bodyDamage = new RaceBodyDamage(transform, chassisCollider);
        bodyDamage.Hit(point, normal, Mathf.Lerp(.30f, 1f, strength) * IncomingImpulse);
    }

    public void SetRecoveryPose(Vector3 position, Quaternion rotation)
    {
        startingPosition = position;
        startingRotation = rotation;
    }

    public void ResetCar()
    {
        if (!CanDrive || PitGuided) return;
        Vector3 recovery = startingPosition;
        bool guided = autopilot && autopilot.isActiveAndEnabled;
        if (guided && resetToStartingPose &&
            !autopilot.TryRecoveryPosition(startingPosition, startingRotation, out recovery))
        {
            pendingRecovery = true;
            SetBoost(false);
            return;
        }
        pendingRecovery = false;
        ResetCount++;
        fourWheelDrive?.Idle(false);
        UseCoastContact(false);
        cornerContactUntil = 0f;
        impactUntil = impactReady = scrapeReady = kerbReady = 0f;
        ResetReverse();
        ClearSlide();
        movingBackward = false;
        SetBoost(false);
        carRigidbody.velocity = Vector3.zero;
        carRigidbody.angularVelocity = Vector3.zero;
        if (resetToStartingPose)
        {
            carRigidbody.position = recovery;
            carRigidbody.rotation = startingRotation;
        }
        else
        {
            Vector3 position = carRigidbody.position;
            position.y = 1.2f;
            if (stuckSeconds > 3f || IsOutsideTrack(position))
                position = new Vector3(35f, 1.2f, -12f);
            carRigidbody.position = position;
            carRigidbody.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        }
        stuckSeconds = followTime = driftTime = exitBoostUntil = 0f;
        if (guided) autopilot.OnResetToTrack();
    }

    private bool CheckGrounded()
    {
        pavedGround = false;
        groundSurface = TrackSurface.Other;
        Vector3 origin = carRigidbody.position + Vector3.up * 0.25f;
        // Scripted cars have an upright box. On a bank its uphill corner can
        // support the car while the road beneath the centre is farther away.
        float reach = groundCheckDistance;
        if (chassisCollider && UsesPitStrategy)
            reach = Mathf.Max(reach, PitGroundClearance + .45f + carLength * .125f);
        int count = Physics.RaycastNonAlloc(origin, Vector3.down, groundHits,
            reach, groundLayers, QueryTriggerInteraction.Ignore);
        float minUpDot = Mathf.Cos(maxGroundSlope * Mathf.Deg2Rad);

        RaycastHit closest = default;
        for (int i = 0; i < count; i++)
        {
            Collider hitCollider = groundHits[i].collider;
            if (hitCollider == null || hitCollider.attachedRigidbody == carRigidbody) continue;
            if (groundHits[i].normal.y >= minUpDot && (!closest.collider || groundHits[i].distance < closest.distance))
                closest = groundHits[i];
        }
        if (!closest.collider) return false;
        groundPoint = closest.point;
        groundNormal = closest.normal;
        groundSurface = TrackSurfaceInfo.AtRayHit(closest);
        pavedGround = groundSurface == TrackSurface.Asphalt;
        return true;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = IsGrounded ? Color.green : Color.red;
        Vector3 origin = transform.position + Vector3.up * 0.25f;
        Gizmos.DrawLine(origin, origin + Vector3.down * groundCheckDistance);
    }

    internal string NitroLabel => UiLanguage.Text("氮气道具") + "  " + NitroCount + "/" +
        RacingSeries.NitroCapacity + (NitroCooldownLeft > 0f ? $"   {NitroCooldownLeft:0.0}s" : "");

    private void OnGUI()
    {
        if (autopilot == null || !autopilot.isActiveAndEnabled)
        {
            if (TouchControls)
            {
                if (touchStick)
                {
                    Rect stick = StickRect();
                    GUI.Box(stick, UiLanguage.Text("方向摇杆"));
                    Vector2 thumb = stick.center + new Vector2(stickInput.x, -stickInput.y) * (stick.height * .4f);
                    GUI.Box(new Rect(thumb.x - 8, thumb.y - 8, 16, 16), "");
                }
                else
                {
                    GUI.Box(PadRect(0), UiLanguage.Text("左"));
                    GUI.Box(PadRect(1), UiLanguage.Text("右"));
                }
                GUI.Box(PadRect(2), UiLanguage.Text("漂移"));
                Color previousColor = GUI.color;
                if (!NitroAvailable) GUI.color = Color.gray;
                GUI.Box(PadRect(3), NitroLabel);
                GUI.color = previousColor;
                if (!ResetIcon) GUI.Box(PadRect(4), resetHeld > 0 ? $"Reset {Mathf.Clamp01(resetHeld / .75f):0%}" : "Hold reset");
                Rect toggle = PadRect(4);
                toggle.x -= toggle.width;
                if (GUI.Button(toggle, touchStick ? UiLanguage.Text("切换左右键") : UiLanguage.Text("切换方向杆"))) touchStick = !touchStick;
            }
            string feedback = Time.time < impactUntil ? UiLanguage.Text("碰撞减速") : boosting ? UiLanguage.Text("氮气加速") :
                inertiaDrift.Sliding ? UiLanguage.Text("惯性漂移") :
                Time.fixedTime < Mathf.Max(cornerAssistUntil, exitBoostUntil) ? UiLanguage.Text("出弯提速") :
                slide > .2f ? UiLanguage.Text("漂移") : Time.time < exitUntil ? UiLanguage.Text("出弯") :
                Mathf.Abs(steering) > .25f && displayedSpeed > 14f ? UiLanguage.Text("入弯") : "";
            if (feedback.Length > 0)
                GUI.Box(new Rect(Screen.width * .5f - 56, Screen.height * .77f, 112, 28), feedback);
        }
        if (!showDebugOverlay) return;
        GUI.Box(new Rect(12, 12, 310, fourWheelDrive != null ? 167 : 96), "Driving");
        GUI.Label(new Rect(24, 36, 245, 22), $"Speed: {displayedSpeed:0} km/h   Throttle: {throttleInput:0.0}");
        GUI.Label(new Rect(24, 56, 245, 22), $"Grounded: {(IsGrounded ? "Yes" : "No")}");
        GUI.Label(new Rect(24, 76, 245, 22), "Click Game view, then W/A/S/D to drive");
        if (fourWheelDrive != null)
            GUI.Label(new Rect(24, 84, 286, 94), fourWheelDrive.DebugWheels());
    }
}


