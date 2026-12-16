using System;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class AlderTrackOnlyImport : AssetPostprocessor
{
    private const string Folder = "Assets/Model/AlderTrackOnly/";
    private const string ModelPath = Folder + "Alder_Track.fbx";
    private const string TexturePath = Folder + "Alder_Asphalt.png";
    private const string ColliderName = "COL_Alder_Track";

    private void OnPreprocessModel()
    {
        if (assetPath != ModelPath) return;

        context.DependsOnSourceAsset(TexturePath);
        var importer = (ModelImporter)assetImporter;
        importer.addCollider = false;
        importer.importAnimation = false;
        importer.importCameras = false;
        importer.importLights = false;
        importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
    }

    private void OnPostprocessMaterial(Material material)
    {
        if (assetPath != ModelPath) return;

        if (material.HasProperty("_Glossiness"))
            material.SetFloat("_Glossiness", material.name == "Alder White Edge Paint" ? .25f : .10f);

        if (material.name != "Alder Asphalt") return;
        var asphalt = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
        if (asphalt == null) return;

        material.mainTexture = asphalt;
        material.color = Color.white;
    }

    private void OnPostprocessModel(GameObject root)
    {
        if (assetPath != ModelPath) return;

        foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.name != ColliderName) continue;

            var collider = filter.gameObject.AddComponent<MeshCollider>();
            collider.sharedMesh = filter.sharedMesh;
            collider.convex = false;
            Object.DestroyImmediate(filter.GetComponent<MeshRenderer>());
            Object.DestroyImmediate(filter);
        }
    }

    [MenuItem("Tools/Alder Circuit/Validate Track Only")]
    public static void ValidateImport()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (prefab == null) throw new InvalidOperationException("The track FBX could not be loaded.");

        var instance = Object.Instantiate(prefab);
        try
        {
            var colliders = instance.GetComponentsInChildren<MeshCollider>();
            if (colliders.Length != 1 || colliders[0].convex || colliders[0].sharedMesh == null)
                throw new InvalidOperationException("Expected one non-convex road MeshCollider.");

            var collider = colliders[0];
            Physics.SyncTransforms();
            var bounds = collider.bounds;
            if (bounds.size.x < 340f || bounds.size.x > 385f || bounds.size.y < 14f || bounds.size.y > 23f)
                throw new InvalidOperationException("Unexpected bounds or import scale: " + bounds.size);

            // The middle of the bottom straight is on the model's X=0 meridian.
            var frontZ = bounds.center.z - bounds.extents.z + 7f;
            var rearZ = bounds.center.z + bounds.extents.z - 7f;
            if (!HitsStartStraight(collider, frontZ) && !HitsStartStraight(collider, rearZ))
                throw new InvalidOperationException("The start straight failed the downward raycast.");

            Debug.Log("Track mesh and start-straight collision verified. Bounds " + bounds.size);
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }
    private static bool HitsStartStraight(MeshCollider collider, float z)
    {
        var bounds = collider.bounds;
        var ray = new Ray(new Vector3(0, bounds.max.y + 3f, z), Vector3.down);
        return collider.Raycast(ray, out var hit, bounds.size.y + 8f)
            && hit.normal.y > .97f && hit.point.y < bounds.min.y + 2f;
    }}
