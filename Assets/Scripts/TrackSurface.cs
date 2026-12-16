using System.Runtime.CompilerServices;
using UnityEngine;

internal enum TrackSurface { Other, Asphalt, Kerb, Grass, Gravel }

internal static class TrackSurfaceInfo
{
    // The imported terrain uses one MeshCollider. Its sand is assigned by triangle
    // material, not by collider, so preserve the seamless collision mesh.
    private sealed class TerrainSlots
    {
        private readonly int[] limits;
        private readonly bool[] gravel;

        internal TerrainSlots(Collider collider)
        {
            if (!(collider is MeshCollider meshCollider) ||
                !collider.TryGetComponent<MeshFilter>(out var filter) ||
                !collider.TryGetComponent<MeshRenderer>(out var renderer) ||
                !filter.sharedMesh || filter.sharedMesh != meshCollider.sharedMesh) return;
            var mesh = filter.sharedMesh;
            var materials = renderer.sharedMaterials;
            limits = new int[mesh.subMeshCount];
            gravel = new bool[limits.Length];
            int end = 0;
            for (int i = 0; i < limits.Length; i++)
            {
                end += (int)mesh.GetIndexCount(i) / 3;
                limits[i] = end;
                gravel[i] = i < materials.Length && materials[i] &&
                    materials[i].name.StartsWith("M_Terrain_RunoffSand", System.StringComparison.Ordinal);
                HasGravel |= gravel[i];
            }
        }

        internal bool HasGravel { get; }

        internal bool IsGravel(int triangle)
        {
            if (!HasGravel || triangle < 0) return false;
            for (int i = 0; i < limits.Length; i++)
                if (triangle < limits[i]) return gravel[i];
            return false;
        }
    }

    private static readonly ConditionalWeakTable<Collider, TerrainSlots> Slots =
        new ConditionalWeakTable<Collider, TerrainSlots>();

    internal static TrackSurface MaterialOf(Collider collider)
    {
        var material = collider ? collider.sharedMaterial : null;
        switch (material ? material.name : "")
        {
            case "Asphalt": return TrackSurface.Asphalt;
            case "Kerb": return TrackSurface.Kerb;
            case "Grass": return TrackSurface.Grass;
            case "Gravel": return TrackSurface.Gravel;
            default: return TrackSurface.Other;
        }
    }

    internal static TrackSurface AtRayHit(RaycastHit hit)
    {
        var surface = MaterialOf(hit.collider);
        if (surface == TrackSurface.Grass && hit.triangleIndex >= 0 &&
            Slots.GetValue(hit.collider, CreateSlots).IsGravel(hit.triangleIndex)) return TrackSurface.Gravel;
        return surface;
    }

    internal static TrackSurface AtWheelHit(WheelHit hit)
    {
        var surface = MaterialOf(hit.collider);
        if (surface == TrackSurface.Grass && Slots.GetValue(hit.collider, CreateSlots).HasGravel &&
            hit.collider.Raycast(new Ray(hit.point + Vector3.up * .35f, Vector3.down), out var probe, .7f) &&
            AtRayHit(probe) == TrackSurface.Gravel) return TrackSurface.Gravel;
        return surface;
    }

    private static TerrainSlots CreateSlots(Collider collider) => new TerrainSlots(collider);

    internal static bool IsRoad(TrackSurface surface) => surface == TrackSurface.Asphalt || surface == TrackSurface.Kerb;
    internal static bool IsLoose(TrackSurface surface) => surface == TrackSurface.Grass || surface == TrackSurface.Gravel;
    internal static float Grip(TrackSurface surface)
    {
        switch (surface)
        {
            case TrackSurface.Asphalt: return 1f;
            case TrackSurface.Kerb: return .91f;
            case TrackSurface.Grass: return .65f;
            case TrackSurface.Gravel: return .48f;
            default: return .57f;
        }
    }

    // Grass limits the engine to 60% of road speed. Keep rolling drag modest so
    // a car on all four wheels can actually approach that limit.
    internal static float Resistance(TrackSurface surface) =>
        surface == TrackSurface.Gravel ? .72f : surface == TrackSurface.Grass ? .15f : 0f;

    internal static float SpeedPenalty(TrackSurface surface) =>
        IsLoose(surface) ? .40f : 0f;

    internal static float GradeSpeedFactor(Vector3 normal, Vector3 forward)
    {
        // A climbing car points against the horizontal component of the normal.
        // Project onto the world plane since wheel-driven cars pitch with the road.
        float downhill = Vector3.Dot(normal, Vector3.ProjectOnPlane(forward, Vector3.up).normalized);
        return 1f + Mathf.Clamp(downhill, -.08f, .08f);
    }

    internal static float BankGripFactor(Vector3 normal, Vector3 right, float steering)
    {
        // Only credit the component that pushes into the turn. Ignore small
        // crossfalls on the straights and fade out while countersteering.
        float bank = Vector3.Dot(normal, Vector3.ProjectOnPlane(right, Vector3.up).normalized);
        float support = Mathf.InverseLerp(.03f, .19f, bank * Mathf.Sign(steering));
        return 1f + .15f * support * Mathf.Clamp01(Mathf.Abs(steering) * 3f);
    }
}
