using UnityEngine;
using TMPro;

public class PlantPrice : MonoBehaviour
{
    public TMP_Text amount;
    public TMP_Text totalPrice;
    public float price = 12f;
    int quantity = 1;
    void Start()
    {
        // show the price and quantity when the page starts
        UpdatePrice();
    }
    public void Add()
    {
        quantity++;
        UpdatePrice();
    }
    public void Minus()
    {
        // quantity cannot be less than 1
        if (quantity > 1)
        {
            quantity--;
            UpdatePrice();
        }
    }
    void UpdatePrice()
    {
        // update the quantity shown on the page
        amount.text = quantity.ToString();

        // multiply the price with quantity to get total price
        totalPrice.text = "$" + (price * quantity).ToString("F2");
    }

    // allows my order script to get the quantity selected by the user
    public int GetQuantity()
    {
        return quantity;
    }
    void OnDisable()
    {
        // reset the quantity when leaving the page
        quantity = 1;
        UpdatePrice();
    }
}
