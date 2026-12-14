
using UnityEngine;

public class PlantData : MonoBehaviour
{
    // Plant information
    public string plantID;
    public string plantName;
    [SerializeField] private int placementVersion;
    public int PlacementVersion => placementVersion;
    [SerializeField] private bool alignMeshXAsUp;
    public bool AlignMeshXAsUp => alignMeshXAsUp;
    public string description;
    public string careInstructions;

    public Sprite plantImage;

    // L3: Prefabs
    public GameObject seedlingPrefab;
    public GameObject growingPrefab;
    public GameObject maturePrefab;

    // Growth timing in seconds
    public float seedlingDuration = 30f;
    public float growingDuration = 60f;

    // Water statistics
    public float waterPerClick = 50f;
    public float waterDrainPerSecond = 2f;

    // IPL07: Singleton
    public void SelectThisPlant()
    {
        if (PlantGrowthManager.instance != null)
        {
            PlantGrowthManager.instance
                .LoadPlantByID(plantID);
        }
    }
}
