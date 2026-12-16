using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(RawImage))]
public sealed class LobbyVehicleDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [SerializeField] private Camera previewCamera;
    [SerializeField] private bool manageCamera = true;
    [SerializeField] private Vector3 orbitCenter = new Vector3(0f, 1.45f, 0f);
    private RectTransform View => (RectTransform)transform;
    private RectTransform Area => (RectTransform)transform.parent;
    private float previousPointerX;
    private int? pointer;

    private void OnEnable()
    {
        if (previewCamera && manageCamera) previewCamera.enabled = true;
        FitInsideArea();
    }

    private void OnDisable()
    {
        pointer = null;
        if (previewCamera && manageCamera) previewCamera.enabled = false;
    }

    private void OnRectTransformDimensionsChange()
    {
        if (isActiveAndEnabled) FitInsideArea();
    }

    private void FitInsideArea()
    {
        if (!Area || Area.rect.width <= 0 || Area.rect.height <= 0) return;
        var size = View.rect.size;
        if (size.x <= 0 || size.y <= 0) return;
        float scale = Mathf.Min(1f, Mathf.Min(Area.rect.width / size.x, Area.rect.height / size.y));
        View.localScale = new Vector3(scale, scale, 1f);
        MoveTo(View.anchoredPosition);
    }

    private void MoveTo(Vector2 position)
    {
        var limit = (Area.rect.size - View.rect.size * View.localScale.x) * .5f;
        limit = Vector2.Max(Vector2.zero, limit);
        View.anchoredPosition = new Vector2(Mathf.Clamp(position.x, -limit.x, limit.x),
                                            Mathf.Clamp(position.y, -limit.y, limit.y));
    }

    public void OnBeginDrag(PointerEventData e)
    {
        if (!previewCamera || pointer.HasValue || e.button != PointerEventData.InputButton.Left) return;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(View, e.pressPosition, e.pressEventCamera, out var press)) return;
        pointer = e.pointerId;
        previousPointerX = press.x;
    }

    public void OnDrag(PointerEventData e)
    {
        if (pointer != e.pointerId || View.rect.width <= 0f ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(View, e.position, e.pressEventCamera, out var point)) return;

        // Dragging across one preview width turns the camera through one revolution.
        float angle = (previousPointerX - point.x) * 360f / View.rect.width;
        previousPointerX = point.x;
        previewCamera.transform.RotateAround(orbitCenter, Vector3.up, angle);
    }

    public void OnEndDrag(PointerEventData e)
    {
        if (pointer == e.pointerId) pointer = null;
    }
}
