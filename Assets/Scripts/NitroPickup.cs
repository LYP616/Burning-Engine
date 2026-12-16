using UnityEngine;

public sealed class NitroPickup : MonoBehaviour
{
    [SerializeField, Min(1)] private int charges = 1;
    [SerializeField, Min(.01f)] private float respawnSeconds = 8f;
    private GameObject marker;
    private SphereCollider trigger;

    private void Awake()
    {
        trigger = gameObject.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = 1f;
        marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        marker.name = "Nitro orb";
        marker.transform.SetParent(transform, false);
        var solid = marker.GetComponent<Collider>();
        solid.enabled = false;
        Destroy(solid);
        var tint = new MaterialPropertyBlock();
        tint.SetColor("_Color", new Color(.06f, .85f, 1f));
        marker.GetComponent<Renderer>().SetPropertyBlock(tint);
    }

    private void OnTriggerEnter(Collider other)
    {
        var body = other.attachedRigidbody;
        if (!trigger.enabled || !body || !body.TryGetComponent(out CarController car)) return;
        if (!car.RefillNitro(charges)) return;
        trigger.enabled = false;
        marker.SetActive(false);
        Invoke(nameof(Respawn), respawnSeconds);
    }

    private void Respawn()
    {
        marker.SetActive(true);
        trigger.enabled = true;
    }
}
