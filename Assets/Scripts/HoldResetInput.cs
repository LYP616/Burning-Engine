using UnityEngine;
using UnityEngine.EventSystems;

public sealed class HoldResetInput : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    private int? pointer;
    public bool Held => pointer.HasValue;

    public void OnPointerDown(PointerEventData data)
    {
        if (data.button == PointerEventData.InputButton.Left && !Held)
            pointer = data.pointerId;
    }

    public void OnPointerUp(PointerEventData data)
    {
        if (pointer == data.pointerId) pointer = null;
    }

    private void OnDisable() => pointer = null;
    private void OnApplicationFocus(bool focused)
    {
        if (!focused) pointer = null;
    }
}