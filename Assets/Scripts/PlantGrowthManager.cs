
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

    [Header("Plant Setup")]
    public PlantData[] allPlants;
    public PlantData selectedPlant;
    public Transform plantSpawnPoint;

    [Header("UI Text")]
    public TMP_Text plantNameText;
    public TMP_Text plantDescriptionText;
    public TMP_Text careInstructionsText;
    public TMP_Text growthText;
    public TMP_Text waterText;
    public TMP_Text stageText;
    public TMP_Text timerText;
    public TMP_Text feedbackText;

    [Header("UI Components")]
    public Slider growthSlider;
    public Slider waterSlider;
    public Image plantImage;
    public Button waterButton;

    [Header("Plant Statistics")]
    public float growth = 0f;
    public float water = 0f;
    public int currentStage = 0;
    public float stageTimer = 0f;

    private GameObject spawnedPlant;

    private bool plantLoaded = false;
    private bool isLoading = false;
    private float saveTimer = 0f;

    // Firebase variables
    private DatabaseReference plantReference;
    private string userID;

    // Outside syllabus:
    // Prevents an old loading request from
    // replacing a newly selected plant.
    private int loadVersion = 0;

    // Stores the data retrieved from Firebase.
    [Serializable]
    public class PlantProgress
    {
        public float growth;
        public float water;
        public int currentStage;
        public float stageTimer;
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

    // FIND THE SELECTED PLANT

    public void LoadPlantByID(string plantID)
    {
        foreach (PlantData plant in allPlants)
        {
            if (plant != null &&
                plant.plantID == plantID)
            {
                LoadPlant(plant);
                return;
            }
        }

        ShowFeedback("Plant not found.");
    }

    // LOAD PLANT AND FIREBASE PROGRESS

    public void LoadPlant(PlantData plant)
    {
        if (plant == null || isLoading)
            return;

        FirebaseUser user =
            FirebaseAuth.DefaultInstance.CurrentUser;

        if (user == null)
        {
            ShowFeedback("Please log in first.");
            return;
        }

        if (string.IsNullOrEmpty(plant.plantID))
        {
            ShowFeedback("Plant ID is missing.");
            return;
        }

        // Save the previous plant before switching.
        ClearPlant();

        selectedPlant = plant;
        userID = user.UserId;

        isLoading = true;

        int request = ++loadVersion;

        growth = 0f;
        water = 0f;
        currentStage = 0;
        stageTimer = 0f;
        saveTimer = 0f;

        UpdatePlantInformation();
        UpdateUI();

        ShowFeedback("Loading your plant...");

        // DDA: Get the current user's plant record.
        plantReference = FirebaseDatabase.DefaultInstance
            .GetReference("users")
            .Child(userID)
            .Child("plants")
            .Child(plant.plantID);

        plantReference.GetValueAsync()
            .ContinueWithOnMainThread(task =>
        {
            if (this == null ||
                request != loadVersion ||
                !IsCorrectUser())
            {
                return;
            }

            isLoading = false;

            if (task.IsFaulted || task.IsCanceled)
            {
                ShowFeedback("Unable to load plant. Try again.");
                Debug.LogError(task.Exception);
                return;
            }

            DataSnapshot snapshot = task.Result;

            if (snapshot.Exists)
            {
                // DDA: Convert Firebase JSON into C# data.
                PlantProgress savedPlant =
                    JsonUtility.FromJson<PlantProgress>(
                        snapshot.GetRawJsonValue());

                if (savedPlant != null)
                {
                    water = Mathf.Clamp(
                        savedPlant.water, 0f, 100f);

                    currentStage = Mathf.Clamp(
                        savedPlant.currentStage, 0, 2);

                    stageTimer = Mathf.Clamp(
                        savedPlant.stageTimer,
                        0f, GetStageDuration());
                }
            }

            plantLoaded = true;

            CalculateGrowth();
            SpawnPlant();
            UpdateUI();

            if (currentStage == 2)
            {
                ShowFeedback("Your plant is fully grown!");
            }
            else
            {
                ShowFeedback("Your plant is ready!");
            }

            // Create a record if this is a new plant.
            if (!snapshot.Exists)
            {
                SavePlantProgress();
            }
        });
    }

    // UPDATE THE PLANT EVERY FRAME

    void Update()
    {
        if (plantLoaded || isLoading)
        {
            if (!IsCorrectUser())
            {
                ClearPlant();
                return;
            }
        }

        if (!plantLoaded || selectedPlant == null)
            return;

        if (currentStage == 2)
            return;

        if (water > 0f)
        {
            // Outside provided syllabus:
            // Time.deltaTime is the time between frames.
            float timePassed = Time.deltaTime;

            float drain = Mathf.Max(
                0f, selectedPlant.waterDrainPerSecond);

            // Do not continue growing after water runs out.
            if (drain > 0f)
            {
                timePassed = Mathf.Min(
                    timePassed, water / drain);
            }

            stageTimer += timePassed;

            water -= drain * timePassed;

            // Outside syllabus: Clamp limits a value.
            water = Mathf.Clamp(water, 0f, 100f);

            int previousStage = currentStage;

            CheckGrowthStage();
            CalculateGrowth();
            UpdateUI();

            // Save progress every five seconds
            // while the plant is growing.
            saveTimer += Time.deltaTime;

            if (saveTimer >= 5f ||
                previousStage != currentStage ||
                water <= 0f)
            {
                saveTimer = 0f;
                SavePlantProgress();
            }
        }
    }

    // WATERING BUTTON

    public void WaterPlant()
    {
        if (!plantLoaded || !IsCorrectUser())
            return;

        if (currentStage == 2)
        {
            ShowFeedback("Your plant is fully grown!");
            return;
        }

        if (water >= 100f)
        {
            ShowFeedback("Your plant has enough water!");
            return;
        }

        water += selectedPlant.waterPerClick;

        water = Mathf.Clamp(water, 0f, 100f);

        ShowFeedback("Your plant feels refreshed!");

        UpdateUI();
        SavePlantProgress();
    }

    // CHECK IF THE PLANT IS READY TO EVOLVE

    void CheckGrowthStage()
    {
        int previousStage = currentStage;

        // Carry any remaining time into the next stage.
        while (currentStage < 2 &&
               stageTimer >= GetStageDuration())
        {
            stageTimer -= GetStageDuration();
            currentStage++;
        }

        if (currentStage != previousStage)
        {
            SpawnPlant();

            if (currentStage == 1)
            {
                ShowFeedback(
                    "Your plant has grown to Stage 2!");
            }
            else if (currentStage == 2)
            {
                stageTimer = 0f;
                growth = 100f;

                ShowFeedback(
                    "Congratulations! Your plant is fully grown!");
            }
        }
    }

    // GET THE CURRENT STAGE'S GROWTH DURATION

    float GetStageDuration()
    {
        if (currentStage == 0)
        {
            return Mathf.Max(
                1f, selectedPlant.seedlingDuration);
        }
        else if (currentStage == 1)
        {
            return Mathf.Max(
                1f, selectedPlant.growingDuration);
        }

        return 0f;
    }

    // CALCULATE THE OVERALL GROWTH PERCENTAGE

    void CalculateGrowth()
    {
        float seedlingTime = Mathf.Max(
            1f, selectedPlant.seedlingDuration);

        float growingTime = Mathf.Max(
            1f, selectedPlant.growingDuration);

        float totalTime = seedlingTime + growingTime;

        float completedTime = stageTimer;

        if (currentStage == 1)
        {
            completedTime += seedlingTime;
        }
        else if (currentStage == 2)
        {
            completedTime = totalTime;
        }

        growth = completedTime / totalTime * 100f;

        growth = Mathf.Clamp(growth, 0f, 100f);
    }

    // SPAWN THE CORRECT GROWTH MODEL

    void SpawnPlant()
    {
        if (spawnedPlant != null)
        {
            spawnedPlant.SetActive(false);
            Destroy(spawnedPlant);
        }

        if (plantSpawnPoint == null)
        {
            Debug.LogError("PlantSpawnPoint is missing.");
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

        // L6: Instantiate a prefab
        // L2: Parenting objects
        if (prefab != null)
        {
            spawnedPlant = Instantiate(
                prefab, plantSpawnPoint, false);

            spawnedPlant.SetActive(true);
        }
        else
        {
            Debug.LogWarning(
                "No prefab assigned for this growth stage.");
        }
    }

    // DISPLAY THE SELECTED PLANT'S INFORMATION

    void UpdatePlantInformation()
    {
        // UI: Updating TextMeshPro text
        if (plantNameText != null)
        {
            plantNameText.text = selectedPlant.plantName;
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
            plantImage.sprite = selectedPlant.plantImage;
        }
    }

    // UPDATE THE GAME UI

    void UpdateUI()
    {
        if (growthText != null)
        {
            growthText.text =
                "Growth: " + Mathf.FloorToInt(growth) + "%";
        }

        if (waterText != null)
        {
            waterText.text =
                "Water: " + Mathf.FloorToInt(water) + "%";
        }

        if (growthSlider != null)
        {
            growthSlider.maxValue = 100f;
            growthSlider.value = growth;
        }

        if (waterSlider != null)
        {
            waterSlider.maxValue = 100f;
            waterSlider.value = water;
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
            else if (currentStage == 2)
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
            else if (water <= 0f)
            {
                timerText.text = "Water your plant to grow!";
            }
            else
            {
                float remainingTime =
                    GetStageDuration() - stageTimer;

                timerText.text = "Next stage: " +
                    Mathf.CeilToInt(
                        Mathf.Max(0f, remainingTime)) + "s";
            }
        }

        if (waterButton != null)
        {
            waterButton.interactable =
                plantLoaded &&
                currentStage < 2 &&
                water < 100f;
        }
    }

    // SAVE PLANT PROGRESS TO FIREBASE

    public void SavePlantProgress()
    {
        if (!plantLoaded ||
            plantReference == null ||
            selectedPlant == null ||
            !IsCorrectUser())
        {
            return;
        }

        // Dictionary:
        // Also used in your school's ImageTracker script.
        Dictionary<string, object> progress =
            new Dictionary<string, object>();

        progress.Add("plantID", selectedPlant.plantID);
        progress.Add("plantName", selectedPlant.plantName);
        progress.Add("growth", (double)growth);
        progress.Add("water", (double)water);
        progress.Add("currentStage", currentStage);
        progress.Add("stageTimer", (double)stageTimer);

        // DDA: Firebase server timestamp
        progress.Add("lastSavedAt", ServerValue.Timestamp);

        plantReference.UpdateChildrenAsync(progress)
            .ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted || task.IsCanceled)
            {
                Debug.LogError(
                    "Failed to save: " + task.Exception);
            }
            else
            {
                Debug.Log("Plant progress saved!");
            }
        });
    }

    // CHECK THAT THE CORRECT USER IS LOGGED IN

    bool IsCorrectUser()
    {
        FirebaseUser user =
            FirebaseAuth.DefaultInstance.CurrentUser;

        return user != null &&
               user.UserId == userID;
    }

    // CLEAR THE CURRENT PLANT

    public void ClearPlant()
    {
        SavePlantProgress();

        plantLoaded = false;
        isLoading = false;

        loadVersion++;

        if (spawnedPlant != null)
        {
            spawnedPlant.SetActive(false);
            Destroy(spawnedPlant);
        }

        spawnedPlant = null;
        selectedPlant = null;
        plantReference = null;
        userID = null;

        if (waterButton != null)
        {
            waterButton.interactable = false;
        }
    }

    // DISPLAY FEEDBACK

    void ShowFeedback(string message)
    {
        if (feedbackText != null)
        {
            feedbackText.text = message;
        }
    }

    // Outside provided syllabus:
    // Save when the mobile app is paused.
    void OnApplicationPause(bool paused)
    {
        if (paused)
        {
            SavePlantProgress();
        }
    }

    void OnDisable()
    {
        if (instance == this)
        {
            ClearPlant();
        }
    }

    void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
    }
}
