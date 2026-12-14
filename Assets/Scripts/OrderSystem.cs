using UnityEngine;
using TMPro;
using Firebase.Auth;
using Firebase.Database;
using System;

public class OrderSystem : MonoBehaviour
{
    public PlantPrice[] plants;
    public TMP_Text orderText;
    public GameObject emptyOrders;
    public GameObject orderDetails;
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
            // save the selected plant information into firebase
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
        // get the user who is currently logged in
        FirebaseUser user = FirebaseAuth.DefaultInstance.CurrentUser;
        if (user == null)
            return;

        try
        {
            // get the orders that the user has saved in firebase
            DataSnapshot data = await FirebaseDatabase.DefaultInstance
                .GetReference("Orders")
                .Child(user.UserId)
                .GetValueAsync();

            orderText.text = "";
            int count = 0;

            // show the order information on my orders page
            foreach (DataSnapshot item in data.Children)
            {
                if (!item.HasChild("orderNumber"))
                    continue;

                orderText.text +=
                    "Order Number: " + item.Child("orderNumber").Value + "\n" +
                    "Plant: " + item.Child("plantName").Value + "\n" +
                    "Quantity: " + item.Child("quantity").Value + "\n" +
                    "Total: $" + Convert.ToDouble(item.Child("totalPrice").Value).ToString("F2") + "\n\n";

                count++;
            }

            // show empty page if there is no order
            emptyOrders.SetActive(count == 0);
            orderDetails.SetActive(count > 0);
        }
        catch (Exception e)
        {
            Debug.LogError(e.Message);
        }
    }
}