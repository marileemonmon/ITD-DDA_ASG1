using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

internal sealed class ARFertiliserPickup : MonoBehaviour
{
    private GameObject plant;
    private Action onPlaced;

    public static ARFertiliserPickup Create(GameObject prefab, GameObject plant, Transform parent, Vector3 surfacePosition, Action onPlaced)
    {
        GameObject root = new GameObject("Fertiliser");
        root.SetActive(false);
        root.transform.SetParent(parent, false);

        ARFertiliserPickup pickup = root.AddComponent<ARFertiliserPickup>();
        pickup.plant = plant;
        pickup.onPlaced = onPlaced;

        Bounds target = GetPlantBounds(plant);
        float size = Mathf.Clamp(target.size.y * 0.23f, 0.035f, 0.09f);
        root.transform.position = surfacePosition + Vector3.up * (size * 0.7f);

        pickup.AttachModel(prefab, size);
        XRGrabInteractable grab = ImageTracker.ConfigureGrab(root);
        grab.selectExited.AddListener(args =>
        {
            if (!args.isCanceled)
            {
                pickup.TryPlace(size);
            }
        });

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

    private void TryPlace(float size)
    {
        if (plant == null)
        {
            return;
        }

        Bounds target = GetPlantBounds(plant);
        target.Expand(size * 1.4f);
        // Touch dragging can release on the floor just below the pot.
        target.Encapsulate(target.min - Vector3.up * 0.15f);
        if (!target.Contains(transform.position))
        {
            return;
        }

        transform.position = target.center;
        gameObject.SetActive(false);
        onPlaced();
        Destroy(gameObject);
    }

}

