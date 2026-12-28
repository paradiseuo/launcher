using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace TazUOLauncher;

/// <summary>The launcher's shared colors and controls, for the screens built in code.</summary>
internal static class Ui
{
    public static readonly IBrush Blue = Brush.Parse("#3498DB");
    public static readonly IBrush Text = Brush.Parse("#F2F4F6");
    public static readonly IBrush Dim = Brush.Parse("#AAB2BA");
    public static readonly IBrush Warning = Brush.Parse("#FFC772");
    public static readonly IBrush Error = Brush.Parse("#FC7A68");
    public static readonly IBrush Panel = Brush.Parse("#212121");
    public static readonly IBrush Link = Brush.Parse("#54A9FF");

    public static TextBlock Heading(string text) =>
        new() { Text = text, FontSize = 20, FontWeight = FontWeight.Bold, Foreground = Blue, TextWrapping = TextWrapping.Wrap };

    public static TextBlock Line(string text, IBrush? color = null) =>
        new() { Text = text, FontSize = 13, Foreground = color ?? Dim, TextWrapping = TextWrapping.Wrap };

    public static Button Button(string text, Action onClick, string? kind = null)
    {
        var button = new Button { Content = text };

        if (kind != null)
            button.Classes.Add(kind);

        button.Click += (_, _) => onClick();
        return button;
    }

    public static TextBox Box(string text = "", bool isPassword = false) =>
        new()
        {
            Text = text,
            PasswordChar = isPassword ? '\u2022' : default,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };

    /// <summary>Puts a label over a control.</summary>
    public static StackPanel Field(string label, Control control) =>
        new() { Spacing = 4, Children = { Line(label, Text), control } };

    /// <summary>A checkbox, with an optional explanation under its label.</summary>
    public static CheckBox Check(string label, bool isChecked, string? detail = null)
    {
        var words = new StackPanel { Spacing = 1, Children = { Line(label, Text) } };

        if (detail != null)
        {
            TextBlock small = Line(detail);
            small.FontSize = 12;
            words.Children.Add(small);
        }

        return new CheckBox { Content = words, IsChecked = isChecked, HorizontalAlignment = HorizontalAlignment.Stretch };
    }

    /// <summary>Opens a web page when it's clicked.</summary>
    public static TextBlock WebLink(string text, string url)
    {
        var link = new TextBlock
        {
            Text = text,
            Foreground = Link,
            TextDecorations = TextDecorations.Underline,
            Cursor = new Cursor(StandardCursorType.Hand)
        };
        link.PointerPressed += (_, _) => WebLinks.OpenURLInBrowser(url);
        return link;
    }
}

/// <summary>A small window with a column of controls and a row of buttons at its foot.</summary>
internal abstract class DialogWindow : Window
{
    private readonly TextBlock error = Ui.Line(string.Empty, Ui.Error);

    protected StackPanel Body { get; } = new() { Spacing = 10 };
    protected StackPanel Buttons { get; } = new()
    {
        Orientation = Orientation.Horizontal,
        Spacing = 8,
        HorizontalAlignment = HorizontalAlignment.Right,
        Margin = new Thickness(0, 8, 0, 0)
    };

    /// <summary>Whether the player finished the window, rather than closing it.</summary>
    public bool IsDone { get; private set; }

    protected DialogWindow(string title)
    {
        Title = title;
        Width = 430;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Brushes.Black;
        error.IsVisible = false;
        Content = new StackPanel { Margin = new Thickness(20, 16), Spacing = 10, Children = { Body, error, Buttons } };
    }

    /// <summary>Adds Cancel and the button that finishes the window, which Escape and Enter also press.</summary>
    /// <returns>The button that finishes the window.</returns>
    protected Button AddButtons(string done, Action onDone)
    {
        Button cancel = Ui.Button("Cancel", Close);
        cancel.IsCancel = true;
        Button finish = Ui.Button(done, onDone, "primary");
        finish.IsDefault = true;
        Buttons.Children.Add(cancel);
        Buttons.Children.Add(finish);
        return finish;
    }

    protected void ShowError(string? text) => ShowMessage(text, Ui.Error);

    /// <summary>Shows a line above the buttons, in place of any that's there.</summary>
    protected void ShowMessage(string? text, IBrush color)
    {
        error.Text = text;
        error.Foreground = color;
        error.IsVisible = !string.IsNullOrEmpty(text);
    }

    protected void Finish()
    {
        IsDone = true;
        Close();
    }
}
