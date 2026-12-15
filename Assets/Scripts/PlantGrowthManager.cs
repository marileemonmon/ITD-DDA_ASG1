
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;
using System.Collections.Generic;
using Firebase.Auth;
using Firebase.Database;
using Firebase.Extensions;

public class PlantGrowthManager : MonoBehaviour
{
    // IPL07: Singleton
    public static PlantGrowthManager instance;

    // Plant setup
    public PlantData[] allPlants;
    public PlantData selectedPlant;
    public Transform plantSpawnPoint;

    // UI: TextMeshPro
    public TMP_Text plantNameText;
    public TMP_Text plantDescriptionText;
    public TMP_Text careInstructionsText;
    public TMP_Text growthText;
    public TMP_Text waterText;
    public TMP_Text stageText;
    public TMP_Text timerText;
    public TMP_Text feedbackText;

    public Image plantImage;
    public Button waterButton;
    [NonSerialized] public Button retryLoadButton;

    [NonSerialized] public Image growthBar;
    [NonSerialized] public Image waterBar;
    public event Action<PlantData, float, int> ProgressChanged;
    public event Action<PlantData, int> StageChanged;
    public event Action<PlantData> Watered;
    public event Action FertiliserChanged;
    public event Action<string> CareNoteChanged;
    private DatabaseReference careNoteReference;
    private EventHandler<ValueChangedEventArgs> careNoteListener;

    public string Fertiliser { get; private set; }
    public bool CanApplyFertiliser => plantLoaded && !savingFertiliser;
    private bool savingFertiliser;

    // Plant statistics
    public float growth = 0f;
    public float water = 0f;
    public int currentStage = 0;
    public float stageTimer = 0f;

    private GameObject spawnedPlant;

    private bool plantLoaded = false;
    private bool isLoading = false;
    private int loadVersion;
    private float loadDeadline;
    private float saveTimer = 0f;

    // Firebase database
    private DatabaseReference plantReference;
    private string userID;

    // DDA: Class for retrieving saved JSON data
    [Serializable]
    public class PlantProgress
    {
        public float growth;
        public float water;
        public int currentStage;
        public float stageTimer;
        public string fertiliser;
    }

    // IPL07: Singleton setup
    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;

        if (waterButton != null)
        {
            waterButton.interactable = false;
        }
    }

    // SELECT PLANT USING ITS ID

    public PlantData FindPlant(string plantID)
    {
        foreach (PlantData plant in allPlants)
        {
            if (plant != null && plant.plantID == plantID)
            {
                return plant;
            }
        }

        return null;
    }

    public void LoadPlantByID(string plantID)
    {
        PlantData plant = FindPlant(plantID);
        if (plant != null)
        {
            LoadPlant(plant);
        }
        else
        {
            ShowFeedback("Plant not found!");
        }
    }

    // LOAD THE SELECTED PLANT

    public void LoadPlant(PlantData plant)
    {
        if (plant == null)
        {
            return;
        }

        FirebaseUser user =
            FirebaseAuth.DefaultInstance.CurrentUser;

        if (user == null)
        {
            ShowFeedback("Please log in first!");
            return;
        }

        if (string.IsNullOrEmpty(plant.plantID) ||
            plant.seedlingDuration <= 0 ||
            plant.growingDuration <= 0 ||
            plant.waterPerClick <= 0 ||
            plant.waterDrainPerSecond < 0)
        {
            ShowFeedback("Check your PlantData settings!");
            return;
        }

        // Save and remove the previous plant
        ClearPlant();

        selectedPlant = plant;
        userID = user.UserId;

        growth = 0;
        water = 0;
        currentStage = 0;
        stageTimer = 0;
        saveTimer = 0;

        isLoading = true;
        loadDeadline = Time.unscaledTime + 12f;
        SetLoadRetryVisible(false);

        UpdatePlantInformation();
        UpdateUI();

        ShowFeedback("Loading your plant...");

        // DDA: Realtime Database reference
        plantReference = GetPlantReference(userID, selectedPlant.plantID);

        int requestedVersion = loadVersion;

        // DDA: Retrieve saved plant progress
        plantReference.GetValueAsync()
            .ContinueWithOnMainThread(task =>
        {
            if (this == null || requestedVersion != loadVersion)
            {
                return;
            }

            isLoading = false;

            if (selectedPlant == null || !IsCorrectUser())
            {
                ClearPlant();
                return;
            }

            if (task.IsFaulted || task.IsCanceled)
            {
                ShowLoadFailure("Unable to load this plant from Firebase.");
                if (task.Exception != null)
                {
                    Debug.LogException(task.Exception.GetBaseException());
                }
                return;
            }

            DataSnapshot snapshot = task.Result;

            if (snapshot.Exists)
            {
                string json = snapshot.GetRawJsonValue();

                PlantProgress savedPlant =
                    JsonUtility.FromJson<PlantProgress>(json);

                if (savedPlant != null)
                {
                    growth = savedPlant.growth;
                    water = savedPlant.water;
                    currentStage = savedPlant.currentStage;
                    stageTimer = savedPlant.stageTimer;
                    Fertiliser = savedPlant.fertiliser;
                }
            }

            // Keep saved statistics within valid limits
            if (water > 100)
            {
                water = 100;
            }

            if (water < 0)
            {
                water = 0;
            }

            if (currentStage < 0)
            {
                currentStage = 0;
            }

            if (currentStage > 2)
            {
                currentStage = 2;
            }

            if (stageTimer < 0)
            {
                stageTimer = 0;
            }

            CheckGrowthStage();
            CalculateGrowth();

            plantLoaded = true;
            StageChanged?.Invoke(selectedPlant, currentStage);
            WatchCareNote();
            FertiliserChanged?.Invoke();
            UpdateUI();

            if (currentStage == 2)
            {
                ShowFeedback("Your plant is fully grown!");
            }
            else
            {
                ShowFeedback("Your plant is ready!");
            }

            if (!snapshot.Exists)
            {
                SavePlantProgress();
            }
        });
    }

    private static DatabaseReference GetPlantReference(string accountID, string plantID)
    {
        return FirebaseDatabase.DefaultInstance.GetReference("users")
            .Child(accountID).Child("plants").Child(plantID);
    }

    internal void ReadSavedStage(string plantID, Action<int> showStage)
    {
        FirebaseUser user = FirebaseAuth.DefaultInstance.CurrentUser;
        if (user == null)
        {
            showStage(0);
            return;
        }

        string accountID = user.UserId;
        if (plantLoaded && selectedPlant.plantID == plantID && userID == accountID)
        {
            showStage(currentStage);
            return;
        }

        GetPlantReference(accountID, plantID).Child("currentStage").GetValueAsync()
            .ContinueWithOnMainThread(task =>
        {
            if (this == null || FirebaseAuth.DefaultInstance.CurrentUser?.UserId != accountID)
            {
                return;
            }

            int stage = 0;
            if (!task.IsFaulted && !task.IsCanceled)
            {
                int.TryParse(task.Result.Value?.ToString(), out stage);
            }

            showStage(Mathf.Clamp(stage, 0, 2));
        });
    }

    // PLANT GROWTH

    void Update()
    {
        if (isLoading && Time.unscaledTime >= loadDeadline)
        {
            ShowLoadFailure("Firebase is taking too long to respond.");
        }

        if (!plantLoaded)
        {
            return;
        }

        if (!IsCorrectUser())
        {
            ClearPlant();
            return;
        }

        if (currentStage == 2)
        {
            return;
        }

        // Plant only grows when it has water
        if (water > 0)
        {
            // Outside provided syllabus:
            // Time.deltaTime measures seconds between frames.
            float timePassed = Time.deltaTime;

            float drain =
                selectedPlant.waterDrainPerSecond;

            // Stop growth when water runs out
            if (drain > 0)
            {
                float availableTime = water / drain;

                if (timePassed > availableTime)
                {
                    timePassed = availableTime;
                }
            }

            // Stop consuming water at maturity
            float remainingGrowth =
                GetStageDuration() - stageTimer;

            if (currentStage == 0)
            {
                remainingGrowth +=
                    selectedPlant.growingDuration;
            }

            if (timePassed > remainingGrowth)
            {
                timePassed = remainingGrowth;
            }

            stageTimer += timePassed;

            water -= drain * timePassed;

            if (water < 0)
            {
                water = 0;
            }

            int previousStage = currentStage;

            CheckGrowthStage();
            CalculateGrowth();

            // Change model when the stage changes
            if (currentStage != previousStage)
            {
                StageChanged?.Invoke(selectedPlant, currentStage);

                if (currentStage == 1)
                {
                    ShowFeedback("Your plant has grown!");
                }
                else if (currentStage == 2)
                {
                    ShowFeedback(
                        "Congratulations! Your plant is fully grown!");
                }
            }

            UpdateUI();

            // Save progress every 5 seconds
            saveTimer += Time.deltaTime;

            if (saveTimer >= 5 ||
                currentStage != previousStage ||
                water <= 0)
            {
                saveTimer = 0;

                SavePlantProgress();
            }
        }
    }

    private void ShowLoadFailure(string message)
    {
        loadVersion++;
        isLoading = false;
        UpdateUI();
        if (timerText != null)
        {
            timerText.text = "Plant stats unavailable";
        }

        ShowFeedback(message);
        SetLoadRetryVisible(true);
    }

    private void SetLoadRetryVisible(bool visible)
    {
        if (retryLoadButton != null)
        {
            retryLoadButton.gameObject.SetActive(visible);
            waterButton.gameObject.SetActive(!visible);
        }
    }

    // WATER BUTTON

    public void WaterPlant()
    {
        if (!plantLoaded || !IsCorrectUser())
        {
            return;
        }

        if (currentStage == 2)
        {
            ShowFeedback("Your plant is fully grown!");
            return;
        }

        if (water >= 100)
        {
            ShowFeedback("Your plant has enough water!");
            return;
        }

        water += selectedPlant.waterPerClick;

        if (water > 100)
        {
            water = 100;
        }

        ShowFeedback("Your plant feels refreshed!");

        UpdateUI();
        SavePlantProgress();
        Watered?.Invoke(selectedPlant);
    }

    public void ApplyFertiliser(PlantData plant, string fertiliser, Action<bool> completed)
    {
        if (!CanApplyFertiliser || selectedPlant != plant || !IsCorrectUser() ||
            plantReference == null || string.IsNullOrEmpty(fertiliser))
        {
            completed(false);
            return;
        }

        int requestedVersion = loadVersion;
        savingFertiliser = true;
        FertiliserChanged?.Invoke();

        // Write only this field so an in-flight growth save cannot overwrite it.
        plantReference.Child("fertiliser").SetValueAsync(fertiliser).ContinueWithOnMainThread(task =>
        {
            if (this == null || requestedVersion != loadVersion || !IsCorrectUser())
            {
                completed(false);
                return;
            }

            savingFertiliser = false;
            bool saved = !task.IsFaulted && !task.IsCanceled;
            if (saved)
            {
                Fertiliser = fertiliser;
                ShowFeedback(fertiliser + " applied!");
            }
            else if (task.Exception != null)
            {
                Debug.LogException(task.Exception.GetBaseException());
            }

            FertiliserChanged?.Invoke();
            completed(saved);
        });
    }

    // CHECK GROWTH STAGES

    void CheckGrowthStage()
    {
        // Seedling to Growing
        if (currentStage == 0 &&
            stageTimer >= selectedPlant.seedlingDuration)
        {
            stageTimer -= selectedPlant.seedlingDuration;

            currentStage = 1;
        }

        // Growing to Mature
        if (currentStage == 1 &&
            stageTimer >= selectedPlant.growingDuration)
        {
            currentStage = 2;
        }

        if (currentStage == 2)
        {
            stageTimer = 0;
        }
    }

    // GET CURRENT STAGE DURATION

    float GetStageDuration()
    {
        if (currentStage == 0)
        {
            return selectedPlant.seedlingDuration;
        }
        else if (currentStage == 1)
        {
            return selectedPlant.growingDuration;
        }

        return 0;
    }

    // CALCULATE OVERALL GROWTH PERCENTAGE

    void CalculateGrowth()
    {
        float totalDuration =
            selectedPlant.seedlingDuration +
            selectedPlant.growingDuration;

        float completedTime = stageTimer;

        if (currentStage == 1)
        {
            completedTime +=
                selectedPlant.seedlingDuration;
        }

        if (currentStage == 2)
        {
            completedTime = totalDuration;
        }

        growth = completedTime / totalDuration * 100;

        if (growth > 100)
        {
            growth = 100;
        }
    }

    // L6: INSTANTIATE THE PLANT MODEL

    void SpawnPlant()
    {
        if (spawnedPlant != null)
        {
            spawnedPlant.SetActive(false);
            Destroy(spawnedPlant);
        }

        if (plantSpawnPoint == null)
        {
            Debug.LogError("PlantSpawnPoint is missing!");
            return;
        }

        GameObject prefab = null;

        if (currentStage == 0)
        {
            prefab = selectedPlant.seedlingPrefab;
        }
        else if (currentStage == 1)
        {
            prefab = selectedPlant.growingPrefab;
        }
        else if (currentStage == 2)
        {
            prefab = selectedPlant.maturePrefab;
        }

        if (prefab != null)
        {
            // L6: Instantiate
            spawnedPlant = Instantiate(
                prefab,
                plantSpawnPoint.position,
                plantSpawnPoint.rotation);

            // L2: Parenting
            spawnedPlant.transform.SetParent(
                plantSpawnPoint);

            spawnedPlant.SetActive(true);
        }
        else
        {
            Debug.LogWarning("Growth prefab is missing!");
        }
    }

    // UI: DISPLAY PLANT INFORMATION

    void UpdatePlantInformation()
    {
        if (plantNameText != null)
        {
            plantNameText.text =
                selectedPlant.plantName;
        }

        if (plantDescriptionText != null)
        {
            plantDescriptionText.text =
                selectedPlant.description;
        }

        if (careInstructionsText != null)
        {
            careInstructionsText.text =
                selectedPlant.careInstructions;
        }

        // UI: Sprite swapping
        if (plantImage != null)
        {
            plantImage.sprite =
                selectedPlant.plantImage;
        }
    }

    // UI: UPDATE PLANT STATISTICS

    void UpdateUI()
    {
        if (growthBar != null)
        {
            PlantStatsPanel.SetBar(growthBar, growth / 100f);
        }

        if (waterBar != null)
        {
            PlantStatsPanel.SetBar(waterBar, water / 100f);
        }

        if (plantLoaded)
        {
            ProgressChanged?.Invoke(selectedPlant, growth, currentStage);
        }

        if (growthText != null)
        {
            growthText.text =
                "Growth: " + (int)growth + "%";
        }

        if (waterText != null)
        {
            waterText.text =
                "Water: " + (int)water + "%";
        }

        if (stageText != null)
        {
            if (currentStage == 0)
            {
                stageText.text = "Stage 1: Seedling";
            }
            else if (currentStage == 1)
            {
                stageText.text = "Stage 2: Growing";
            }
            else
            {
                stageText.text = "Stage 3: Mature";
            }
        }

        if (timerText != null)
        {
            if (isLoading)
            {
                timerText.text = "Loading...";
            }
            else if (currentStage == 2)
            {
                timerText.text = "Fully grown!";
            }
            else if (water <= 0)
            {
                timerText.text =
                    "Water your plant to grow!";
            }
            else
            {
                float remainingTime =
                    GetStageDuration() - stageTimer;

                timerText.text =
                    "Next stage: " +
                    (int)remainingTime + " seconds";
            }
        }

        if (waterButton != null)
        {
            waterButton.interactable =
                plantLoaded && currentStage < 2;
        }
    }

    // DDA: SAVE TO REALTIME DATABASE

    public void SavePlantProgress()
    {
        if (!plantLoaded ||
            plantReference == null ||
            !IsCorrectUser())
        {
            return;
        }

        // Dictionary is also used in your ImageTracker.
        Dictionary<string, object> progress =
            new Dictionary<string, object>();

        progress.Add("plantID", selectedPlant.plantID);
        progress.Add("plantName", selectedPlant.plantName);
        progress.Add("growth", (double)growth);
        progress.Add("water", (double)water);
        progress.Add("currentStage", currentStage);
        progress.Add("stageTimer", (double)stageTimer);

        plantReference.UpdateChildrenAsync(progress)
            .ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted || task.IsCanceled)
            {
                Debug.LogError("Plant saving failed!");
                Debug.LogError(task.Exception);
            }
            else
            {
                Debug.Log("Plant progress saved!");
            }
        });
    }

    // CHECK LOGGED-IN USER

    bool IsCorrectUser()
    {
        FirebaseUser user =
            FirebaseAuth.DefaultInstance.CurrentUser;

        if (user != null && user.UserId == userID)
        {
            return true;
        }

        return false;
    }

    // REMOVE CURRENT PLANT

    private void WatchCareNote()
    {
        int version = loadVersion;
        careNoteReference = plantReference.Child("careNote");
        careNoteListener = (_, args) =>
        {
            if (this != null && version == loadVersion && IsCorrectUser() && args.DatabaseError == null)
            {
                CareNoteChanged?.Invoke(args.Snapshot?.Value as string ?? "");
            }
        };
        careNoteReference.ValueChanged += careNoteListener;
    }

    private void StopWatchingCareNote()
    {
        if (careNoteReference != null)
        {
            careNoteReference.ValueChanged -= careNoteListener;
            careNoteReference = null;
            careNoteListener = null;
        }
    }

    private void OnDestroy()
    {
        StopWatchingCareNote();
    }

    public void ClearPlant()
    {
        SavePlantProgress();

        loadVersion++;
        isLoading = false;
        plantLoaded = false;
        savingFertiliser = false;
        Fertiliser = null;
        FertiliserChanged?.Invoke();
        SetLoadRetryVisible(false);

        if (spawnedPlant != null)
        {
            spawnedPlant.SetActive(false);
            Destroy(spawnedPlant);
        }

        spawnedPlant = null;
        selectedPlant = null;
        StopWatchingCareNote();
        CareNoteChanged?.Invoke("");
        plantReference = null;
        userID = null;

        if (waterButton != null)
        {
            waterButton.interactable = false;
        }
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused)
        {
            SavePlantProgress();
        }
    }

    // UI: PLAYER FEEDBACK

    void ShowFeedback(string message)
    {
        if (feedbackText != null)
        {
            feedbackText.text = message;
        }
    }
}
