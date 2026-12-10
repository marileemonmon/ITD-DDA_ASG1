using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class PlantRecognisedUI : MonoBehaviour
{
    // UI pages
    public GameObject ARScanPage;
    public GameObject ARRecognisedPage;
    public GameObject PlantsPage;

    // Plant image and information
    public Image PlantImage;
    public TMP_Text plant_info;

    // Plant information
    public string[] displayNames;
    public string[] descriptions;

    public MyPlantsManager myPlantsManager;

    // Remember which plant is scanned
    string selectedPlant = "";
    string lastPlant = "";

    // Show the plant after scanning its card
    public void ShowPlant(string name)
    {
        if (!ARScanPage.activeInHierarchy || name == lastPlant)
            return;

        // Find the plant name
        for (int i = 0; i < myPlantsManager.plantNames.Length; i++)
        {
            if (myPlantsManager.plantNames[i] == name)
            {
                selectedPlant = name;

                // Change the image and text
                PlantImage.sprite = myPlantsManager.plantPictures[i];
                // Show the plant name and description
                plant_info.text = "<size=15><b>" + displayNames[i] +
                                  "</b></size>\n<size=11>" +
                                  descriptions[i] + "</size>";

                // Open the recognised page
                ARScanPage.SetActive(false);
                ARRecognisedPage.SetActive(true);

                return;
            }
        }
    }

    // Go back to scan another card
    public void ScanAnother()
    {
        lastPlant = selectedPlant;
        selectedPlant = "";

        ARRecognisedPage.SetActive(false);
        ARScanPage.SetActive(true);
    }

    // Allow the same card to be scanned again
    public void ImageLost(string name)
    {
        if (lastPlant == name)
        {
            lastPlant = "";
        }
    }

    // Select the recognised plant
    public void SelectPlant()
    {
        if (selectedPlant == "")
            return;

        // Add the selected plant to My Plants
        myPlantsManager.AddPlant(selectedPlant);

        lastPlant = selectedPlant;
        selectedPlant = "";

        // Open My Plants page
        ARRecognisedPage.SetActive(false);
        PlantsPage.SetActive(true);
    }
}
