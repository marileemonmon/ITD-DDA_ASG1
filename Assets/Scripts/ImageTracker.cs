using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

public class ImageTracker : MonoBehaviour
{
    [SerializeField]
    private ARTrackedImageManager trackedImageManager;

    [SerializeField]
    private GameObject[] placeablePrefabs;

    [SerializeField]
    private MyPlantsManager myPlantsManager;

    private Dictionary<string, GameObject> spawnedPrefabs = new Dictionary<string, GameObject>();

    private Dictionary<GameObject, GameObject> spawnedObjects = new Dictionary<GameObject, GameObject>();

    private PlantWaterEffect waterEffect;

    private string[] someArray = new string[] { "Image1", "Image2", "Image3" };

    [System.Serializable]
    private class SavedPlantTransform
    {
        public Vector3 position;
        public Vector3 rotation;
        public Vector3 scale;
    }

    private void Start()
    {
        if (myPlantsManager == null)
        {
            myPlantsManager = FindFirstObjectByType<MyPlantsManager>(FindObjectsInactive.Include);
        }

        if (trackedImageManager != null)
        {
            trackedImageManager.trackablesChanged.AddListener(OnImageChanged);
            SetupPrefabs();
        }
    }

    void SetupPrefabs()
    {
        foreach (GameObject prefab in placeablePrefabs)
        {
            if (prefab == null || spawnedPrefabs.ContainsKey(prefab.name.Trim()))
            {
                continue;
            }

            GameObject newPrefab = Instantiate(prefab);
            newPrefab.name = prefab.name;
            newPrefab.SetActive(false);

            spawnedPrefabs.Add(prefab.name.Trim(), newPrefab);
            spawnedObjects.Add(newPrefab, prefab);
        }
    }

    void OnImageChanged(ARTrackablesChangedEventArgs<ARTrackedImage> eventArgs)
    {
        foreach (ARTrackedImage trackedImage in eventArgs.added)
        {
            UpdateImage(trackedImage);
        }

        foreach (ARTrackedImage trackedImage in eventArgs.updated)
        {
            UpdateImage(trackedImage);
        }

        foreach (KeyValuePair<TrackableId, ARTrackedImage> lostObj in eventArgs.removed)
        {
            if (lostObj.Value != null)
            {
                HidePlant(lostObj.Value.referenceImage.name.Trim());
            }
        }
    }

    void UpdateImage(ARTrackedImage trackedImage)
    {
        if (trackedImage != null)
        {
            string imageName = trackedImage.referenceImage.name.Trim();

            if (!spawnedPrefabs.ContainsKey(imageName))
            {
                Debug.LogWarning("No prefab found for: " + imageName);
                return;
            }

            GameObject plant = spawnedPrefabs[imageName];

            if (trackedImage.trackingState == TrackingState.Limited ||
                trackedImage.trackingState == TrackingState.None)
            {
                // Save the changes before hiding the plant
                HidePlant(imageName);
            }
            else if (trackedImage.trackingState == TrackingState.Tracking)
            {
                Debug.Log(trackedImage.gameObject.name + " is being tracked.");

                // Enable the associated content
                if (plant.transform.parent != trackedImage.transform)
                {
                    Debug.Log("Enabling associated content: " + plant.name);

                    plant.transform.SetParent(trackedImage.transform, false);

                    // Load the last saved position, rotation and scale
                    LoadPlantTransform(imageName);

                    plant.SetActive(true);
                    if (myPlantsManager != null)
                    {
                        PlantData data = spawnedObjects[plant].GetComponent<PlantData>();
                        myPlantsManager.AddPlant(data);
                    }
                }
            }
        }
    }

    public bool TryPlayWaterEffect(string plantID)
    {
        GameObject plant = FindTrackedPlant(plantID);
        if (plant == null)
        {
            return false;
        }

        if (waterEffect == null)
        {
            waterEffect = gameObject.AddComponent<PlantWaterEffect>();
        }

        waterEffect.Play(plant);
        return true;
    }

    public bool TryRecenterPlant(string plantID)
    {
        GameObject plant = FindTrackedPlant(plantID);
        if (plant == null)
        {
            return false;
        }

        ApplyPrefabTransform(plant);
        SavePlantTransform(plant.name.Trim());
        return true;
    }

    private GameObject FindTrackedPlant(string plantID)
    {
        foreach (var pair in spawnedObjects)
        {
            GameObject plant = pair.Key;
            if (plant == null || !plant.activeInHierarchy)
            {
                continue;
            }

            ARTrackedImage marker = plant.GetComponentInParent<ARTrackedImage>();
            PlantData data = pair.Value.GetComponent<PlantData>();
            if (marker != null && marker.trackingState == TrackingState.Tracking &&
                data != null && data.plantID == plantID)
            {
                return plant;
            }
        }

        return null;
    }

    void HidePlant(string imageName)
    {
        if (!spawnedPrefabs.ContainsKey(imageName))
            return;

        GameObject plant = spawnedPrefabs[imageName];

        // Remember the position before removing the parent
        if (plant.activeSelf && plant.transform.parent != null)
        {
            SavePlantTransform(imageName);
        }

        plant.transform.SetParent(null);
        plant.SetActive(false);
    }

    // Save the plant's current transform
    void SavePlantTransform(string imageName)
    {
        GameObject plant = spawnedPrefabs[imageName];

        SavedPlantTransform data = new SavedPlantTransform();

        data.position = plant.transform.localPosition;
        data.rotation = plant.transform.localEulerAngles;
        data.scale = plant.transform.localScale;

        string json = JsonUtility.ToJson(data);

        PlayerPrefs.SetString("Plant_" + imageName, json);
        PlayerPrefs.Save();

        Debug.Log(imageName + " position saved!");
    }

    // Load the last saved transform
    void LoadPlantTransform(string imageName)
    {
        GameObject plant = spawnedPrefabs[imageName];

        string key = "Plant_" + imageName;

        if (PlayerPrefs.HasKey(key))
        {
            string json = PlayerPrefs.GetString(key);

            SavedPlantTransform data =
                JsonUtility.FromJson<SavedPlantTransform>(json);

            plant.transform.localPosition = data.position;
            plant.transform.localEulerAngles = data.rotation;
            plant.transform.localScale = data.scale;

            Debug.Log(imageName + " saved position loaded!");
        }
        else
        {
            ApplyPrefabTransform(plant);
        }
    }

    private void ApplyPrefabTransform(GameObject plant)
    {
        Transform original = spawnedObjects[plant].transform;
        plant.transform.SetLocalPositionAndRotation(original.localPosition, original.localRotation);
        plant.transform.localScale = original.localScale;
    }

    // Save changes when stopping Play Mode
    private void OnApplicationQuit()
    {
        foreach (var item in spawnedPrefabs)
        {
            GameObject plant = item.Value;

            if (plant != null &&
                plant.activeSelf &&
                plant.transform.parent != null)
            {
                SavePlantTransform(item.Key);
            }
        }
    }

    private void OnDestroy()
    {
        if (trackedImageManager != null)
        {
            trackedImageManager.trackablesChanged.RemoveListener(OnImageChanged);
        }
    }


}

