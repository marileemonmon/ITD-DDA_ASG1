using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal class PlantStatsPanel
{
    private readonly struct Palette
    {
        public readonly Color background;
        public readonly Color button;
        public readonly Color growth;
        public readonly Color water;

        public Palette(uint background, uint button, uint growth, uint water)
        {
            this.background = RGB(background);
            this.button = RGB(button);
            this.growth = RGB(growth);
            this.water = RGB(water);
        }
    }

    private static readonly Palette FicusPalette = new Palette(0xFFF0DD, 0xEC9AAD, 0x8E66A5, 0xA480BF);

    private static Sprite roundedSprite;
    private static readonly Color Ink = RGB(0x302A27);
    private static readonly Color MutedInk = RGB(0x62564D);

    private readonly Image background;
    private readonly Image stageBadge;
    private readonly Image metricsCard;
    private readonly Image fertiliserCard;
    private readonly TMP_Text waterLabel;
    private readonly TMP_Text retryLabel;
    private readonly Image growthFill;
    private readonly Image waterFill;
    private readonly Button backButton;
    private readonly Button careNoteButton;
    private readonly TMP_Text careNoteLabel;
    private readonly Button fertiliserChoiceButton;
    private readonly Button fertiliserApplyButton;
    private readonly TMP_Text fertiliserChoiceLabel;
    private readonly TMP_Text currentFertiliserLabel;

    public GameObject Root { get; }

    public PlantStatsPanel(Transform canvas, PlantGrowthManager growth, Action close, Action changeFertiliser, Action applyFertiliser)
    {
        Root = CreateRect("Plant Stats", canvas, Vector2.zero, Vector2.one).gameObject;
        background = Root.AddComponent<Image>();
        Texture2D frame = Resources.Load<Texture2D>("PlantStatsFloralFrame");
        if (frame != null)
        {
            RectTransform frameRect = CreateRect("Floral Border", Root.transform, Vector2.zero, Vector2.one);
            RawImage artwork = frameRect.gameObject.AddComponent<RawImage>();
            artwork.texture = frame;
            artwork.raycastTarget = false;
        }
        Root.SetActive(false);

        growth.plantNameText = AddText("Plant Name", Root.transform, 0.792f, 0.892f, 38);
        growth.plantNameText.fontStyle = FontStyles.Bold;
        growth.plantNameText.color = Ink;

        stageBadge = AddSurface("Stage Badge", Root.transform, new Vector2(0.26f, 0.735f), new Vector2(0.74f, 0.782f));
        growth.stageText = AddText("Stage", stageBadge.transform, 0.06f, 0.94f, 17);
        growth.stageText.fontStyle = FontStyles.Bold;
        growth.stageText.color = Ink;

        metricsCard = AddSurface("Plant Progress", Root.transform, new Vector2(0.075f, 0.455f), new Vector2(0.925f, 0.71f));
        growth.growthText = AddStatText("Growth", metricsCard.transform, 0.73f, 0.96f, 23, Ink);
        growthFill = growth.growthBar = AddBar("Growth Bar", metricsCard.transform, 0.64f, FicusPalette.growth);
        growth.waterText = AddStatText("Water", metricsCard.transform, 0.36f, 0.58f, 23, Ink);
        waterFill = growth.waterBar = AddBar("Water Bar", metricsCard.transform, 0.27f, FicusPalette.water);
        growth.timerText = AddStatText("Timer", metricsCard.transform, 0.055f, 0.22f, 17, MutedInk);

        fertiliserCard = AddSurface("Fertiliser Card", Root.transform, new Vector2(0.075f, 0.295f), new Vector2(0.925f, 0.435f));
        currentFertiliserLabel = AddStatText("Current Fertiliser", fertiliserCard.transform, 0.59f, 0.94f, 19, Ink);
        fertiliserChoiceButton = AddStatsButton("Fertiliser", fertiliserCard.transform,
            new Vector2(0.07f, 0.12f), new Vector2(0.55f, 0.55f), changeFertiliser, out fertiliserChoiceLabel);
        fertiliserChoiceLabel.alignment = TextAlignmentOptions.MidlineLeft;
        fertiliserApplyButton = AddStatsButton("Apply in AR", fertiliserCard.transform,
            new Vector2(0.58f, 0.12f), new Vector2(0.93f, 0.55f), applyFertiliser, out _);

        growth.feedbackText = AddText("Feedback", Root.transform, 0.235f, 0.283f, 16);
        growth.feedbackText.color = MutedInk;
        growth.waterButton = AddStatsButton("Water Plant", Root.transform,
            new Vector2(0.075f, 0.159f), new Vector2(0.925f, 0.223f), growth.WaterPlant, out waterLabel);
        growth.waterButton.interactable = false;
        growth.retryLoadButton = AddStatsButton("Retry Loading", Root.transform,
            new Vector2(0.075f, 0.159f), new Vector2(0.925f, 0.223f), () => growth.LoadPlant(growth.selectedPlant), out retryLabel);
        growth.retryLoadButton.gameObject.SetActive(false);
        backButton = AddStatsButton("Back to My Plants", Root.transform,
            new Vector2(0.075f, 0.091f), new Vector2(0.60f, 0.143f), close, out _);

        RectTransform noteOverlay = CreateRect("Care Note", Root.transform, Vector2.zero, Vector2.one);
        Image shade = noteOverlay.gameObject.AddComponent<Image>();
        shade.color = new Color32(35, 36, 29, 175);
        Image noteCard = AddSurface("Note Card", noteOverlay, new Vector2(0.09f, 0.32f), new Vector2(0.91f, 0.68f));
        noteCard.color = RGB(0xFFF8EC);
        TMP_Text noteHeading = AddText("Care Note Heading", noteCard.transform, 0.78f, 0.96f, 25);
        noteHeading.text = "Care note";
        noteHeading.color = Ink;
        careNoteLabel = AddText("Care Note Text", noteCard.transform, 0.26f, 0.77f, 19);
        careNoteLabel.richText = false;
        careNoteLabel.color = Ink;
        AddStatsButton("Close", noteCard.transform, new Vector2(0.21f, 0.06f), new Vector2(0.79f, 0.23f),
            () => noteOverlay.gameObject.SetActive(false), out _).targetGraphic.color = RGB(0xDCE6D1);
        noteOverlay.gameObject.SetActive(false);

        careNoteButton = AddStatsButton("Care Note", Root.transform, new Vector2(0.62f, 0.091f), new Vector2(0.925f, 0.143f),
            () =>
            {
                noteOverlay.SetAsLastSibling();
                noteOverlay.gameObject.SetActive(true);
            }, out _);
        SetCareNote("");
        growth.CareNoteChanged += SetCareNote;

        ApplyPalette(FicusPalette, growth);
    }

    private void SetCareNote(string note)
    {
        careNoteLabel.text = string.IsNullOrWhiteSpace(note) ? "Add a note in My garden on the Little Roots website." : note;
    }

    public void SetFertiliser(string current, string choice, bool ready)
    {
        currentFertiliserLabel.text = "Fertiliser: " + (string.IsNullOrEmpty(current) ? "None" : current);
        fertiliserChoiceLabel.text = choice + "  ›";
        fertiliserChoiceButton.interactable = ready;
        fertiliserApplyButton.interactable = ready && current != choice;
    }

    public void ApplyPlantTheme(PlantData plant, PlantGrowthManager growth)
    {
        Palette palette = plant.plantID switch
        {
            "aloe_vera" => new Palette(0xEFF5E3, 0xB3CE9B, 0x66834C, 0x539082),
            "daisy" => new Palette(0xFFF6DB, 0xF3CA77, 0xA97528, 0x628C9D),
            "echeveria" => new Palette(0xE8F4EF, 0xA5CFBE, 0x527F6C, 0x538A9C),
            "purple_angelonia" => new Palette(0xF3EAF8, 0xD8B6E9, 0x8154A1, 0x746BAA),
            "Stringy Stonecrop" => new Palette(0xF3F4DD, 0xD2D891, 0x738543, 0x598B7C),
            _ => FicusPalette
        };

        ApplyPalette(palette, growth);
    }

    private void ApplyPalette(Palette palette, PlantGrowthManager growth)
    {
        background.color = palette.background;
        stageBadge.color = Color.Lerp(palette.button, Color.white, 0.52f);
        metricsCard.color = Color.Lerp(palette.background, Color.white, 0.73f);
        fertiliserCard.color = Color.Lerp(palette.background, Color.white, 0.62f);
        ApplyBarColor(growthFill, palette.growth);
        ApplyBarColor(waterFill, palette.water);

        Color primary = Color.Lerp(palette.growth, RGB(0x272A25), 0.52f);
        growth.waterButton.targetGraphic.color = primary;
        growth.retryLoadButton.targetGraphic.color = primary;
        waterLabel.color = Color.white;
        retryLabel.color = Color.white;
        backButton.targetGraphic.color = Color.Lerp(palette.background, Color.white, 0.7f);
        careNoteButton.targetGraphic.color = backButton.targetGraphic.color;
        fertiliserChoiceButton.targetGraphic.color = Color.Lerp(palette.button, Color.white, 0.68f);
        fertiliserApplyButton.targetGraphic.color = palette.button;
    }

    private static void ApplyBarColor(Image fill, Color color)
    {
        fill.color = color;
        fill.transform.parent.GetComponent<Image>().color = Color.Lerp(color, Color.white, 0.77f);
    }

    private static Color32 RGB(uint hex)
    {
        return new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255);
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
        rect.sizeDelta = new Vector2(74f, 28f);
        rect.anchoredPosition = new Vector2(offsetX, -260f);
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

    private static TMP_Text AddStatText(string title, Transform parent, float bottom, float top, int size, Color color)
    {
        TMP_Text label = AddText(title, parent, bottom, top, size);
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.color = color;
        return label;
    }

    private static Button AddStatsButton(string title, Transform parent, Vector2 min, Vector2 max, Action click, out TMP_Text label)
    {
        Button button = AddButton(title, parent, min, max, click);
        SetRounded((Image)button.targetGraphic);

        label = button.GetComponentInChildren<TMP_Text>(true);
        label.color = Ink;
        label.fontStyle = FontStyles.Bold;
        label.fontSizeMax = 19;
        label.margin = new Vector4(9, 0, 9, 0);
        return button;
    }

    private static Image AddSurface(string title, Transform parent, Vector2 min, Vector2 max)
    {
        Image surface = CreateRect(title, parent, min, max).gameObject.AddComponent<Image>();
        SetRounded(surface);
        surface.raycastTarget = false;
        return surface;
    }

    private static void SetRounded(Image image)
    {
        if (roundedSprite == null)
        {
            const int size = 32;
            const int radius = 13;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.name = "Plant Stats Rounded Shape";
            texture.wrapMode = TextureWrapMode.Clamp;
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0, Mathf.Abs(x + 0.5f - size * 0.5f) - (size * 0.5f - radius));
                    float dy = Mathf.Max(0, Mathf.Abs(y + 0.5f - size * 0.5f) - (size * 0.5f - radius));
                    byte alpha = (byte)(255 * Mathf.Clamp01(radius + 0.5f - Mathf.Sqrt(dx * dx + dy * dy)));
                    pixels[y * size + x] = new Color32(255, 255, 255, alpha);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            roundedSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f),
                100, 0, SpriteMeshType.FullRect, Vector4.one * radius);
        }

        image.sprite = roundedSprite;
        image.type = Image.Type.Sliced;
    }

    private static Image AddBar(string title, Transform parent, float bottom, Color color)
    {
        Image track = AddSurface(title, parent, new Vector2(0.08f, bottom), new Vector2(0.92f, bottom + 0.066f));
        Image image = AddSurface("Fill", track.transform, Vector2.zero, Vector2.one);
        image.color = color;
        image.raycastTarget = false;
        SetBar(image, 0);
        return image;
    }

    public static void SetBar(Image bar, float fraction)
    {
        float value = Mathf.Clamp01(fraction);
        bar.enabled = value > 0;
        bar.rectTransform.anchorMax = new Vector2(value, 1);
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

