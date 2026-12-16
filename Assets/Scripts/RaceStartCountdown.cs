using UnityEngine;

[RequireComponent(typeof(CarController))]
public class RaceStartCountdown : MonoBehaviour
{
    [SerializeField, Min(1f)] private float countdownSeconds = 3f;
    [SerializeField, Min(0f)] private float goDisplaySeconds = 0.8f;

    [SerializeField, Min(0f)] private float launchSpeed; // m/s
    [SerializeField] private bool allowRollingStart;
    [SerializeField, Min(0f)] private float preparationSeconds;
    [SerializeField] private bool showBuiltInDisplay = true;

    private CarController car;
    private float remaining;
    private float goRemaining;
    private float preparationRemaining;
    public bool HasStarted { get; private set; }
    public bool IsPreparing => !HasStarted && preparationRemaining > 0f;
    public string DisplayText => IsPreparing ? "GET READY" :
        HasStarted ? (goRemaining > 0f ? "GO" : string.Empty) :
        Mathf.Max(1, Mathf.CeilToInt(remaining)).ToString();

    private void Awake()
    {
        car = GetComponent<CarController>();
        car.CanDrive = allowRollingStart;
        preparationRemaining = preparationSeconds;
        remaining = countdownSeconds;
    }

    private void Update()
    {
        if (!HasStarted)
        {
            float step = Time.deltaTime;
            if (preparationRemaining > 0f)
            {
                preparationRemaining -= step;
                if (preparationRemaining > 0f) return;
                step = -preparationRemaining;
                preparationRemaining = 0f;
            }
            remaining -= step;
            if (remaining <= 0f)
            {
                remaining = 0f;
                HasStarted = true;
                goRemaining = goDisplaySeconds;
                car.CanDrive = true;
                car.Launch(launchSpeed);
            }
        }
        else if (goRemaining > 0f)
        {
            goRemaining -= Time.deltaTime;
        }
    }

    private void OnGUI()
    {
        if (!showBuiltInDisplay || string.IsNullOrEmpty(DisplayText)) return;

        var style = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = Mathf.Clamp(Screen.height / 7, 48, 120),
            fontStyle = FontStyle.Bold
        };
        style.normal.textColor = HasStarted ? Color.green : Color.white;
        string text = HasStarted ? "GO!" : DisplayText;
        GUI.Label(new Rect(0f, Screen.height * 0.25f, Screen.width, Screen.height * 0.3f), text, style);
    }
}

