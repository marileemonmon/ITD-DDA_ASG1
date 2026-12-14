using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Transformers;

public class ImageTracker : MonoBehaviour
{
    [SerializeField] private ARTrackedImageManager trackedImageManager;
    [SerializeField] private GameObject[] placeablePrefabs;
    [SerializeField] private MyPlantsManager myPlantsManager;

    private sealed class PlantPlacement
    {
        public GameObject prefab;
        public PlantData data;
        public GameObject instance;
        public Transform placementRoot;
        public ARTrackedImage marker;
    }

    [Serializable]
    private class SavedPlantTransform
    {
        public Vector3 position;
        public Vector3 rotation;
        public Vector3 scale;
    }

    private readonly Dictionary<string, PlantPlacement> plants = new Dictionary<string, PlantPlacement>();
    private PlantWaterEffect waterEffect;

    private void Start()
    {
        if (myPlantsManager == null)
        {
            myPlantsManager = FindFirstObjectByType<MyPlantsManager>(FindObjectsInactive.Include);
        }

        if (trackedImageManager == null)
        {
            return;
        }

        foreach (GameObject prefab in placeablePrefabs)
        {
            if (prefab != null)
            {
                plants.TryAdd(prefab.name.Trim(), new PlantPlacement
                {
                    prefab = prefab,
                    data = prefab.GetComponent<PlantData>()
                });
            }
        }

        trackedImageManager.trackablesChanged.AddListener(OnImagesChanged);
        foreach (ARTrackedImage image in trackedImageManager.trackables)
        {
            UpdateImage(image);
        }
    }

    private void OnImagesChanged(ARTrackablesChangedEventArgs<ARTrackedImage> changes)
    {
        foreach (ARTrackedImage image in changes.added)
        {
            UpdateImage(image);
        }

        foreach (ARTrackedImage image in changes.updated)
        {
            UpdateImage(image);
        }

        foreach (var removed in changes.removed)
        {
            ARTrackedImage image = removed.Value;
            if (image != null &&
                plants.TryGetValue(image.referenceImage.name.Trim(), out PlantPlacement plant) &&
                plant.marker == image)
            {
                plant.marker = null;
            }
        }
    }

    private void UpdateImage(ARTrackedImage image)
    {
        if (image == null || image.trackingState != TrackingState.Tracking ||
            !plants.TryGetValue(image.referenceImage.name.Trim(), out PlantPlacement plant))
        {
            return;
        }

        bool newMarker = plant.marker != image;
        plant.marker = image;

        if (plant.instance == null)
        {
            SpawnPlant(plant, image);
            newMarker = true;
        }

        if (newMarker && myPlantsManager != null)
        {
            myPlantsManager.AddPlant(plant.data);
        }
    }

    private void SpawnPlant(PlantPlacement plant, ARTrackedImage image)
    {
        // The marker supplies the starting pose. This root survives lost or removed trackables.
        GameObject root = new GameObject(plant.prefab.name + " Placement");
        root.SetActive(false);
        root.transform.SetParent(image.transform, false);
        root.transform.SetParent(trackedImageManager.transform, true);

        plant.placementRoot = root.transform;
        plant.instance = Instantiate(plant.prefab, root.transform, false);
        plant.instance.name = plant.prefab.name;

        LoadPlantTransform(plant);
        ConfigureGrab(plant);
        root.SetActive(true);
    }

    private void ConfigureGrab(PlantPlacement plant)
    {
        GameObject instance = plant.instance;
        XRGrabInteractable grab = instance.GetComponent<XRGrabInteractable>();
        if (grab == null)
        {
            if (instance.GetComponentInChildren<Collider>(true) == null)
            {
                AddGrabCollider(instance);
            }

            Rigidbody body = instance.GetComponent<Rigidbody>();
            if (body == null)
            {
                body = instance.AddComponent<Rigidbody>();
            }

            body.useGravity = false;
            body.isKinematic = true;
            grab = instance.AddComponent<XRGrabInteractable>();
            grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            grab.trackRotation = false;
            if (instance.GetComponent<ARTransformer>() == null)
            {
                ARTransformer transformer = instance.AddComponent<ARTransformer>();
                transformer.objectPlaneTranslationMode = ARTransformer.PlaneTranslationMode.Horizontal;
            }
        }

        grab.unparentTransformOnGrab = false;
        grab.retainTransformParent = true;
        grab.throwOnDetach = false;
        grab.selectExited.AddListener(_ => SavePlantTransform(plant));
    }

    private static void AddGrabCollider(GameObject instance)
    {
        Bounds bounds = new Bounds(Vector3.zero, Vector3.zero);
        bool foundBounds = false;

        foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>(true))
        {
            Bounds localBounds = renderer.localBounds;
            Matrix4x4 toPlant = instance.transform.worldToLocalMatrix * renderer.localToWorldMatrix;
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 point = new Vector3(
                    (corner & 1) == 0 ? localBounds.min.x : localBounds.max.x,
                    (corner & 2) == 0 ? localBounds.min.y : localBounds.max.y,
                    (corner & 4) == 0 ? localBounds.min.z : localBounds.max.z);
                Vector3 inPlant = toPlant.MultiplyPoint3x4(point);
                if (foundBounds)
                {
                    bounds.Encapsulate(inPlant);
                }
                else
                {
                    bounds = new Bounds(inPlant, Vector3.zero);
                    foundBounds = true;
                }
            }
        }

        BoxCollider box = instance.AddComponent<BoxCollider>();
        box.center = bounds.center;
        box.size = foundBounds ? Vector3.Max(bounds.size, Vector3.one * 0.001f) : Vector3.one * 0.1f;
    }

    public bool TryPlayWaterEffect(string plantID)
    {
        PlantPlacement plant = FindPlacedPlant(plantID);
        if (plant == null)
        {
            return false;
        }

        if (waterEffect == null)
        {
            waterEffect = gameObject.AddComponent<PlantWaterEffect>();
        }

        waterEffect.Play(plant.instance);
        return true;
    }

    public bool TryRecenterPlant(string plantID)
    {
        PlantPlacement plant = FindPlacedPlant(plantID);
        if (plant == null)
        {
            return false;
        }

        if (plant.marker != null && plant.marker.trackingState == TrackingState.Tracking)
        {
            plant.placementRoot.SetPositionAndRotation(plant.marker.transform.position, plant.marker.transform.rotation);
        }

        ApplyPrefabTransform(plant);
        SavePlantTransform(plant);
        return true;
    }

    private PlantPlacement FindPlacedPlant(string plantID)
    {
        foreach (PlantPlacement plant in plants.Values)
        {
            if (plant.instance != null && plant.instance.activeInHierarchy &&
                plant.data != null && plant.data.plantID == plantID)
            {
                return plant;
            }
        }

        return null;
    }

    private static void SavePlantTransform(PlantPlacement plant)
    {
        Transform pose = plant.instance.transform;
        SavedPlantTransform data = new SavedPlantTransform
        {
            position = pose.localPosition,
            rotation = pose.localEulerAngles,
            scale = pose.localScale
        };

        PlayerPrefs.SetString("Plant_" + plant.prefab.name.Trim(), JsonUtility.ToJson(data));
        PlayerPrefs.Save();
    }

    private static void LoadPlantTransform(PlantPlacement plant)
    {
        string json = PlayerPrefs.GetString("Plant_" + plant.prefab.name.Trim(), "");
        if (string.IsNullOrEmpty(json))
        {
            ApplyPrefabTransform(plant);
            return;
        }

        SavedPlantTransform data = JsonUtility.FromJson<SavedPlantTransform>(json);
        plant.instance.transform.SetLocalPositionAndRotation(data.position, Quaternion.Euler(data.rotation));
        plant.instance.transform.localScale = data.scale;
    }

    private static void ApplyPrefabTransform(PlantPlacement plant)
    {
        Transform original = plant.prefab.transform;
        plant.instance.transform.SetLocalPositionAndRotation(original.localPosition, original.localRotation);
        plant.instance.transform.localScale = original.localScale;
    }

    private void OnApplicationQuit()
    {
        foreach (PlantPlacement plant in plants.Values)
        {
            if (plant.instance != null)
            {
                SavePlantTransform(plant);
            }
        }
    }

    private void OnDestroy()
    {
        if (trackedImageManager != null)
        {
            trackedImageManager.trackablesChanged.RemoveListener(OnImagesChanged);
        }

        foreach (PlantPlacement plant in plants.Values)
        {
            if (plant.placementRoot != null)
            {
                Destroy(plant.placementRoot.gameObject);
            }
        }
    }
}

