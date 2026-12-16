using UnityEditor;
using UnityEngine;

public sealed class AlderCircuitImport : AssetPostprocessor
{
    private const string TrackPath = "Assets/Model/AlderCircuit/Alder_Circuit.fbx";
    private const string Folder = "Assets/Model/AlderCircuit/";

    private void OnPreprocessModel()
    {
        if (assetPath != TrackPath) return;

        foreach (string surface in new[] { "Asphalt", "Kerb", "Grass", "Gravel", "Barrier" })
            context.DependsOnSourceAsset(Folder + surface + ".physicMaterial");
        context.DependsOnSourceAsset(Folder + "Aggregate.png");

        var model = (ModelImporter)assetImporter;
        model.importCameras = false;
        model.importLights = false;
        model.importAnimation = false;
        model.addCollider = false;
        model.generateSecondaryUV = false;
        model.materialLocation = ModelImporterMaterialLocation.InPrefab;
    }

    private void OnPostprocessMaterial(Material material)
    {
        if (assetPath != TrackPath || !material.HasProperty("_Glossiness")) return;

        var name = material.name;
        bool asphalt = name.StartsWith("Asphalt");
        bool gravel = name.StartsWith("Gravel");
        bool grass = name.StartsWith("Grass");
        bool kerb = name.StartsWith("Kerb");
        bool glass = name.StartsWith("Glass");
        bool metal = name.StartsWith("Metal");
        material.SetFloat("_Glossiness", glass ? .78f : metal ? .48f : kerb ? .29f : asphalt ? .14f : .12f);
        if (material.HasProperty("_Metallic"))
            material.SetFloat("_Metallic", glass ? .38f : metal ? .48f : 0f);

        if ((asphalt || gravel || grass || kerb) && material.HasProperty("_DetailAlbedoMap"))
        {
            var aggregate = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "Aggregate.png");
            if (aggregate != null)
            {
                material.SetTexture("_DetailAlbedoMap", aggregate);
                material.EnableKeyword("_DETAIL_MULX2");
            }
        }
    }

    private void OnPostprocessModel(GameObject root)
    {
        if (assetPath != TrackPath) return;

        foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
        {
            string name = filter.gameObject.name;
            if (!name.StartsWith("COL_")) continue;

            var collider = filter.gameObject.AddComponent<MeshCollider>();
            collider.sharedMesh = filter.sharedMesh;
            var renderer = filter.GetComponent<MeshRenderer>();
            if (renderer != null) renderer.enabled = false;
            filter.gameObject.isStatic = true;

            string surface = name.StartsWith("COL_Asphalt") ? "Asphalt" :
                name.StartsWith("COL_Kerb") ? "Kerb" :
                name.StartsWith("COL_Grass") ? "Grass" :
                name.StartsWith("COL_Gravel") ? "Gravel" : "Barrier";
            var material = AssetDatabase.LoadAssetAtPath<PhysicMaterial>(Folder + surface + ".physicMaterial");
            if (material != null) collider.sharedMaterial = material;
        }
    }

    [MenuItem("Tools/Alder Circuit/Validate Import")]
    public static void ValidateImport()
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(TrackPath);
        if (model == null) throw new System.InvalidOperationException("Alder Circuit model is missing.");

        var instance = Object.Instantiate(model);
        try
        {
            int count = 0;
            var surfaces = new System.Collections.Generic.HashSet<string>();
            foreach (var collider in instance.GetComponentsInChildren<MeshCollider>())
            {
                if (collider.sharedMesh == null || collider.convex || collider.sharedMaterial == null)
                    throw new System.InvalidOperationException("Incomplete circuit collider: " + collider.name);

                count++;
                surfaces.Add(collider.sharedMaterial.name);
            }

            var spawn = instance.transform.Find("Spawn_Start");
            if (spawn == null || count < 14 || surfaces.Count != 5)
                throw new System.InvalidOperationException("The circuit spawn or surface colliders are missing.");

            Physics.SyncTransforms();
            var asphalt = instance.transform.Find("COL_Asphalt").GetComponent<MeshCollider>();
            var ray = new Ray(spawn.position + Vector3.up * 5f, Vector3.down);
            if (!asphalt.Raycast(ray, out var hit, 10f) || hit.normal.y < .9f)
                throw new System.InvalidOperationException("The spawn does not raycast onto the start straight.");

            var bounds = asphalt.bounds;
            if (bounds.size.x < 700f || bounds.size.z < 350f)
                throw new System.InvalidOperationException("The imported model has an unexpected scale.");

            Debug.Log($"Alder Circuit validated: {count} colliders, {surfaces.Count} physics materials, " +
                $"bounds {bounds.size}, start {spawn.position}, road clearance {hit.distance - 5f:F2} m.");
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }
}

