
using UnityEngine;

public class PlantData : MonoBehaviour
{
    [Header("Plant Information")]
    public string plantID;
    public string plantName;

    [TextArea(3, 6)]
    public string description;

    [TextArea(3, 6)]
    public string careInstructions;

    public Sprite plantImage;

    [Header("Growth Models")]
    public GameObject seedlingPrefab;
    public GameObject growingPrefab;
    public GameObject maturePrefab;

    [Header("Growth Duration (Seconds)")]
    public float seedlingDuration = 30f;
    public float growingDuration = 60f;

    [Header("Water Settings")]
    public float waterPerClick = 50f;
    public float waterDrainPerSecond = 2f;

    // IPL07: Access the manager using Singleton
    public void SelectThisPlant()
    {
        if (PlantGrowthManager.instance != null)
        {
            PlantGrowthManager.instance
                .LoadPlantByID(plantID);
        }
    }
}
