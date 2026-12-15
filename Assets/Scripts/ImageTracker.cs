using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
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
        public int shownStage = -1;
        public int requestedStage = -1;
        public GameObject stageVisual;
        public XRGrabInteractable grab;
        public Renderer[] defaultRenderers;
        public BoxCollider grabCollider;
        public Bounds defaultColliderBounds;
    }

    [Serializable]
    private class SavedPlantTransform
    {
        public Vector3 position;
        public Vector3 rotation;
    }

    private readonly Dictionary<string, PlantPlacement> plants = new Dictionary<string, PlantPlacement>();
    private const float MaxPlaneSnapDistance = 0.12f;
    private readonly List<ARRaycastHit> surfaceHits = new List<ARRaycastHit>();
    private ARRaycastManager raycastManager;
    private ARPlaneManager planeManager;

    private PlantWaterEffect waterEffect;
    private PlantGrowthManager growthManager;
    private GameObject fertiliserPrefab;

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

        raycastManager = trackedImageManager.GetComponent<ARRaycastManager>();
        planeManager = trackedImageManager.GetComponent<ARPlaneManager>();
        foreach (XRRayInteractor ray in trackedImageManager.GetComponentsInChildren<XRRayInteractor>(true))
        {
            // A tap on an AR screen button should not also select a plant behind it.
            ray.blockInteractionsWithScreenSpaceUI = true;
        }

        growthManager = PlantGrowthManager.instance;
        if (growthManager != null)
        {
            growthManager.StageChanged += UpdatePlantStage;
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
        root.transform.SetParent(trackedImageManager.transform, false);
        root.transform.SetPositionAndRotation(image.transform.position, UprightHeading(image.transform));

        plant.placementRoot = root.transform;
        plant.instance = Instantiate(plant.prefab, root.transform, false);
        plant.instance.name = plant.prefab.name;

        bool restoredPlacement = LoadPlantTransform(plant);
        plant.grab = ConfigureGrab(plant.instance, usePlaneTransformer: false);
        plant.grab.useDynamicAttach = true;
        plant.grab.matchAttachRotation = false;
        Rigidbody body = plant.instance.GetComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;

        // Register the plant's own collider, even when the model prefab has child colliders.
        plant.grabCollider = plant.instance.GetComponent<BoxCollider>();
        if (plant.grabCollider == null)
        {
            AddGrabCollider(plant.instance);
            plant.grabCollider = plant.instance.GetComponent<BoxCollider>();
        }

        plant.grab.colliders.Clear();
        plant.grab.colliders.Add(plant.grabCollider);
        plant.defaultColliderBounds = new Bounds(plant.grabCollider.center, plant.grabCollider.size);
        plant.grab.selectExited.AddListener(args =>
        {
            if (!args.isCanceled)
            {
                if (plant.requestedStage >= 0)
                {
                    ShowStageModel(plant, plant.requestedStage);
                }

                SnapToNearbyPlane(plant);
                SavePlantTransform(plant);
            }
        });

        if (plant.data == null)
        {
            root.SetActive(true);
            return;
        }

        plant.defaultRenderers = Array.FindAll(plant.instance.GetComponentsInChildren<Renderer>(true), renderer => renderer.enabled);
        StartCoroutine(ShowInitialStage(plant, restoredPlacement));
    }

    private IEnumerator ShowInitialStage(PlantPlacement plant, bool restoredPlacement)
    {
        if (growthManager != null)
        {
            bool waiting = true;
            growthManager.ReadSavedStage(plant.data.plantID, stage =>
            {
                if (waiting && plant.requestedStage < 0)
                {
                    plant.requestedStage = stage;
                }

                waiting = false;
            });

            float deadline = Time.unscaledTime + 2f;
            while (waiting && plant.requestedStage < 0 && Time.unscaledTime < deadline)
            {
                yield return null;
            }

            waiting = false;
        }

        ShowStageModel(plant, Mathf.Max(plant.requestedStage, 0));
        if (!restoredPlacement)
        {
            CenterPlantOnMarker(plant);
        }
        SnapToNearbyPlane(plant);
        plant.placementRoot.gameObject.SetActive(true);
    }

    private void UpdatePlantStage(PlantData data, int stage)
    {
        PlantPlacement plant = FindPlacedPlant(data.plantID, includePending: true);
        if (plant?.defaultRenderers == null)
        {
            return;
        }

        plant.requestedStage = stage;
        if (plant.placementRoot.gameObject.activeInHierarchy)
        {
                    ShowStageModel(plant, stage);
        }
    }

    private static void ShowStageModel(PlantPlacement plant, int stage)
    {
        if (plant.shownStage == stage || plant.grab.isSelected)
        {
            return;
        }

        GameObject stagePrefab = stage switch
        {
            0 => plant.data.seedlingPrefab,
            1 => plant.data.growingPrefab,
            _ => plant.data.maturePrefab
        };

        if (plant.stageVisual != null)
        {
            plant.stageVisual.SetActive(false);
            Destroy(plant.stageVisual);
            plant.stageVisual = null;
        }

        Bounds grabBounds = plant.defaultColliderBounds;
        stagePrefab = stagePrefab != null ? stagePrefab : plant.prefab;
        if (stage != 1 || stagePrefab != plant.prefab)
        {
            plant.stageVisual = CreateStageVisual(plant, stagePrefab, stage, out grabBounds);
        }

        foreach (Renderer renderer in plant.defaultRenderers)
        {
            renderer.enabled = plant.stageVisual == null;
        }

        if (plant.grabCollider != null)
        {
            // A little extra space makes small seedlings easier to select with a tap.
            Vector3 scale = plant.instance.transform.lossyScale;
            grabBounds.Expand(new Vector3(
                0.025f / Mathf.Max(Mathf.Abs(scale.x), 0.001f),
                0.025f / Mathf.Max(Mathf.Abs(scale.y), 0.001f),
                0.025f / Mathf.Max(Mathf.Abs(scale.z), 0.001f)));
            plant.grabCollider.center = grabBounds.center;
            plant.grabCollider.size = Vector3.Max(grabBounds.size, Vector3.one * 0.001f);
        }

        plant.shownStage = stage;
    }

    private static GameObject CreateStageVisual(PlantPlacement plant, GameObject prefab, int stage, out Bounds grabBounds)
    {
        // The original plant keeps the collider, Rigidbody and XR Grab Interactable.
        GameObject visual = new GameObject(prefab.name + " Visual");
        visual.SetActive(false);
        visual.transform.SetParent(plant.instance.transform, false);
        GameObject model = Instantiate(prefab, visual.transform, false);
        model.transform.localPosition = Vector3.zero;
        if (prefab == plant.prefab)
        {
            // The parent already has the main prefab's tuned orientation and scale.
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;
        }
        else
        {
            model.transform.rotation = plant.placementRoot.rotation * prefab.transform.localRotation;
        }

        model.SetActive(true);

        foreach (Behaviour behaviour in model.GetComponentsInChildren<Behaviour>(true))
        {
            behaviour.enabled = false;
        }

        foreach (Collider collider in model.GetComponentsInChildren<Collider>(true))
        {
            collider.enabled = false;
        }

        foreach (Rigidbody body in model.GetComponentsInChildren<Rigidbody>(true))
        {
            body.isKinematic = true;
            body.detectCollisions = false;
        }

        // Measure both models in the same upright frame, even if a mesh was imported sideways.
        Matrix4x4 plantFrame = Matrix4x4.TRS(plant.instance.transform.position, plant.placementRoot.rotation, Vector3.one);
        Matrix4x4 worldToPlantFrame = plantFrame.inverse;
        Renderer[] stageRenderers = model.GetComponentsInChildren<Renderer>(true);
        Bounds original = GetRendererBounds(plant.defaultRenderers, worldToPlantFrame);
        Bounds bounds = GetRendererBounds(stageRenderers, worldToPlantFrame);
        float sizeFactor = stage == 0 ? 0.65f : stage == 2 ? 1.35f : 1f;
        float originalSize = Mathf.Max(original.size.x, original.size.y, original.size.z);
        float modelSize = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
        model.transform.localScale *= originalSize * sizeFactor / Mathf.Max(modelSize, 0.001f);

        bounds = GetRendererBounds(stageRenderers, worldToPlantFrame);
        Vector3 centerOffset = original.center - bounds.center;
        centerOffset.y = original.min.y - bounds.min.y;
        model.transform.position += plantFrame.MultiplyVector(centerOffset);
        grabBounds = GetLocalRendererBounds(visual);
        visual.SetActive(true);
        return visual;
    }

    private void SnapToNearbyPlane(PlantPlacement plant)
    {
        if (raycastManager == null || planeManager == null ||
            !raycastManager.isActiveAndEnabled || !planeManager.isActiveAndEnabled)
        {
            return;
        }

        Renderer[] renderers = VisiblePlantRenderers(plant);
        if (renderers == null || renderers.Length == 0)
        {
            return;
        }

        Bounds bounds = GetRendererBounds(renderers, Matrix4x4.identity);
        Vector3 baseCenter = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        Ray down = new Ray(baseCenter + Vector3.up * (MaxPlaneSnapDistance + 0.01f), Vector3.down);
        if (!raycastManager.Raycast(down, surfaceHits, TrackableType.PlaneWithinPolygon))
        {
            return;
        }

        float bestOffset = float.PositiveInfinity;
        foreach (ARRaycastHit hit in surfaceHits)
        {
            ARPlane plane = planeManager.GetPlane(hit.trackableId);
            float offset = hit.pose.position.y - baseCenter.y;
            if (plane != null && plane.alignment == PlaneAlignment.HorizontalUp &&
                Mathf.Abs(offset) <= MaxPlaneSnapDistance && Mathf.Abs(offset) < Mathf.Abs(bestOffset))
            {
                bestOffset = offset;
            }
        }

        if (!float.IsInfinity(bestOffset))
        {
            // Adjust height only. A plane hit must never pull the plant sideways.
            plant.instance.transform.position += Vector3.up * bestOffset;
        }
    }

    internal static XRGrabInteractable ConfigureGrab(GameObject instance, bool usePlaneTransformer = true)
    {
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
            if (usePlaneTransformer && instance.GetComponent<ARTransformer>() == null)
            {
                ARTransformer transformer = instance.AddComponent<ARTransformer>();
                transformer.objectPlaneTranslationMode = ARTransformer.PlaneTranslationMode.Horizontal;
            }
        }

        if (!usePlaneTransformer)
        {
            ARTransformer planeTransformer = instance.GetComponent<ARTransformer>();
            if (planeTransformer != null)
            {
                planeTransformer.enabled = false;
                grab.RemoveSingleGrabTransformer(planeTransformer);
                grab.RemoveMultipleGrabTransformer(planeTransformer);
            }

            XRGeneralGrabTransformer drag = instance.GetComponent<XRGeneralGrabTransformer>();
            if (drag == null)
            {
                drag = instance.AddComponent<XRGeneralGrabTransformer>();
            }

            grab.AddSingleGrabTransformer(drag);
        }

        grab.unparentTransformOnGrab = false;
        grab.retainTransformParent = true;
        grab.throwOnDetach = false;
        grab.trackScale = false;
        return grab;
    }

    private static void AddGrabCollider(GameObject instance)
    {
        Bounds bounds = GetLocalRendererBounds(instance);
        BoxCollider box = instance.AddComponent<BoxCollider>();
        box.center = bounds.center;
        box.size = Vector3.Max(bounds.size, Vector3.one * 0.001f);
    }

    internal static Bounds GetLocalRendererBounds(GameObject instance)
    {
        return GetRendererBounds(instance.GetComponentsInChildren<Renderer>(true), instance.transform.worldToLocalMatrix);
    }

    private static Bounds GetRendererBounds(Renderer[] renderers, Matrix4x4 worldToBounds)
    {
        Bounds bounds = new Bounds(Vector3.zero, Vector3.zero);
        bool foundBounds = false;

        foreach (Renderer renderer in renderers)
        {
            Bounds localBounds = renderer.localBounds;
            Matrix4x4 toPlant = worldToBounds * renderer.localToWorldMatrix;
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

        return foundBounds ? bounds : new Bounds(Vector3.zero, Vector3.one * 0.1f);
    }

    public bool HasPlacedPlant(string plantID)
    {
        return FindPlacedPlant(plantID) != null;
    }

    internal ARFertiliserPickup SpawnFertiliser(string plantID, Vector3 surfacePosition, Action onPlaced)
    {
        PlantPlacement plant = FindPlacedPlant(plantID);
        if (plant == null)
        {
            return null;
        }

        if (fertiliserPrefab == null)
        {
            fertiliserPrefab = Resources.Load<GameObject>("fertiliser");
        }

        return fertiliserPrefab != null
            ? ARFertiliserPickup.Create(fertiliserPrefab, plant.instance, transform, surfacePosition, onPlaced)
            : null;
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

        if (plant.grab.isSelected)
        {
            plant.grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)plant.grab);
        }

        ApplyPrefabTransform(plant);
        if (plant.requestedStage >= 0)
        {
            ShowStageModel(plant, plant.requestedStage);
        }

        CenterPlantOnMarker(plant);
        SnapToNearbyPlane(plant);
        SavePlantTransform(plant);
        return true;
    }

    private static void CenterPlantOnMarker(PlantPlacement plant)
    {
        Renderer[] renderers = VisiblePlantRenderers(plant);
        if (renderers == null || renderers.Length == 0)
        {
            return;
        }

        Vector3 center = GetRendererBounds(renderers, Matrix4x4.identity).center;
        Vector3 correction = plant.placementRoot.position - center;
        correction.y = 0f;
        plant.instance.transform.position += correction;
    }

    private static Renderer[] VisiblePlantRenderers(PlantPlacement plant)
    {
        return plant.stageVisual != null
            ? plant.stageVisual.GetComponentsInChildren<Renderer>(true)
            : plant.defaultRenderers;
    }

    private static Quaternion UprightHeading(Transform marker)
    {
        Vector3 heading = Vector3.ProjectOnPlane(marker.forward, Vector3.up);
        if (heading.sqrMagnitude < 0.01f)
        {
            heading = Vector3.Cross(Vector3.ProjectOnPlane(marker.right, Vector3.up), Vector3.up);
        }

        return Quaternion.LookRotation(heading, Vector3.up);
    }

    private PlantPlacement FindPlacedPlant(string plantID, bool includePending = false)
    {
        foreach (PlantPlacement plant in plants.Values)
        {
            if (plant.instance != null && (includePending || plant.instance.activeInHierarchy) &&
                plant.data != null && plant.data.plantID == plantID)
            {
                return plant;
            }
        }

        return null;
    }

    private static string PlacementKey(PlantPlacement plant)
    {
        // A prefab with a corrected default pose can opt out of older saved placements.
        string key = "Plant_" + plant.prefab.name.Trim() + "_upright";
        int version = plant.data != null ? plant.data.PlacementVersion : 0;
        return version > 0 ? key + "_v" + version : key;
    }

    private static void SavePlantTransform(PlantPlacement plant)
    {
        Transform pose = plant.instance.transform;
        SavedPlantTransform data = new SavedPlantTransform
        {
            position = pose.localPosition,
            rotation = pose.localEulerAngles
        };

        PlayerPrefs.SetString(PlacementKey(plant), JsonUtility.ToJson(data));
        PlayerPrefs.Save();
    }

    private static bool LoadPlantTransform(PlantPlacement plant)
    {
        string json = PlayerPrefs.GetString(PlacementKey(plant), "");
        if (string.IsNullOrEmpty(json))
        {
            ApplyPrefabTransform(plant);
            return false;
        }

        SavedPlantTransform data = JsonUtility.FromJson<SavedPlantTransform>(json);
        Vector3 savedOffset = data.position - plant.prefab.transform.localPosition;
        if (plant.placementRoot.TransformVector(savedOffset).sqrMagnitude > 0.09f)
        {
            ApplyPrefabTransform(plant);
            return false;
        }

        plant.instance.transform.SetLocalPositionAndRotation(data.position, Quaternion.Euler(data.rotation));
        plant.instance.transform.localScale = plant.prefab.transform.localScale;
        return true;
    }

    private static void ApplyPrefabTransform(PlantPlacement plant)
    {
        Transform original = plant.prefab.transform;
        Quaternion rotation = original.localRotation;
        if (plant.data != null && plant.data.AlignMeshXAsUp &&
            plant.prefab.TryGetComponent<MeshFilter>(out MeshFilter filter) && filter.sharedMesh != null)
        {
            // This mesh was authored lying along X with its base at the origin.
            float direction = Mathf.Sign(filter.sharedMesh.bounds.center.x);
            rotation = Quaternion.FromToRotation(Vector3.right * direction, Vector3.up);
        }

        plant.instance.transform.SetLocalPositionAndRotation(original.localPosition, rotation);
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
        if (growthManager != null)
        {
            growthManager.StageChanged -= UpdatePlantStage;
        }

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

