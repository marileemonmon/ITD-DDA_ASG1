using UnityEngine;
using TMPro;
using Firebase.Auth;
using Firebase.Database;
using System;

public class OrderSystem : MonoBehaviour
{
    public PlantPrice[] plants;
    public GameObject[] orderBoxes;
    public TMP_Text[] orderNumbers;
    public TMP_Text[] plantNames;
    public TMP_Text[] detailsTexts;
    public GameObject emptyOrders;
    public async void SaveOrder(int plantIndex)
    {
        // get the plant that the user selected
        if (plantIndex < 0 || plantIndex >= plants.Length)
            return;

        PlantPrice plant = plants[plantIndex];
        if (plant == null)
            return;

        // get the quantity and calculate the total price
        int quantity = plant.GetQuantity();
        float total = quantity * plant.price;

        // generate a random order number
        string orderNumber = "LR" + UnityEngine.Random.Range(100000, 1000000);

        // get the user who is currently logged in
        FirebaseUser user = FirebaseAuth.DefaultInstance.CurrentUser;

        if (user == null)
            return;

        DatabaseReference order = FirebaseDatabase.DefaultInstance
            .GetReference("Orders")
            .Child(user.UserId)
            .Push();
        try
        {
            // save the plant order into firebase
            await order.Child("plantName").SetValueAsync(plant.gameObject.name);
            await order.Child("quantity").SetValueAsync(quantity);
            await order.Child("price").SetValueAsync(plant.price);
            await order.Child("totalPrice").SetValueAsync(total);
            await order.Child("orderNumber").SetValueAsync(orderNumber);

            Debug.Log("Order placed successfully");
        }
        catch (Exception e)
        {
            Debug.LogError(e.Message);
        }
    }
    public async void LoadOrders()
    {
        // hide the order boxes first
        for (int i = 0; i < orderBoxes.Length; i++)
        {
            orderBoxes[i].SetActive(false);
        }

        // get the user who is currently logged in
        FirebaseUser user = FirebaseAuth.DefaultInstance.CurrentUser;

        if (user == null)
            return;
        try
        {
            // get the last 4 orders from firebase
            DataSnapshot data = await FirebaseDatabase.DefaultInstance
                .GetReference("Orders")
                .Child(user.UserId)
                .OrderByKey()
                .LimitToLast(4)
                .GetValueAsync();

            int slot = 0;

            // show the orders in the boxes
            foreach (DataSnapshot item in data.Children)
            {
                if (slot >= orderBoxes.Length)
                    break;
                if (!item.HasChild("orderNumber"))
                    continue;
                // show the order number
                orderNumbers[slot].text = "Order No. " +
                    item.Child("orderNumber").Value;

                // show the plant name
                plantNames[slot].text =
                    item.Child("plantName").Value.ToString();

                // show the quantity and total price
                detailsTexts[slot].text =
                    "Quantity: " + item.Child("quantity").Value +
                    "  •  Total: $" +
                    Convert.ToDouble(item.Child("totalPrice").Value).ToString("F2");
                // show the box with the order information
                orderBoxes[slot].SetActive(true);
                slot++;
            }
            // show empty message if there is no order
            if (emptyOrders != null)
                emptyOrders.SetActive(slot == 0);
        }
        catch (Exception e)
        {
            Debug.LogError(e.Message);
        }
    }
}