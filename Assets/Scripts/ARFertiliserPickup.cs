using System;
using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

internal sealed class ARFertiliserPickup : MonoBehaviour
{
    private const int FertiliserLayer = 1 << 2;
    private GameObject socketObject;
    private Action onPlaced;

    public static ARFertiliserPickup Create(GameObject prefab, GameObject plant, Transform parent, Vector3 surfacePosition, Action onPlaced)
    {
        GameObject root = new GameObject("Fertiliser");
        root.SetActive(false);
        root.transform.SetParent(parent, false);

        ARFertiliserPickup pickup = root.AddComponent<ARFertiliserPickup>();
        pickup.onPlaced = onPlaced;

        Bounds target = GetPlantBounds(plant);
        float size = Mathf.Clamp(target.size.y * 0.23f, 0.035f, 0.09f);
        root.transform.position = surfacePosition + Vector3.up * (size * 0.7f);

        pickup.AttachModel(prefab, size);
        XRGrabInteractable grab = ImageTracker.ConfigureGrab(root);
        // Keep the existing grab layer for the ray; add the socket's dedicated layer.
        grab.interactionLayers = grab.interactionLayers.value | FertiliserLayer;
        pickup.CreateSocket(plant, size);
        grab.firstSelectEntered.AddListener(_ => pickup.socketObject.SetActive(true));

        root.SetActive(true);
        return pickup;
    }

    private void AttachModel(GameObject prefab, float size)
    {
        GameObject model = Instantiate(prefab, transform, false);
        model.transform.localPosition = Vector3.zero;

        Bounds authoredBounds = ImageTracker.GetLocalRendererBounds(gameObject);
        float extent = Mathf.Max(authoredBounds.size.x, authoredBounds.size.y, authoredBounds.size.z);
        if (extent > 0.0001f)
        {
            float scale = size * 1.4f / extent;
            model.transform.localScale *= scale;
            model.transform.localPosition = -authoredBounds.center * scale;
        }
    }

    private static Bounds GetPlantBounds(GameObject target)
    {
        Renderer[] renderers = target.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
        {
            return new Bounds(target.transform.position, Vector3.one * 0.1f);
        }

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }

        return bounds;
    }

    private void CreateSocket(GameObject plant, float pickupSize)
    {
        socketObject = new GameObject("Fertiliser Socket");
        socketObject.SetActive(false);
        Transform socketTransform = socketObject.transform;
        socketTransform.SetParent(plant.transform, false);

        Bounds bounds = ImageTracker.GetLocalRendererBounds(plant);
        socketTransform.localPosition = bounds.center;

        Vector3 scale = socketTransform.lossyScale;
        Vector3 localUnitsPerMetre = new Vector3(
            1f / Mathf.Max(Mathf.Abs(scale.x), 0.001f),
            1f / Mathf.Max(Mathf.Abs(scale.y), 0.001f),
            1f / Mathf.Max(Mathf.Abs(scale.z), 0.001f));

        // Include floor-level releases directly below the pot.
        BoxCollider trigger = socketObject.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.center = Vector3.down * (0.075f * localUnitsPerMetre.y);
        trigger.size = bounds.size + Vector3.Scale(
            new Vector3(pickupSize, pickupSize + 0.15f, pickupSize), localUnitsPerMetre);

        Rigidbody body = socketObject.AddComponent<Rigidbody>();
        body.useGravity = false;
        body.isKinematic = true;

        Transform attach = new GameObject("Fertiliser Attach").transform;
        attach.SetParent(socketTransform, false);
        XRSocketInteractor socket = socketObject.AddComponent<XRSocketInteractor>();
        socket.attachTransform = attach;
        socket.interactionLayers = FertiliserLayer;
        socket.showInteractableHoverMeshes = true;
        socket.selectEntered.AddListener(args =>
        {
            if (args.interactableObject.transform == transform)
            {
                StartCoroutine(ApplyAfterSnap());
            }
        });
    }

    private IEnumerator ApplyAfterSnap()
    {
        // Let the socket move the pickup to its attach point before consuming it.
        yield return null;
        gameObject.SetActive(false);
        onPlaced();
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (socketObject != null)
        {
            Destroy(socketObject);
        }
    }

}

