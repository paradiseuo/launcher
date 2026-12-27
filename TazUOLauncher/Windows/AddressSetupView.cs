using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;

namespace TazUOLauncher;

/// <summary>Asks for the server's address on the first start, and again when the server moves.</summary>
public sealed class AddressSetupView : UserControl
{
    private readonly TextBox address = Ui.Box();
    private readonly TextBlock message = Ui.Line(string.Empty, Ui.Warning);
    private readonly Button go;

    /// <summary>An address that didn't answer, which a second press accepts anyway.</summary>
    private string? unanswered;

    /// <summary>Raised once an address is saved.</summary>
    public event Action? Done;

    public AddressSetupView()
    {
        go = Ui.Button("Continue", Continue, "primary");
        go.HorizontalAlignment = HorizontalAlignment.Right;
        address.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
                Continue();
        };

        Content = new StackPanel
        {
            Width = 400,
            Spacing = 12,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            Children =
            {
                Ui.Heading("Server Address"),
                Ui.Line("Enter the address you were given. You only need to do this once."),
                address,
                message,
                go
            }
        };
    }

    /// <summary>Fills in the address to start from.</summary>
    public void Suggest(string text)
    {
        address.Text = text;
        Avalonia.Threading.Dispatcher.UIThread.Post(() => address.Focus());
    }

    private async void Continue()
    {
        string text = (address.Text ?? string.Empty).Trim();

        if (!ServerAddress.TryParse(text, out ServerAddress server))
        {
            message.Text = CONSTANTS.ADDRESS_INVALID;
            return;
        }

        if (text != unanswered)
        {
            go.IsEnabled = false;
            message.Text = CONSTANTS.ADDRESS_CHECKING;
            bool answers = await server.AnswersAsync();
            go.IsEnabled = true;

            if (!answers)
            {
                unanswered = text;
                message.Text = CONSTANTS.ADDRESS_NO_ANSWER;
                return;
            }
        }

        message.Text = string.Empty;
        LauncherData.Current.SetServerAddress(text);
        Done?.Invoke();
    }
}
