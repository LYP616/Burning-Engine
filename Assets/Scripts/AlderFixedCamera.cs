using UnityEngine;

[RequireComponent(typeof(Camera))]
public sealed class AlderFixedCamera : MonoBehaviour
{
    [SerializeField] private float halfWidth;
    [SerializeField] private float halfHeight;

    private Camera view;
    private float previousShadowDistance;
    private float lastAspect;

    public void Frame(float projectedHalfWidth, float projectedHalfHeight)
    {
        halfWidth = projectedHalfWidth;
        halfHeight = projectedHalfHeight;
        view = GetComponent<Camera>();
        view.orthographicSize = SizeForAspect(16f / 9f);
    }

    public float SizeForAspect(float aspect) =>
        Mathf.Max(halfHeight, halfWidth / Mathf.Max(aspect, .01f));

    private void OnEnable()
    {
        view = GetComponent<Camera>();
        previousShadowDistance = QualitySettings.shadowDistance;
        QualitySettings.shadowDistance = 1000f;
        lastAspect = 0f;
        FitViewport();
    }

    private void LateUpdate() => FitViewport();

    private void OnDisable() => QualitySettings.shadowDistance = previousShadowDistance;

    private void FitViewport()
    {
        float aspect = view.aspect;
        if (Mathf.Approximately(aspect, lastAspect)) return;
        view.orthographicSize = SizeForAspect(aspect);
        lastAspect = aspect;
    }
}
