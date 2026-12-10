
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class MyPlantsManager : MonoBehaviour
{
    [System.Serializable]
    public class PlantSlot
    {
        public GameObject plant;
        public Image plantImage;
        public TMP_Text progressText;
        public Image progressBarFill;
    }

    public PlantSlot[] slots;
    public string[] plantNames;
    public Sprite[] plantPictures;

    private int nextSlot = 0;

    public void AddPlant(string selectedPlant)
    {
        // Check if there is an empty slot
        if (nextSlot >= slots.Length)
            return;

        // Find the picture of the selected plant
        for (int i = 0; i < plantNames.Length; i++)
        {
            if (plantNames[i] == selectedPlant)
            {
                // Display the selected plant
                slots[nextSlot].plantImage.sprite = plantPictures[i];

                // Starting growth progress
                slots[nextSlot].progressText.text = "Level 1\n0%";
                slots[nextSlot].progressBarFill.fillAmount = 0f;

                // Show the plant card
                slots[nextSlot].plant.SetActive(true);

                // Move to the next empty slot
                nextSlot++;
                return;
            }
        }
    }
}
