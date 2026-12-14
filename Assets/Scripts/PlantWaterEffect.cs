using UnityEngine;
using UnityEngine.UI;

internal class PlantWaterEffect : MonoBehaviour
{
    private ParticleSystem droplets;
    private Material material;
    private Texture2D texture;

    public void Play(GameObject plant)
    {
        if (droplets == null)
        {
            CreateParticles();
        }

        Bounds bounds = new Bounds(plant.transform.position, Vector3.one * 0.1f);
        Renderer[] renderers = plant.GetComponentsInChildren<Renderer>();
        bool foundBounds = false;
        foreach (Renderer renderer in renderers)
        {
            if (!renderer.enabled)
            {
                continue;
            }

            if (foundBounds)
            {
                bounds.Encapsulate(renderer.bounds);
            }
            else
            {
                bounds = renderer.bounds;
                foundBounds = true;
            }
        }

        float plantHeight = Mathf.Clamp(bounds.size.y, 0.06f, 0.75f);
        float sprayWidth = Mathf.Clamp(Mathf.Max(bounds.extents.x, bounds.extents.z) * 0.75f, 0.02f, 0.25f);
        Vector3 top = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);

        droplets.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        droplets.Play(false);
        for (int i = 0; i < 32; i++)
        {
            Vector2 offset = Random.insideUnitCircle * sprayWidth;
            ParticleSystem.EmitParams drop = new ParticleSystem.EmitParams
            {
                position = top + new Vector3(offset.x, plantHeight * Random.Range(0.15f, 0.85f), offset.y),
                velocity = Vector3.down * Random.Range(0.24f, 0.48f),
                startLifetime = Random.Range(0.35f, 0.75f),
                startSize = Mathf.Clamp(plantHeight * Random.Range(0.08f, 0.15f), 0.012f, 0.045f),
                startColor = new Color32(112, 190, 234, 255)
            };
            droplets.Emit(drop, 1);
        }
    }

    private void CreateParticles()
    {
        GameObject emitter = new GameObject("Water Droplets");
        emitter.SetActive(false);
        emitter.transform.SetParent(transform, false);
        droplets = emitter.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = droplets.main;
        main.playOnAwake = false;
        main.loop = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 0.12f;

        ParticleSystem.EmissionModule emission = droplets.emission;
        emission.enabled = false;
        ParticleSystem.SizeOverLifetimeModule size = droplets.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 1f), new Keyframe(0.7f, 0.85f), new Keyframe(1f, 0f)));

        ParticleSystemRenderer renderer = emitter.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.velocityScale = 0.15f;
        renderer.lengthScale = 1.6f;
        texture = CreateDropTexture();
        material = new Material(Graphic.defaultGraphicMaterial) { mainTexture = texture };
        renderer.sharedMaterial = material;
        emitter.SetActive(true);
    }

    private static Texture2D CreateDropTexture()
    {
        const int resolution = 16;
        Texture2D drop = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[resolution * resolution];
        for (int y = 0; y < resolution; y++)
        {
            for (int x = 0; x < resolution; x++)
            {
                Vector2 point = new Vector2(x + 0.5f, y + 0.5f) / resolution * 2f - Vector2.one;
                pixels[y * resolution + x] = new Color(1f, 1f, 1f, Mathf.Clamp01((1f - point.magnitude) * 5f));
            }
        }
        drop.SetPixels(pixels);
        drop.Apply(false, true);
        return drop;
    }

    private void OnDestroy()
    {
        Destroy(material);
        Destroy(texture);
    }
}

