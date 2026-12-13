using UnityEngine;
using TMPro;
using Firebase.Auth;
using Firebase.Database;
using System;

public class OrderSystem : MonoBehaviour
{
    // get the price script from the 6 plant pages
    public PlantPrice[] plants = new PlantPrice[6];

    // UI for my orders page
    public TMP_Text orderText;
    public GameObject emptyOrders;
    public GameObject orderDetails;

    // names of the plants
    string[] plantNames = {
        "Ficus Seeds",
        "Echeveria Seeds",
        "White Daisy Seeds",
        "Purple Angelonia Seeds",
        "Aloe Vera Seeds",
        "Stringy Stonecrop Seeds"
    };

    bool saving = false;


    public async void SaveOrder(int plantIndex)
    {
        // get the user who is logged in
        FirebaseUser user = FirebaseAuth.DefaultInstance.CurrentUser;

        if (user == null || saving)
            return;

        // check which plant the user selected
        if (plantIndex < 0 || plantIndex >= plants.Length ||
            plants[plantIndex] == null)
            return;

        saving = true;

        // get the quantity and price from PlantPrice
        PlantPrice plant = plants[plantIndex];

        SeedOrder order = new SeedOrder();

        // save the selected plant information
        order.plantName = plantNames[plantIndex];
        order.quantity = plant.GetQuantity();
        order.unitPrice = plant.price;
        order.totalPrice = plant.price * order.quantity;

        // generate a collection code
        order.collectionCode = "LR" +
            Guid.NewGuid().ToString("N").Substring(0, 8).ToUpper();

        // save the order details
        order.status = "Order Placed";
        order.collectionMethod = "Collect in Store";
        order.paymentMethod = "Pay Upon Collection";
        order.date = DateTime.Now.ToString("dd MMM yyyy");

        try
        {
            // save the order under the user's account
            DatabaseReference orderRef = FirebaseDatabase.DefaultInstance
                .GetReference("Orders")
                .Child(user.UserId)
                .Push();

            // convert the order information to JSON
            string json = JsonUtility.ToJson(order);

            // save the JSON data to Firebase
            await orderRef.SetRawJsonValueAsync(json);

            Debug.Log("Order saved");
        }
        catch (Exception e)
        {
            // show error if order cannot be saved
            Debug.LogError(e.Message);
        }

        saving = false;
    }
}
