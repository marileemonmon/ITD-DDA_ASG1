using System;
using System.Collections.Generic;
using Firebase.Auth;
using Firebase.Database;
using Firebase.Extensions;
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
    private static readonly string[] FertiliserOptions = { "Compost", "Worm Castings", "Slow-Release" };
    private int fertiliserChoice;
    private string pendingFertiliser;
    private string fertiliserStatus;
    private bool waitingForSoil;
    private int fertiliserRequest;
    private ARFertiliserPickup soilPickup;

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

        stats = new PlantStatsPanel(canvas.transform, growth, CloseStats, ChangeFertiliser, StartFertiliser);
        growth.FertiliserChanged += RefreshFertiliser;
        RefreshFertiliser();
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
        previousButton = PlantStatsPanel.AddPagerButton("Previous", pageRoot, -41f, () => ChangePage(-1));
        nextButton = PlantStatsPanel.AddPagerButton("Next", pageRoot, 41f, () => ChangePage(1));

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
            growth.FertiliserChanged -= RefreshFertiliser;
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
                SyncPlantCollection(plants);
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
        SyncPlantCollection(new[] { plant });
        page = (plants.Count - 1) / slots.Length;
        RefreshCards();
    }

    private void SyncPlantCollection(IEnumerable<PlantData> collection)
    {
        var updates = new Dictionary<string, object>();
        foreach (PlantData plant in collection)
        {
            updates[plant.plantID + "/plantID"] = plant.plantID;
            updates[plant.plantID + "/plantName"] = plant.plantName;
        }

        if (updates.Count == 0)
        {
            return;
        }

        // Update metadata only. Growth, water, fertiliser, and web notes share this record.
        FirebaseDatabase.DefaultInstance.GetReference("users").Child(userID).Child("plants")
            .UpdateChildrenAsync(updates).ContinueWithOnMainThread(task =>
            {
                if (task.IsFaulted && task.Exception != null)
                {
                    Debug.LogException(task.Exception.GetBaseException());
                }
            });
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
        stats.ApplyPlantTheme(plant, growth);
        fertiliserChoice = 0;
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

    private void ChangeFertiliser()
    {
        fertiliserChoice = (fertiliserChoice + 1) % FertiliserOptions.Length;
        RefreshFertiliser();
    }

    private void RefreshFertiliser()
    {
        stats.SetFertiliser(growth.Fertiliser, FertiliserOptions[fertiliserChoice],
            wateringHUD != null && growth.CanApplyFertiliser);
    }

    private void StartFertiliser()
    {
        if (wateringHUD == null || !growth.CanApplyFertiliser || growth.selectedPlant == null ||
            growth.Fertiliser == FertiliserOptions[fertiliserChoice])
        {
            return;
        }

        pendingFertiliser = FertiliserOptions[fertiliserChoice];
        waitingForSoil = true;
        fertiliserStatus = null;
        OpenARPlant(growth.selectedPlant);
    }

    public void PlaceFertiliserOnSurface(Vector3 position, Vector3 _)
    {
        if (!waitingForSoil || wateringPlant == null || arScanPage == null || !arScanPage.activeInHierarchy ||
            !imageTracker.HasPlacedPlant(wateringPlant.plantID))
        {
            return;
        }

        soilPickup = imageTracker.SpawnFertiliser(wateringPlant.plantID, position, SaveDroppedFertiliser);
        if (soilPickup == null)
        {
            fertiliserStatus = "Fertiliser prefab could not be loaded.";
            return;
        }

        waitingForSoil = false;
        fertiliserStatus = null;
        UpdateWateringSummary();
    }

    private void SaveDroppedFertiliser()
    {
        int request = fertiliserRequest;
        PlantData plant = wateringPlant;
        string fertiliser = pendingFertiliser;
        soilPickup = null;
        fertiliserStatus = "Saving " + fertiliser + "…";

        growth.ApplyFertiliser(plant, fertiliser, saved =>
        {
            if (this == null || request != fertiliserRequest)
            {
                return;
            }

            waitingForSoil = !saved;
            fertiliserStatus = saved ? fertiliser + " applied!" : "Could not save. Tap a surface to try again.";
        });
    }

    private void ShowARWatering(PlantData plant)
    {
        if (wateringHUD == null || (!stats.Root.activeSelf && !wateringHUD.activeInHierarchy))
        {
            return;
        }

        waitingForMarker = true;
        OpenARPlant(plant);
    }

    private void OpenARPlant(PlantData plant)
    {
        wateringPlant = plant;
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
        string status = fertiliserStatus ?? wateringPlant.plantName;
        if (pendingFertiliser != null && fertiliserStatus == null)
        {
            if (!waitingForSoil)
            {
                status = "Drop " + pendingFertiliser + " on " + wateringPlant.plantName;
            }
            else
            {
                status = imageTracker.HasPlacedPlant(wateringPlant.plantID)
                    ? "Tap a nearby floor or table to place the fertiliser"
                    : "Scan " + wateringPlant.plantName + " first";
            }
        }
        else if (pendingFertiliser == null && waitingForMarker)
        {
            status = "Point your camera at " + wateringPlant.plantName;
        }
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
        fertiliserRequest++;
        pendingFertiliser = null;
        fertiliserStatus = null;
        waitingForSoil = false;
        if (soilPickup != null)
        {
            Destroy(soilPickup.gameObject);
            soilPickup = null;
        }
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

