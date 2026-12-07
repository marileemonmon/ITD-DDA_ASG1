using UnityEngine;
using Firebase.Auth;
using TMPro;
using Firebase.Extensions;
using Firebase.Database;
using System;
using UnityEngine.SceneManagement;
using Firebase;

public class MyAuthScripts : MonoBehaviour
{
    public TMP_InputField emailInput;

    public TMP_InputField passwordInput;

    public TMP_InputField aliasInput;

    public TMP_Text errorText;

    public void Start()
    {
        FirebaseAuth.DefaultInstance.StateChanged += AuthStateChangedHandler;
    }
    private void AuthStateChangedHandler(object sender, EventArgs e)
    {
        if (FirebaseAuth.DefaultInstance.CurrentUser != null)
        {
            Debug.Log($"User is logged in, user ID is {FirebaseAuth.DefaultInstance.CurrentUser.UserId}");
            //SceneManager.LoadScene("GameScene");

        }
        else
        {
            Debug.Log(" User is not logged in");
        }
    }

    public bool CheckEmailAndPasswordInputs()
    {
        if (emailInput.text.Length == 0)
        {
            errorText.text = "Please enter an email address";
            return false;
        }
        else if (passwordInput.text.Length == 0)
        {
            errorText.text = "Please enter a password";
            return false;
        }
        else if (passwordInput.text.Length < 8)
        {
            errorText.text = "Please enter a password of at least 8 characters long";
            return false;
        }
        return true;

    }

    public void Signup()
    {
        if (aliasInput.text.Length == 0)
        {
            errorText.text = "Please enter an alias";
            return;
        }

        if (CheckEmailAndPasswordInputs() == false) return;

        FirebaseAuth.DefaultInstance
        .CreateUserWithEmailAndPasswordAsync(emailInput.text, passwordInput.text)
        .ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted)  //a task has failed because an error (exception) occurred while running it.
            {
                errorText.text = task.Exception.Message;

                //converting the base exception into a Firebase Exception
                var firebaseException = task.Exception.GetBaseException() as FirebaseException;
                //Converting the int ErrorCode into an AuthError enum
                var authError = (AuthError)firebaseException.ErrorCode;

                switch (authError)
                {
                    case AuthError.MissingEmail:
                        errorText.text = "Please enter an email address";
                        break;
                    case AuthError.MissingPassword:
                        errorText.text = "Please enter a password";
                        break;
                    case AuthError.InvalidEmail:
                        errorText.text = "Please enter a valid email address";
                        break;
                    case AuthError.EmailAlreadyInUse:
                        errorText.text = "This email address is already in use";
                        break;
                    case AuthError.WeakPassword:
                        errorText.text = "The password is too weak, please enter a stronger password";
                        break;
                    default:
                        errorText.text = "Unknown error, please try again";
                        break;
                }
            }
            else if (task.IsCanceled)
            {
                errorText.text = "Signup cancelled";
            }

            else
            {
                var user = task.Result.User;
                errorText.text = $"Sign up successful, new user ID is {user.UserId}";

                var player = new Player();
                player.name = aliasInput.text;
                player.character = "oreo";
                player.position = Vector3.zero;

                var json = JsonUtility.ToJson(player);

                FirebaseDatabase.DefaultInstance
                .GetReference("players")
                    .Child(user.UserId)
                    .SetRawJsonValueAsync(json);
            }

        });

    }

    public void Login()
    {
        if (CheckEmailAndPasswordInputs() == false) return;

        FirebaseAuth.DefaultInstance
        .SignInWithEmailAndPasswordAsync(emailInput.text, passwordInput.text)
            .ContinueWithOnMainThread(task =>
            {
                if (task.IsFaulted)  //a task has failed because an error (exception) occurred while running it.
                {
                    errorText.text = task.Exception.Message;

                    //converting the base exception into a Firebase Exception
                    var firebaseException = task.Exception.GetBaseException() as FirebaseException;
                    //Converting the int ErrorCode into an AuthError enum
                    var authError = (AuthError)firebaseException.ErrorCode;

                    switch (authError)
                    {
                        case AuthError.MissingEmail:
                            errorText.text = "Please enter an email address";
                            break;
                        case AuthError.MissingPassword:
                            errorText.text = "Please enter a password";
                            break;
                        case AuthError.InvalidEmail:
                            errorText.text = "Please enter a valid email address";
                            break;
                        default:
                            errorText.text = "Unknown error, please try again";
                            break;
                    }
                }
                else if (task.IsCanceled)
                {
                    errorText.text = "Login cancelled";
                }

                else
                {
                    var user = task.Result.User;
                    errorText.text = $"Login successful, user ID is {user.UserId}";
                }

            });
    }

    public void ForgotPassword()
    {
        if (emailInput.text.Length == 0)
        {
            errorText.text = "Please enter an email address";
            return;
        }

        FirebaseAuth.DefaultInstance
        .SendPasswordResetEmailAsync(emailInput.text)
        .ContinueWithOnMainThread(task =>
        {

            if (task.IsFaulted)  //a task has failed because an error (exception) occurred while running it.
            {
                errorText.text = task.Exception.Message;
            }
            else if (task.IsCanceled)
            {
                errorText.text = "Forgot password cancelled";
            }

            else
            {
                errorText.text = "Please check your email for password reset instructions";

            }
        });

    }

    public void Signout()
    {
        FirebaseAuth.DefaultInstance.SignOut();
    }
}
