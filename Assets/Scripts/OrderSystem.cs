using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Firebase.Auth;
using Firebase.Database;
using TMPro;
using UnityEngine;

public class OrderSystem : MonoBehaviour
{
    public PlantPrice[] plants;
    public GameObject[] orderBoxes;
    public TMP_Text[] orderNumbers;
    public TMP_Text[] plantNames;
    public TMP_Text[] detailsTexts;
    public GameObject emptyOrders;

    [SerializeField] private GameObject orderPlacedPage;
    [SerializeField] private GameObject myOrdersPage;

    private readonly Dictionary<GameObject, TMP_Text> messages = new Dictionary<GameObject, TMP_Text>();
    private bool placingOrder;
    private int loadVersion;

    public async void SaveOrder(int plantIndex)
    {
        if (placingOrder || plantIndex < 0 || plantIndex >= plants.Length || plants[plantIndex] == null)
        {
            return;
        }

        PlantPrice plant = plants[plantIndex];
        GameObject seedPage = plant.gameObject;
        FirebaseUser user = FirebaseAuth.DefaultInstance.CurrentUser;
        if (user == null)
        {
            ShowMessage(seedPage, "Sign in to place an order.");
            return;
        }

        int quantity = plant.GetQuantity();
        double price = plant.price;
        string plantName = Regex.Replace(Regex.Replace(seedPage.name, "Seeds$", ""), "(?<=[a-z])(?=[A-Z])", " ");
        string orderNumber = "LR" + UnityEngine.Random.Range(100000, 1000000);
        var details = new Dictionary<string, object>
        {
            { "plantName", plantName },
            { "quantity", quantity },
            { "price", price },
            { "totalPrice", quantity * price },
            { "orderNumber", orderNumber }
        };

        placingOrder = true;
        ShowMessage(seedPage, "Placing your order…");
        try
        {
            await UserOrders(user.UserId).Push().SetValueAsync(details);
            if (this != null)
            {
                ShowMessage(seedPage, "");
                if (orderPlacedPage != null && seedPage.activeInHierarchy && IsSignedInAs(user.UserId))
                {
                    seedPage.SetActive(false);
                    orderPlacedPage.SetActive(true);
                }
            }
        }
        catch (Exception error)
        {
            if (this != null && IsSignedInAs(user.UserId))
            {
                ShowMessage(seedPage, "Couldn't place the order. Try again.");
            }

            Debug.LogException(error);
        }
        finally
        {
            placingOrder = false;
        }
    }

    public async void LoadOrders()
    {
        int request = ++loadVersion;
        foreach (GameObject box in orderBoxes)
        {
            box.SetActive(false);
        }

        if (emptyOrders != null)
        {
            emptyOrders.SetActive(false);
        }

        FirebaseUser user = FirebaseAuth.DefaultInstance.CurrentUser;
        if (user == null)
        {
            ShowMessage(myOrdersPage, "Sign in to see your orders.");
            return;
        }

        ShowMessage(myOrdersPage, "Loading your orders…");
        try
        {
            DataSnapshot data = await UserOrders(user.UserId).OrderByKey().LimitToLast(orderBoxes.Length).GetValueAsync();
            if (this == null || request != loadVersion || !IsSignedInAs(user.UserId))
            {
                return;
            }

            var orders = new List<DataSnapshot>(data.Children);
            int slot = 0;
            for (int i = orders.Count - 1; i >= 0 && slot < orderBoxes.Length; i--)
            {
                DataSnapshot item = orders[i];
                string number = item.Child("orderNumber").Value?.ToString();
                string name = item.Child("plantName").Value?.ToString();
                object quantity = item.Child("quantity").Value;
                string price = Convert.ToString(item.Child("totalPrice").Value, CultureInfo.InvariantCulture);
                if (string.IsNullOrEmpty(number) || string.IsNullOrEmpty(name) || quantity == null ||
                    !double.TryParse(price, NumberStyles.Float, CultureInfo.InvariantCulture, out double total))
                {
                    continue;
                }

                orderNumbers[slot].text = "Order No. " + number;
                plantNames[slot].text = name;
                detailsTexts[slot].text = $"Quantity: {quantity}  •  Total: ${total:F2}";
                orderBoxes[slot].SetActive(true);
                slot++;
            }

            if (emptyOrders != null)
            {
                emptyOrders.SetActive(slot == 0);
            }

            ShowMessage(myOrdersPage, slot == 0 && emptyOrders == null ? "You haven't placed any orders yet." : "");
        }
        catch (Exception error)
        {
            if (this != null && request == loadVersion && IsSignedInAs(user.UserId))
            {
                ShowMessage(myOrdersPage, "Couldn't load your orders. Open My Orders to try again.");
            }

            Debug.LogException(error);
        }
    }

    private static DatabaseReference UserOrders(string userID)
    {
        return FirebaseDatabase.DefaultInstance.GetReference("Orders").Child(userID);
    }

    private static bool IsSignedInAs(string userID)
    {
        return FirebaseAuth.DefaultInstance.CurrentUser?.UserId == userID;
    }

    private void ShowMessage(GameObject page, string message)
    {
        if (page == null)
        {
            return;
        }

        if (!messages.TryGetValue(page, out TMP_Text label))
        {
            var status = new GameObject("Order Status", typeof(RectTransform), typeof(TextMeshProUGUI));
            status.layer = page.layer;
            var rect = (RectTransform)status.transform;
            rect.SetParent(page.transform, false);
            rect.anchorMin = new Vector2(0.12f, 0.19f);
            rect.anchorMax = new Vector2(0.88f, 0.25f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            label = status.GetComponent<TMP_Text>();
            label.alignment = TextAlignmentOptions.Center;
            label.fontSize = 17;
            label.enableAutoSizing = true;
            label.fontSizeMin = 12;
            label.fontSizeMax = 17;
            label.color = new Color32(63, 49, 42, 255);
            label.raycastTarget = false;
            messages.Add(page, label);
        }

        label.text = message;
        label.gameObject.SetActive(!string.IsNullOrEmpty(message));
    }
}

