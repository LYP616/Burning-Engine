using System;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Shared by the grid. All markers are visual only and leave the lane colliders intact.
internal sealed class AlderPitDisplay : IDisposable
{
    private static readonly Color Ink = new Color32(15, 24, 35, 255);
    private static readonly Color Amber = new Color32(255, 198, 52, 255);
    private readonly AlderRaceHud hud;
    private readonly Transform root, tower;
    private readonly Transform[] flags, serviceBoards, numbers, tanks, wheels, tools;
    private readonly Mesh[] pads;
    private readonly GameObject oldGantry;
    private readonly Text lap;
    private int lastLap;

    internal AlderPitDisplay(AlderRaceHud race, Collider pavement, Vector2 axes, int count)
    {
        hud = race;
        root = new GameObject("Pit lane signs").transform;
        root.SetParent(race.transform, true);
        flags = new Transform[count];
        serviceBoards = new Transform[count];
        numbers = new Transform[count];
        pads = new Mesh[count];
        tanks = new Transform[count];
        wheels = new Transform[count];
        tools = new Transform[count];

        // Reuse the baked pylon mount, swallowtail mesh and wrench artwork.
        var original = race.MaintenanceFlag;
        var mast = original ? original.transform.Find("Mount") : null;
        var banner = original ? original.transform.Find("Swallowtail") : null;
        var wrench = original ? original.GetComponentInChildren<SpriteRenderer>(true) : null;
        var anchor = mast ? mast.position : new Vector3(-86f * axes.x, 29f, -76f * axes.y);
        tower = Board("Pit tower", anchor + Vector3.up * 3f);
        Block(tower, "Frame", 0, 0, 181, 114, Amber);
        Block(tower, "Board", 0, 0, 174, 107, Ink);
        Label(tower, "PIT", 0, 25, 57, Amber);
        lap = Label(tower, "", 0, -25, 43, Color.white);

        // The old single-bay sign cuts through the new through lane and obscures bays 2–4.
        // Keep the separate start/finish gantry above the main straight.
        oldGantry = GameObject.Find("SM_Paddock_StartGantry208");
        if (oldGantry) oldGantry.SetActive(false);

        for (int i = 0; i < count; i++)
        {
            Color paint = LobbyVehicleSwitcher.RaceColor(i);
            flags[i] = Flag(i, paint, banner);
            Vector2 bay = AlderPitLayout.Bay(i);
            var ray = new Ray(new Vector3(bay.x * axes.x, 40f, bay.y * axes.y), Vector3.down);
            if (!pavement.Raycast(ray, out var hit, 45f)) continue;
            // The garage apron tilts toward the exit. Fit each marking to its own surface.
            if (banner)
            {
                var box = new GameObject("Pit box " + (i + 1), typeof(MeshFilter), typeof(MeshRenderer));
                box.transform.SetParent(root, false);
                pads[i] = AlderPitMarking.Project(pavement, hit.point, axes);
                box.GetComponent<MeshFilter>().sharedMesh = pads[i];
                Paint(box.GetComponent<MeshRenderer>(), banner, paint);
            }
            serviceBoards[i] = Board("Pit crew " + (i + 1), hit.point + Vector3.up * 8f);
            numbers[i] = Block(serviceBoards[i], "Bay number", 0, 0, 118, 41, Ink);
            Block(numbers[i], "Paint", 0, 0, 112, 35, paint);
            Label(numbers[i], (i + 1).ToString("00"), 0, 0, 36, Ink);
            BuildServiceSigns(i, wrench ? wrench.sprite : null);
        }
    }

    private static void Paint(MeshRenderer renderer, Transform banner, Color paint)
    {
        renderer.sharedMaterials = banner.GetComponent<MeshRenderer>().sharedMaterials;
        var properties = new MaterialPropertyBlock();
        properties.SetColor("_Color", Ink);
        renderer.SetPropertyBlock(properties, 0);
        properties.SetColor("_Color", paint);
        renderer.SetPropertyBlock(properties, 1);
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private Transform Board(string name, Vector3 position)
    {
        var board = new GameObject(name, typeof(RectTransform), typeof(Canvas));
        board.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        board.transform.SetParent(root, false);
        board.transform.localScale = Vector3.one * .1f;
        board.transform.position = position;
        return board.transform;
    }

    private static RectTransform Block(Transform parent, string name, float x, float y, float w, float h, Color color)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.raycastTarget = false;
        image.color = color;
        var rect = image.rectTransform;
        rect.SetParent(parent, false);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(w, h);
        return rect;
    }

    private static Text Label(Transform parent, string title, float x, float y, int size, Color color)
    {
        var label = new GameObject("Label", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        label.rectTransform.SetParent(parent, false);
        label.rectTransform.anchoredPosition = new Vector2(x, y);
        label.rectTransform.sizeDelta = new Vector2(175, 80);
        label.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        label.fontSize = size;
        label.fontStyle = FontStyle.Bold;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = color;
        label.raycastTarget = false;
        label.text = title;
        return label;
    }

    private Transform Flag(int index, Color paint, Transform banner)
    {
        int side = index % 2 == 0 ? -1 : 1;
        var flag = new GameObject("Pit flag " + (index + 1), typeof(RectTransform)).transform;
        flag.SetParent(tower, false);
        flag.localPosition = new Vector3(side * 155f, 29f - index / 2 * 58f, 0);
        if (banner)
        {
            var cloth = new GameObject("Pennant", typeof(MeshFilter), typeof(MeshRenderer));
            cloth.transform.SetParent(flag, false);
            cloth.transform.localPosition = Vector3.forward;
            cloth.transform.localScale = new Vector3(side * 13f, 12f, 1f);
            cloth.GetComponent<MeshFilter>().sharedMesh = banner.GetComponent<MeshFilter>().sharedMesh;
            Paint(cloth.GetComponent<MeshRenderer>(), banner, paint);
        }
        else Block(flag, "Pennant", 0, 0, 126, 54, paint);
        Label(flag, "PIT " + (index + 1), -side * 5f, 0, 36, Ink);
        flag.gameObject.SetActive(false);
        return flag;
    }

    private void BuildServiceSigns(int i, Sprite wrench)
    {
        var board = serviceBoards[i];
        var fuel = Block(board, "Refuel", -48, 0, 44, 44, Ink);
        Block(fuel, "Cap", -7, 16, 10, 4, Color.white);
        Block(fuel, "Tank", 0, -2, 26, 30, Color.white);
        Block(fuel, "Gauge", 0, -2, 20, 24, Ink);
        var fill = Block(fuel, "Fuel", 0, -14, 20, 24, Amber);
        fill.pivot = new Vector2(.5f, 0f);
        tanks[i] = fill;

        var tire = Block(board, "Change tires", 0, 0, 44, 44, Ink);
        var wheel = Block(tire, "Hub", 0, 0, 8, 8, Amber);
        for (int j = 0; j < 6; j++)
        {
            var angle = Quaternion.Euler(0, 0, j * 60);
            var spoke = Block(wheel, "Spoke", 0, 0, 3, 10, Color.white);
            spoke.localPosition = angle * Vector3.up * 9f;
            spoke.localRotation = angle;
            var tread = Block(wheel, "Tread", 0, 0, 15, 4, Amber);
            tread.localPosition = angle * Vector3.up * 16f;
            tread.localRotation = angle;
        }
        wheels[i] = wheel;

        var repair = Block(board, "Repair", 48, 0, 44, 44, Ink);
        var tool = Block(repair, "Wrench", 0, 0, 36, 36, Color.white);
        if (wrench) tool.GetComponent<Image>().sprite = wrench;
        else
        {
            tool.sizeDelta = new Vector2(6, 30);
            Block(tool, "Head", 0, 12, 19, 7, Amber);
        }
        tools[i] = tool;
        fuel.gameObject.SetActive(false);
        tire.gameObject.SetActive(false);
        repair.gameObject.SetActive(false);
    }

    internal void Animate(int driver, MaintenanceAlert service, float progress)
    {
        if (!serviceBoards[driver]) return;
        var part = service == MaintenanceAlert.Fuel ? tanks[driver] :
            service == MaintenanceAlert.Tyres ? wheels[driver] : tools[driver];
        part.parent.gameObject.SetActive(progress < .99999f);
        if (service == MaintenanceAlert.Fuel) part.localScale = new Vector3(1, progress, 1);
        else if (service == MaintenanceAlert.Tyres) part.localRotation = Quaternion.Euler(0, 0, -720f * progress);
        else part.localRotation = Quaternion.Euler(0, 0, 30f + 35f * Mathf.Sin(progress * Mathf.PI * 12f));
    }

    internal void Refresh(CarController[] drivers, bool started)
    {
        var camera = Camera.main;
        if (camera) tower.rotation = camera.transform.rotation;
        int current = Mathf.Min(hud.TotalLaps, hud.TotalLaps - hud.RemainingLaps + 1);
        if (current != lastLap)
        {
            lastLap = current;
            lap.text = $"{current:00} / {hud.TotalLaps:00}";
        }
        for (int i = 0; i < flags.Length; i++)
        {
            if (serviceBoards[i])
            {
                if (camera) serviceBoards[i].rotation = camera.transform.rotation;
                var busy = tanks[i].parent.gameObject.activeSelf || wheels[i].parent.gameObject.activeSelf ||
                    tools[i].parent.gameObject.activeSelf;
                if (numbers[i].gameObject.activeSelf == busy) numbers[i].gameObject.SetActive(!busy);
            }
            bool raised = started && !drivers[i].HasFinishedRace && drivers[i].ConditionAlerts != MaintenanceAlert.None;
            if (flags[i].gameObject.activeSelf != raised) flags[i].gameObject.SetActive(raised);
            if (raised) flags[i].localRotation = Quaternion.Euler(0, 0, Mathf.Sin(Time.time * 5f + i) * 2f);
        }
    }

    public void Dispose()
    {
        foreach (var pad in pads) if (pad) Object.Destroy(pad);
        if (oldGantry) oldGantry.SetActive(true);
        if (root) Object.Destroy(root.gameObject);
    }
}
