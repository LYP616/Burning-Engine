using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static partial class BuildCanvasUI
{
    public static void BakeRaceSettings()
    {
        font=Resources.GetBuiltinResource<Font>("Arial.ttf");
        foreach(var sceneName in new[]{"AlderIntegrated","GameScene"})
        {
            var scene=EditorSceneManager.OpenScene("Assets/Scenes/"+sceneName+".unity");
            var hud = GameObject.Find("CanvasUI").transform.Find("RaceHud");
            BuildSpeedReadout(hud.GetComponent<RaceHudController>());
            MountDesktopControlHint(hud);
            EditorSceneManager.SaveScene(scene);
        }
    }

    private static void MountDesktopControlHint(Transform hud)
    {
        if (hud.GetComponentInChildren<DesktopControlHint>(true)) return;
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/UI/Prefabs/DesktopControlHint.prefab");
        if (prefab) PrefabUtility.InstantiatePrefab(prefab, hud);
    }

    private static void BuildSpeedReadout(RaceHudController hud)
    {
        if(hud.transform.Find("SpeedReadout")) return;
        var box=HudGroup("SpeedReadout",hud.transform,new Vector2(1,0),new Vector2(1,0),new Vector2(-40,75),238,64);
        Panel("Background",box,new Color32(24,39,54,230),0,0,238,64);
        var speed=Label("000",box,12,0,120,64,45,Ink);
        Label("km/h",box,135,0,96,64,27,Muted);
        var so=new SerializedObject(hud);
        so.FindProperty("speedText").objectReferenceValue=speed;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

}
