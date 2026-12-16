using UnityEngine;
using UnityEngine.InputSystem;

public sealed class AlderCameraViews : MonoBehaviour
{
    public enum ViewMode { Overview, AerialFollow, ThirdPerson }

    [SerializeField] private Camera aerial;
    [SerializeField] private Camera aerialFollow;
    [SerializeField] private Camera chase;

    private const float AerialFollowPitch = 52f;
    private const float AerialFollowSize = 42f;
    private const float AerialFollowDistance = 110f;
    private Transform player;
    private Rigidbody playerBody;
    private CarController driver;
    private int previousResetCount;
    private float immediateFollowUntil = float.NegativeInfinity;
    private float priorShadowDistance;
    public ViewMode CurrentView { get; private set; }

    public static void Install(Camera overview, Transform player)
    {
        if (!overview || !player || !overview.GetComponent<AlderFixedCamera>() ||
            FindObjectOfType<AlderCameraViews>()) return;

        var followFromAbove = CreateView(overview, "Alder aerial follow camera");
        var heading = Vector3.ProjectOnPlane(overview.transform.forward, Vector3.up);
        followFromAbove.transform.rotation = Quaternion.LookRotation(heading) * Quaternion.Euler(AerialFollowPitch, 0f, 0f);
        followFromAbove.orthographic = true;
        followFromAbove.orthographicSize = AerialFollowSize;
        followFromAbove.nearClipPlane = .3f;
        followFromAbove.farClipPlane = 320f;
        followFromAbove.gameObject.SetActive(true);

        var close = CreateView(overview, "Alder chase camera");
        close.orthographic = false;
        close.fieldOfView = 62f;
        close.nearClipPlane = .18f;
        close.farClipPlane = 700f;
        var follow = close.gameObject.AddComponent<FollowCamera>();
        follow.target = player;
        follow.offset = new Vector3(0f, 13f, -18f);
        follow.smoothness = 8f;
        follow.ConfigureRaceView();
        close.gameObject.SetActive(true);
        overview.gameObject.AddComponent<AlderCameraViews>().Bind(overview, followFromAbove, close, player);
    }

    private static Camera CreateView(Camera overview, string name)
    {
        var view = new GameObject(name);
        view.SetActive(false);
        view.transform.SetParent(overview.transform.parent, false);
        var camera = view.AddComponent<Camera>();
        camera.CopyFrom(overview);
        camera.enabled = false;
        view.AddComponent<AudioListener>().enabled = false;
        return camera;
    }

    private void OnEnable()
    {
        priorShadowDistance = QualitySettings.shadowDistance;
        if (Application.isPlaying && aerial != null) ApplyShadowDistance(CurrentView);
    }

    private void OnDisable()
    {
        if (Application.isPlaying) QualitySettings.shadowDistance = priorShadowDistance;
    }

    private static void ApplyShadowDistance(ViewMode mode) =>
        QualitySettings.shadowDistance = mode == ViewMode.Overview ? 760f : mode == ViewMode.AerialFollow ? 220f : 150f;

    private void Bind(Camera overviewCamera, Camera followCamera, Camera chaseCamera, Transform target)
    {
        aerial = overviewCamera;
        aerialFollow = followCamera;
        chase = chaseCamera;
        player = target;
        playerBody = player.GetComponent<Rigidbody>();
        driver = player.GetComponent<CarController>();
        ShowView(ViewMode.Overview);
    }

    public void ShowView(ViewMode mode)
    {
        if (!aerial || !aerialFollow || !chase || !player) return;
        if (mode == ViewMode.AerialFollow) SnapAerialFollow();
        if (mode == ViewMode.ThirdPerson && chase.TryGetComponent<FollowCamera>(out var follow)) follow.Snap();

        // Never leave two active listeners or two cameras tagged MainCamera between switches.
        SetView(aerial, false);
        SetView(aerialFollow, false);
        SetView(chase, false);
        SetView(mode == ViewMode.Overview ? aerial : mode == ViewMode.AerialFollow ? aerialFollow : chase, true);
        CurrentView = mode;
        if (Application.isPlaying) ApplyShadowDistance(mode);
    }

    private Vector3 AerialFollowPosition(Vector3 playerPosition) =>
        playerPosition + Vector3.up * 1.2f - aerialFollow.transform.forward * AerialFollowDistance;

    private void SnapAerialFollow()
    {
        aerialFollow.transform.position = AerialFollowPosition(player.position);
        previousResetCount = driver ? driver.ResetCount : 0;
        immediateFollowUntil = float.NegativeInfinity;
    }

    private void LateUpdate()
    {
        if (CurrentView != ViewMode.AerialFollow || !aerialFollow || !player) return;
        if (driver && driver.ResetCount != previousResetCount)
        {
            previousResetCount = driver.ResetCount;
            // The interpolated render pose can still be one physics step behind a teleport.
            immediateFollowUntil = Time.fixedTime + 2f * Time.fixedDeltaTime;
        }
        var view = aerialFollow.transform;
        if (Time.fixedTime <= immediateFollowUntil)
        {
            view.position = AerialFollowPosition(playerBody ? playerBody.position : player.position);
            return;
        }
        // Follow the interpolated car position without inheriting its steering, roll or yaw.
        Vector3 position = AerialFollowPosition(player.position);
        view.position = (position - view.position).sqrMagnitude > 55f * 55f
            ? position : Vector3.Lerp(view.position, position, 1f - Mathf.Exp(-9f * Time.deltaTime));
    }

    private static void SetView(Camera camera, bool enabled)
    {
        camera.enabled = enabled;
        camera.tag = enabled ? "MainCamera" : "Untagged";
        var listener = camera.GetComponent<AudioListener>();
        if (listener != null) listener.enabled = enabled;
    }

    private void Update()
    {
        if (!aerial || !aerialFollow || !chase) return;
        if ((Keyboard.current != null && Keyboard.current.cKey.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.selectButton.wasPressedThisFrame))
            ShowView(CurrentView == ViewMode.Overview ? ViewMode.AerialFollow :
                CurrentView == ViewMode.AerialFollow ? ViewMode.ThirdPerson : ViewMode.Overview);
    }
}
