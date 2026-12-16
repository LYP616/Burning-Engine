using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class VolumeSlider : Slider
{
    public bool Dragging { get; private set; }
    public System.Action Released;
    public override void OnPointerDown(PointerEventData data)
    {
        if(data.button!=PointerEventData.InputButton.Left || !IsInteractable())return;
        Dragging=true;
        base.OnPointerDown(data);
    }
    public override void OnPointerUp(PointerEventData data)
    {
        base.OnPointerUp(data);
        if(!Dragging)return;
        Dragging=false;
        Released?.Invoke();
    }
    public override void OnMove(AxisEventData data)
    {
        if(data.moveDir==MoveDirection.Left || data.moveDir==MoveDirection.Right)
        {
            value += data.moveDir==MoveDirection.Left ? -1 : 1;
            data.Use();
        }
        else base.OnMove(data);
    }
    protected override void OnDisable()
    {
        if(Dragging){Dragging=false;Released?.Invoke();}
        base.OnDisable();
    }
}