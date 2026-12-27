using System;
using System.Linq;
using Avalonia.Controls;

namespace TazUOLauncher;

/// <summary>Why <see cref="AccountWindow"/> is asking for a login.</summary>
internal enum LoginReason
{
    /// <summary>The player has no account yet. The server makes it at the first login.</summary>
    New,

    /// <summary>The player already has an account.</summary>
    Existing,
    ChangePassword,

    /// <summary>The settings came from another computer, whose key they were encrypted with.</summary>
    Lost
}

/// <summary>Asks for a username and password, or for only a new password.</summary>
internal sealed class AccountWindow : DialogWindow
{
    /// <summary>The longest name or password the game can send.</summary>
    private const int MAX_LENGTH = 30;

    // What the server refuses in a new username (AccountHandler.cs).
    private const string FORBIDDEN = "<>:\"/\\|?* ";

    private readonly LoginReason reason;
    private readonly TextBox username = Ui.Box();
    private readonly TextBox password = Ui.Box(isPassword: true);
    private readonly TextBox again = Ui.Box(isPassword: true);

    public string Username => (username.Text ?? string.Empty).Trim();
    public string Password => password.Text ?? string.Empty;

    private bool AsksName => reason != LoginReason.ChangePassword;
    private bool AsksTwice => reason is LoginReason.New or LoginReason.ChangePassword;

    public AccountWindow(LoginReason reason, string name = "") : base(TitleFor(reason, name))
    {
        this.reason = reason;
        username.MaxLength = password.MaxLength = again.MaxLength = MAX_LENGTH;

        if (Explain(reason) is { } text)
            Body.Children.Add(Ui.Line(text));

        if (AsksName)
            Body.Children.Add(Ui.Field("Username", username));

        Body.Children.Add(Ui.Field(reason == LoginReason.ChangePassword ? "New password" : "Password", password));

        if (AsksTwice)
            Body.Children.Add(Ui.Field("Password again", again));

        AddButtons(reason switch { LoginReason.New => "Create", LoginReason.Existing => "Add", _ => "Save" }, Check);
        Opened += (_, _) => (AsksName ? username : password).Focus();
    }

    /// <summary>Fills the boxes in and presses the button, to show the window's messages in the screen check.</summary>
    internal void Try(string name, string pass, string passAgain)
    {
        username.Text = name;
        password.Text = pass;
        again.Text = passAgain;
        Check();
    }

    private static string TitleFor(LoginReason reason, string name) => reason switch
    {
        LoginReason.New => "New Account",
        LoginReason.Existing => "Existing Account",
        LoginReason.ChangePassword => $"New Password for {name}",
        _ => $"Log In to {name} Again"
    };

    private static string? Explain(LoginReason reason) => reason switch
    {
        LoginReason.New => "Choose a username and password. Your account is made the first time you log in.",
        LoginReason.Existing => "Enter the username and password of an account you already have.",
        LoginReason.ChangePassword => "This changes the password the launcher uses, not the one on the server.",
        _ => "This account was saved on another computer. Enter its username and password again."
    };

    private void Check()
    {
        string? problem = FindProblem();
        ShowError(problem);

        if (problem == null)
            Finish();
    }

    private string? FindProblem()
    {
        if (AsksName)
        {
            if (Username.Length == 0)
                return CONSTANTS.LOGIN_USERNAME_MISSING;

            if (!IsTypeable(Username) || Username.Any(FORBIDDEN.Contains) || Username.EndsWith('.') || Username.StartsWith('-'))
                return CONSTANTS.LOGIN_BAD_USERNAME;

            if (reason != LoginReason.Lost && LauncherData.Current.Find(Username) is { IsRemoved: false })
                return CONSTANTS.LOGIN_DUPLICATE;
        }

        if (Password.Length == 0)
            return CONSTANTS.LOGIN_PASSWORD_MISSING;

        if (!IsTypeable(Password))
            return CONSTANTS.LOGIN_BAD_PASSWORD;

        return AsksTwice && Password != (again.Text ?? string.Empty) ? CONSTANTS.LOGIN_PASSWORDS_DIFFER : null;
    }

    private static bool IsTypeable(string text) => text.All(letter => letter is >= ' ' and < (char)0x7F);
}
