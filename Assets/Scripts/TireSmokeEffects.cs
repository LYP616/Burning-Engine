using System.Collections.Generic;
using UnityEngine;

public sealed class TireSmokeEffects : MonoBehaviour
{
    private const int MarkCapacity = 4096;
    private const float MarkLifetime = 60f;
    private const float MarkFadeStart = 45f;
    private static readonly int MarkClock = Shader.PropertyToID("_MarkClock");
    private static readonly int MarkAge = Shader.PropertyToID("_MarkAge");
    private static readonly Color DrySmoke = new Color(.85f, .87f, .90f, .72f);
    private static readonly Color WetSpray = new Color(.75f, .86f, .96f, .67f);
    private static readonly Color Dust = new Color(.78f, .61f, .39f, .78f);
    private static readonly Color GrassDust = new Color(.64f, .58f, .38f, .56f);
    private static readonly Color GripPuff = new Color(.93f, .96f, 1f, .92f);
    private struct Mark
    {
        public Vector3 Left, Right, PreviousLeft, PreviousRight;
        public float Time, Strength;
    }

    private struct TireContact
    {
        public Vector3 Point, Normal;
        public float SidewaysSlip;
        public TrackSurface Surface;
    }

    private readonly ParticleSystem[] tires = new ParticleSystem[2];
    private readonly Vector3[] anchors = new Vector3[2];
    private readonly RaycastHit[] groundHits = new RaycastHit[12];
    private readonly bool[] connected = new bool[2];
    private readonly Vector3[] left = new Vector3[2], right = new Vector3[2];
    private readonly Mark[] marks = new Mark[MarkCapacity];
    private readonly List<Vector3> vertices = new List<Vector3>(MarkCapacity * 4);
    private readonly List<Color32> colors = new List<Color32>(MarkCapacity * 4);
    private readonly List<Vector2> uv = new List<Vector2>(MarkCapacity * 4);
    private readonly List<int> indices = new List<int>(MarkCapacity * 6);
    private Material material;
    private Material markMaterial;
    private Mesh markMesh;
    private GameObject markLayer;
    private float halfMarkWidth;
    private bool wasSliding;
    private bool markMeshDirty;
    private int markHead, markCount;

    private void Awake()
    {
        var shader = Resources.Load<Shader>("TireSmoke");
        if (!shader) return;
        material = new Material(shader);
        var body = GetComponent<BoxCollider>();
        Vector3 size = body ? body.size : new Vector3(2f, 1f, 4f);
        Vector3 center = body ? body.center : Vector3.zero;
        halfMarkWidth = Mathf.Clamp(size.x * Mathf.Abs(transform.lossyScale.x) * .13f, .22f, .54f);
        for (int i = 0; i < tires.Length; i++)
        {
            float side = i == 0 ? -1f : 1f;
            var nozzle = new GameObject(i == 0 ? "Rear left tire smoke" : "Rear right tire smoke").transform;
            nozzle.SetParent(transform, false);
            anchors[i] = nozzle.localPosition = center + new Vector3(side * size.x * .38f, -size.y * .42f, -size.z * .35f);
            nozzle.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            var smoke = tires[i] = nozzle.gameObject.AddComponent<ParticleSystem>();
            smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = smoke.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.35f, .62f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.45f, 1.05f);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x * .18f, size.x * .32f);
            main.startColor = DrySmoke;
            main.maxParticles = 48;

            var shape = smoke.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 28f;
            shape.radius = size.x * .05f;

            var emission = smoke.emission;
            emission.rateOverTime = 0f;
            var growth = smoke.sizeOverLifetime;
            growth.enabled = true;
            growth.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, .72f, 1f, 1.9f));
            var fade = smoke.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(.70f, 0f), new GradientAlphaKey(1f, .18f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            smoke.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
        }

        var markShader = Resources.Load<Shader>("TireMark");
        if (!markShader) return;
        markMaterial = new Material(markShader);
        markMaterial.SetVector(MarkAge, new Vector4(MarkFadeStart, MarkLifetime, 0f, 0f));
        markMesh = new Mesh { name = "Fading tire marks" };
        markMesh.MarkDynamic();
        // Store the vertices in world space so the marks stay on the track.
        var markObject = new GameObject("Track tire marks");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(markObject, gameObject.scene);
        markObject.AddComponent<MeshFilter>().sharedMesh = markMesh;
        var renderer = markObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = markMaterial;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        markLayer = markObject;
    }

    internal void UpdateContact(float slip, float speed, bool hardBrake, bool wet, LayerMask groundLayers,
        float reach, FourWheelDrive wheels, float cornerLoad)
    {
        if (speed < 3f) { Interrupt(); return; }
        float strength = Mathf.InverseLerp(.12f, .86f, slip);
        bool recovering = wasSliding && slip <= .16f;
        bool onRoad = false;
        float visibility = wet ? .68f : 1f;
        for (int i = 0; i < tires.Length; i++)
        {
            var smoke = tires[i];
            if (!smoke) return;
            if (!TryGetContact(i, wheels, groundLayers, reach, out var hit))
            {
                connected[i] = false;
                SetEmission(smoke, 0f, DrySmoke);
                continue;
            }
            bool loose = TrackSurfaceInfo.IsLoose(hit.Surface);
            smoke.transform.position = hit.Point + hit.Normal * .15f;
            onRoad |= !loose;
            if (loose)
            {
                connected[i] = false;
                bool gravel = hit.Surface == TrackSurface.Gravel;
                float dust = Mathf.InverseLerp(2f, 28f, speed);
                SetEmission(smoke, dust * (gravel ? 66f : 37f) * (wet ? .40f : 1f),
                    gravel ? Dust : GrassDust);
            }
            else
            {
                SetEmission(smoke, strength > 0f && !recovering ? Mathf.Lerp(7f, 72f, strength) : 0f,
                    wet ? WetSpray : DrySmoke);
                if (slip > .22f || hardBrake)
                    AddMark(i, hit, Mathf.Lerp(.45f, .96f, Mathf.Max(strength, hardBrake ? .42f : 0f)) * visibility, .13f);
                else if (hit.Surface == TrackSurface.Asphalt && !recovering && cornerLoad > .12f)
                {
                    // Gripping tires can leave a faint rubber trace without smoke or drift feedback.
                    float scrub = Mathf.InverseLerp(.025f, .28f, Mathf.Abs(hit.SidewaysSlip));
                    float opacity = Mathf.Lerp(.14f, .39f, cornerLoad) * Mathf.Lerp(.70f, 1f, scrub);
                    AddMark(i, hit, opacity * visibility, .36f);
                }
                else connected[i] = false;
                if (recovering)
                {
                    var puff = new ParticleSystem.EmitParams { startColor = GripPuff, startLifetime = .25f };
                    smoke.Emit(puff, 4);
                }
            }
        }
        if (!onRoad || recovering) wasSliding = false;
        else if (slip >= .30f) wasSliding = true;
    }

    private bool TryGetContact(int side, FourWheelDrive wheels, LayerMask layers, float reach, out TireContact contact)
    {
        contact = default;
        if (wheels != null)
        {
            if (!wheels.TryGetRearContact(side, out var hit, out var surface)) return false;
            contact.Surface = surface;
            contact.Point = hit.point;
            contact.Normal = hit.normal;
            contact.SidewaysSlip = hit.sidewaysSlip;
            return true;
        }

        Vector3 origin = transform.TransformPoint(anchors[side]) + Vector3.up * .9f;
        if (!FindContact(origin, Mathf.Min(reach, 1.7f), layers, out var probe)) return false;
        contact.Surface = TrackSurfaceInfo.AtRayHit(probe);
        contact.Point = probe.point;
        contact.Normal = probe.normal;
        return true;
    }

    private bool FindContact(Vector3 origin, float reach, LayerMask layers, out RaycastHit closest)
    {
        closest = default;
        float distance = reach;
        int count = Physics.RaycastNonAlloc(origin, Vector3.down, groundHits, reach, layers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var hit = groundHits[i];
            if (hit.collider == null || hit.distance >= distance ||
                hit.collider.attachedRigidbody != null || hit.normal.y < .64f) continue;
            distance = hit.distance;
            closest = hit;
        }
        return closest.collider;
    }

    private static void SetEmission(ParticleSystem smoke, float rate, Color color)
    {
        if (rate <= 0f)
        {
            if (smoke.isEmitting) smoke.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            return;
        }
        var main = smoke.main;
        main.startColor = color;
        var emission = smoke.emission;
        emission.rateOverTime = rate;
        if (!smoke.isEmitting) smoke.Play(false);
    }

    private void AddMark(int i, TireContact hit, float opacity, float minDistanceSquared)
    {
        if (!markMesh) return;
        Vector3 center = hit.Point + hit.Normal * .055f;
        Vector3 width = Vector3.ProjectOnPlane(transform.right, hit.Normal).normalized * halfMarkWidth;
        if (connected[i])
        {
            float distance = (center - (left[i] + right[i]) * .5f).sqrMagnitude;
            if (distance < minDistanceSquared) return;
            if (distance < 9f)
            {
                marks[markHead] = new Mark
                {
                    PreviousLeft = left[i], PreviousRight = right[i],
                    Left = center - width, Right = center + width,
                    Time = Time.time, Strength = opacity
                };
                markHead = (markHead + 1) % MarkCapacity;
                markCount = Mathf.Min(markCount + 1, MarkCapacity);
                markMeshDirty = true;
            }
        }
        connected[i] = true;
        left[i] = center - width;
        right[i] = center + width;
    }

    private void LateUpdate()
    {
        if (markCount == 0) return;
        float now = Time.time;
        markMaterial.SetFloat(MarkClock, now);
        while (markCount > 0 && now - marks[(markHead - markCount + MarkCapacity) % MarkCapacity].Time >= MarkLifetime)
        {
            markCount--;
            markMeshDirty = true;
        }
        if (!markMeshDirty) return;
        markMeshDirty = false;
        vertices.Clear(); colors.Clear(); uv.Clear(); indices.Clear();
        for (int i = 0; i < markCount; i++)
        {
            var mark = marks[(markHead - markCount + MarkCapacity + i) % MarkCapacity];
            int v = vertices.Count;
            vertices.Add(mark.PreviousLeft); vertices.Add(mark.PreviousRight);
            vertices.Add(mark.Left); vertices.Add(mark.Right);
            var uvLeft = new Vector2(0f, mark.Time);
            var uvRight = new Vector2(1f, mark.Time);
            uv.Add(uvLeft); uv.Add(uvRight); uv.Add(uvLeft); uv.Add(uvRight);
            var tint = new Color32(14, 12, 15, (byte)(255f * mark.Strength));
            for (int j = 0; j < 4; j++) colors.Add(tint);
            indices.Add(v); indices.Add(v + 2); indices.Add(v + 1);
            indices.Add(v + 1); indices.Add(v + 2); indices.Add(v + 3);
        }
        markMesh.Clear();
        markMesh.SetVertices(vertices);
        markMesh.SetColors(colors);
        markMesh.SetUVs(0, uv);
        markMesh.SetTriangles(indices, 0);
    }

    public void Interrupt()
    {
        wasSliding = false;
        for (int i = 0; i < tires.Length; i++)
        {
            connected[i] = false;
            if (tires[i]) SetEmission(tires[i], 0f, DrySmoke);
        }
    }

    public void Clear()
    {
        Interrupt();
        foreach (var smoke in tires)
            if (smoke && (smoke.isPlaying || smoke.particleCount > 0))
                smoke.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private void OnDisable()
    {
        Clear();
        markCount = 0;
        markMeshDirty = false;
        if (markMesh) markMesh.Clear();
    }

    private void OnDestroy()
    {
        if (material) Destroy(material);
        if (markLayer) Destroy(markLayer);
        if (markMesh) Destroy(markMesh);
        if (markMaterial) Destroy(markMaterial);
    }
}
