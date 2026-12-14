using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal class PlantStatsPanel
{
    public GameObject Root { get; }

    public PlantStatsPanel(Transform canvas, PlantGrowthManager growth, Action close)
    {
        Root = CreateRect("Plant Stats", canvas, Vector2.zero, Vector2.one).gameObject;
        Root.AddComponent<Image>().color = new Color32(29, 46, 37, 255);
        Root.SetActive(false);

        growth.plantNameText = AddText("Plant Name", Root.transform, 0.81f, 0.92f, 32);
        growth.stageText = AddText("Stage", Root.transform, 0.74f, 0.81f, 21);
        growth.growthText = AddText("Growth", Root.transform, 0.64f, 0.72f, 22);
        growth.growthBar = AddBar("Growth Bar", Root.transform, 0.61f, new Color32(138, 210, 125, 255));
        growth.waterText = AddText("Water", Root.transform, 0.52f, 0.60f, 22);
        growth.waterBar = AddBar("Water Bar", Root.transform, 0.49f, new Color32(112, 190, 234, 255));
        growth.timerText = AddText("Timer", Root.transform, 0.38f, 0.46f, 20);
        growth.feedbackText = AddText("Feedback", Root.transform, 0.28f, 0.38f, 19);

        growth.waterButton = AddButton("Water", Root.transform,
            new Vector2(0.24f, 0.16f), new Vector2(0.76f, 0.25f), growth.WaterPlant);
        growth.waterButton.interactable = false;
        growth.retryLoadButton = AddButton("Retry Loading", Root.transform,
            new Vector2(0.24f, 0.16f), new Vector2(0.76f, 0.25f), () => growth.LoadPlant(growth.selectedPlant));
        growth.retryLoadButton.gameObject.SetActive(false);
        AddButton("Back to My Plants", Root.transform,
            new Vector2(0.24f, 0.05f), new Vector2(0.76f, 0.13f), close);
    }

    public static GameObject AddWateringHUD(Transform scanner, Action water, Action recenter, Action back, out TMP_Text summary)
    {
        RectTransform root = CreateRect("Watering HUD", scanner, Vector2.zero, Vector2.one);
        RectTransform background = CreateRect("Watering Status", root,
            new Vector2(0.08f, 0.14f), new Vector2(0.92f, 0.26f));
        Image image = background.gameObject.AddComponent<Image>();
        image.color = new Color32(29, 46, 37, 230);
        image.raycastTarget = false;
        summary = AddText("Water and Growth", background, 0.04f, 0.96f, 20);
        AddButton("Water", root, new Vector2(0.05f, 0.05f), new Vector2(0.32f, 0.13f), water);
        AddButton("Recenter", root, new Vector2(0.365f, 0.05f), new Vector2(0.635f, 0.13f), recenter);
        AddButton("Plant Stats", root, new Vector2(0.68f, 0.05f), new Vector2(0.95f, 0.13f), back);
        root.gameObject.SetActive(false);
        return root.gameObject;
    }

    public static Button AddPagerButton(string title, Transform parent, float offsetX, Action click)
    {
        Vector2 center = new Vector2(0.5f, 0.5f);
        Button button = AddButton(title, parent, center, center, click);
        RectTransform rect = (RectTransform)button.transform;
        rect.sizeDelta = new Vector2(112f, 34f);
        rect.anchoredPosition = new Vector2(offsetX, 215f);
        return button;
    }

    public static Button AddButton(string title, Transform parent, Vector2 min, Vector2 max, Action click)
    {
        RectTransform rect = CreateRect(title, parent, min, max);
        Image background = rect.gameObject.AddComponent<Image>();
        background.color = new Color32(70, 104, 81, 255);
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = background;
        button.onClick.AddListener(() => click());

        RectTransform labelRect = CreateRect("Label", rect, Vector2.zero, Vector2.one);
        ConfigureText(labelRect, title, 21);
        return button;
    }

    private static TMP_Text AddText(string title, Transform parent, float bottom, float top, int size)
    {
        RectTransform rect = CreateRect(title, parent, new Vector2(0.08f, bottom), new Vector2(0.92f, top));
        return ConfigureText(rect, "", size);
    }

    private static TMP_Text ConfigureText(RectTransform rect, string value, int size)
    {
        TMP_Text label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.text = value;
        label.fontSize = size;
        label.enableAutoSizing = true;
        label.fontSizeMin = 12;
        label.fontSizeMax = size;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        return label;
    }

    private static Image AddBar(string title, Transform parent, float bottom, Color color)
    {
        RectTransform track = CreateRect(title, parent,
            new Vector2(0.12f, bottom), new Vector2(0.88f, bottom + 0.025f));
        track.gameObject.AddComponent<Image>().color = new Color32(68, 85, 76, 255);
        RectTransform fill = CreateRect("Fill", track, Vector2.zero, Vector2.one);
        Image image = fill.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        SetBar(image, 0);
        return image;
    }

    public static void SetBar(Image bar, float fraction)
    {
        bar.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(fraction), 1);
    }

    private static RectTransform CreateRect(string title, Transform parent, Vector2 min, Vector2 max)
    {
        GameObject child = new GameObject(title, typeof(RectTransform));
        child.layer = parent.gameObject.layer;
        RectTransform rect = (RectTransform)child.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return rect;
    }
}

