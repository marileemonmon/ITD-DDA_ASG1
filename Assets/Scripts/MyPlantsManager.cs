using System;
using System.Collections.Generic;
using Firebase.Auth;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MyPlantsManager : MonoBehaviour
{
    [Serializable]
    public class PlantSlot
    {
        public GameObject plant;
        public Image plantImage;
        public TMP_Text progressText;
        public Image progressBarFill;
        [NonSerialized] public PlantData data;
    }

    [Serializable]
    private class Collection
    {
        public List<string> plantIDs = new List<string>();
    }

    public PlantSlot[] slots;

    [SerializeField] private GameObject arScanPage;
    [SerializeField] private ImageTracker imageTracker;

    private GameObject plantsPage;
    private GameObject wateringHUD;
    private TMP_Text wateringSummary;
    private PlantData wateringPlant;
    private bool waitingForMarker;

    private readonly List<PlantData> plants = new List<PlantData>();
    private readonly Dictionary<string, Vector2> progress = new Dictionary<string, Vector2>();
    private PlantGrowthManager growth;
    private PlantStatsPanel stats;
    private FirebaseAuth auth;
    private string userID;
    private Button previousButton;
    private Button nextButton;
    private int page;

    private void Start()
    {
        growth = PlantGrowthManager.instance;
        if (growth == null || slots == null || slots.Length == 0)
        {
            return;
        }

        Canvas canvas = GetComponentInParent<Canvas>();
        if (arScanPage == null)
        {
            arScanPage = canvas.transform.Find("ARScanPage")?.gameObject;
        }

        if (imageTracker == null)
        {
            imageTracker = FindFirstObjectByType<ImageTracker>(FindObjectsInactive.Include);
        }

        stats = new PlantStatsPanel(canvas.transform, growth, CloseStats);
        growth.ProgressChanged += ShowProgress;
        growth.Watered += ShowARWatering;

        foreach (PlantSlot slot in slots)
        {
            Image image = slot.plantImage;
            Button button = slot.plant.GetComponent<Button>();
            if (button == null)
            {
                button = slot.plant.AddComponent<Button>();
            }

            image.raycastTarget = true;
            button.targetGraphic = image;
            button.onClick.AddListener(() => OpenStats(slot.data));
        }

        Transform pageRoot = slots[0].plant.transform.parent;
        plantsPage = pageRoot.gameObject;
        if (arScanPage != null && imageTracker != null)
        {
            wateringHUD = PlantStatsPanel.AddWateringHUD(arScanPage.transform, growth.WaterPlant, RecenterPlant, ReturnToStats, out wateringSummary);
        }
        previousButton = PlantStatsPanel.AddPagerButton("Previous", pageRoot, -64f, () => ChangePage(-1));
        nextButton = PlantStatsPanel.AddPagerButton("Next", pageRoot, 64f, () => ChangePage(1));

        auth = FirebaseAuth.DefaultInstance;
        auth.StateChanged += OnAuthChanged;
        RefreshAccount();
    }

    private void OnDestroy()
    {
        if (auth != null)
        {
            auth.StateChanged -= OnAuthChanged;
        }

        if (growth != null)
        {
            growth.ProgressChanged -= ShowProgress;
            growth.Watered -= ShowARWatering;
        }
    }

    private void OnAuthChanged(object sender, EventArgs args)
    {
        if (this != null)
        {
            RefreshAccount();
        }
    }

    private void RefreshAccount()
    {
        string currentUserID = auth.CurrentUser?.UserId;
        if (currentUserID != userID)
        {
            EndWateringView();
            growth.ClearPlant();
            CloseStats();
            userID = currentUserID;
            plants.Clear();
            progress.Clear();
            page = 0;

            if (userID != null)
            {
                string saved = PlayerPrefs.GetString(CollectionKey(), "");
                if (!string.IsNullOrEmpty(saved))
                {
                    Collection collection = JsonUtility.FromJson<Collection>(saved);
                    if (collection?.plantIDs != null)
                    {
                        foreach (string id in collection.plantIDs)
                        {
                            PlantData plant = growth.FindPlant(id);
                            if (plant != null && !ContainsPlant(id))
                            {
                                plants.Add(plant);
                            }
                        }
                    }
                }
            }
        }

        RefreshCards();
    }

    public void AddPlant(PlantData plant)
    {
        if (auth == null || plant == null || string.IsNullOrEmpty(plant.plantID))
        {
            return;
        }

        RefreshAccount();
        if (userID == null || ContainsPlant(plant.plantID))
        {
            return;
        }

        plants.Add(plant);
        Collection collection = new Collection();
        foreach (PlantData item in plants)
        {
            collection.plantIDs.Add(item.plantID);
        }

        PlayerPrefs.SetString(CollectionKey(), JsonUtility.ToJson(collection));
        PlayerPrefs.Save();
        page = (plants.Count - 1) / slots.Length;
        RefreshCards();
    }

    private bool ContainsPlant(string id)
    {
        return plants.Exists(plant => plant.plantID == id);
    }

    private string CollectionKey()
    {
        return "ScannedPlants_" + userID;
    }

    private void ChangePage(int offset)
    {
        page += offset;
        RefreshCards();
    }

    private void RefreshCards()
    {
        for (int i = 0; i < slots.Length; i++)
        {
            PlantSlot slot = slots[i];
            int index = page * slots.Length + i;
            slot.data = index < plants.Count ? plants[index] : null;
            slot.plant.SetActive(slot.data != null);
            if (slot.data != null)
            {
                slot.plantImage.sprite = slot.data.plantImage;
                UpdateCard(slot);
            }
        }

        previousButton.gameObject.SetActive(page > 0);
        nextButton.gameObject.SetActive((page + 1) * slots.Length < plants.Count);
    }

    private void OpenStats(PlantData plant)
    {
        if (plant == null)
        {
            return;
        }

        stats.Root.transform.SetAsLastSibling();
        stats.Root.SetActive(true);
        growth.LoadPlant(plant);
    }

    private void CloseStats()
    {
        if (stats.Root.activeSelf)
        {
            growth.SavePlantProgress();
            stats.Root.SetActive(false);
        }
    }

    private void ShowARWatering(PlantData plant)
    {
        if (wateringHUD == null || (!stats.Root.activeSelf && !wateringHUD.activeInHierarchy))
        {
            return;
        }

        wateringPlant = plant;
        waitingForMarker = true;
        stats.Root.SetActive(false);
        plantsPage.SetActive(false);
        wateringHUD.SetActive(true);
        arScanPage.transform.SetAsLastSibling();
        arScanPage.SetActive(true);
        UpdateWateringSummary();
    }

    private void LateUpdate()
    {
        if (wateringPlant == null)
        {
            return;
        }

        if (!arScanPage.activeInHierarchy)
        {
            EndWateringView();
            return;
        }

        if (waitingForMarker && imageTracker.TryPlayWaterEffect(wateringPlant.plantID))
        {
            waitingForMarker = false;
        }

        UpdateWateringSummary();
    }

    private void UpdateWateringSummary()
    {
        string status = waitingForMarker ? "Point your camera at " + wateringPlant.plantName : wateringPlant.plantName;
        wateringSummary.text = $"{status}\nGrowth: {(int)growth.growth}%   Water: {(int)growth.water}%";
    }

    private void RecenterPlant()
    {
        if (wateringPlant != null && imageTracker.TryRecenterPlant(wateringPlant.plantID))
        {
            UpdateWateringSummary();
        }
    }

    private void ReturnToStats()
    {
        EndWateringView();
        arScanPage.SetActive(false);
        plantsPage.SetActive(true);
        stats.Root.transform.SetAsLastSibling();
        stats.Root.SetActive(true);
    }

    private void EndWateringView()
    {
        if (wateringHUD != null)
        {
            wateringHUD.SetActive(false);
        }

        waitingForMarker = false;
        wateringPlant = null;
    }

    private void ShowProgress(PlantData plant, float percentage, int stage)
    {
        progress[plant.plantID] = new Vector2(percentage, stage);
        foreach (PlantSlot slot in slots)
        {
            if (slot.data != null && slot.data.plantID == plant.plantID)
            {
                UpdateCard(slot);
            }
        }
    }

    private void UpdateCard(PlantSlot slot)
    {
        bool hasProgress = progress.TryGetValue(slot.data.plantID, out Vector2 values);
        slot.progressText.text = hasProgress
            ? $"{slot.data.plantName}\nLevel {(int)values.y + 1} · {(int)values.x}%"
            : slot.data.plantName + "\nTap to view stats";
        slot.progressBarFill.fillAmount = values.x / 100f;
    }
}

