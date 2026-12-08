
using UnityEngine;
using System.Collections;
using TMPro;

public class LoginTransition : MonoBehaviour
{
    public GameObject loginPage;
    public GameObject homePage;
    public TMP_Text messageText;

    private bool isChanging = false;

    void Update()
    {
        if (isChanging || messageText == null)
            return;

        string message = messageText.text.ToLower();

        // Check for successful Login or Sign Up
        if (message.Contains("login successful") ||
            message.Contains("account created") ||
            message.Contains("created successfully") ||
            message.Contains("signup successful"))
        {
            isChanging = true;
            StartCoroutine(ChangePage());
        }
    }

    IEnumerator ChangePage()
    {
        // Wait 5 seconds after the success message appears
        yield return new WaitForSecondsRealtime(5f);

        homePage.SetActive(true);
        loginPage.SetActive(false);
    }
}
