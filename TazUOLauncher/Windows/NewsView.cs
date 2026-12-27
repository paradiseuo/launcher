using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace TazUOLauncher;

/// <summary>Draws the patch notes.</summary>
internal static class NewsView
{
    private static readonly Regex NewsLink = new(@"\[(?<text>[^\[\]\n]*)\]\((?<url>[^)\n]*)\)");
    private static readonly Regex NewsEmphasis = new(@"\*{1,2}(?<text>[^*\n]+?)\*{1,2}");

    /// <summary>
    /// Fills the panel from the patch notes' markdown, one wrapping text block per heading, bullet, or line.
    /// Native text is measured and drawn with the same font, so no line can run past the panel's edge.
    /// </summary>
    public static void Fill(StackPanel panel, string markdown)
    {
        panel.Children.Clear();

        foreach (string raw in markdown.Replace("\r\n", "\n").Split('\n'))
        {
            string line = raw.TrimEnd();

            if (line.Length == 0)
                continue;

            int indent = line.Length - line.TrimStart().Length;
            string text = line.Trim();

            if (text.StartsWith("### "))
                panel.Children.Add(NewsText(text[4..], 14, "#AB7100", FontWeight.Bold, new Thickness(0, 8, 0, 0)));
            else if (text.StartsWith("## "))
                panel.Children.Add(NewsText(text[3..], 16, "#3498db", FontWeight.Bold, new Thickness(0, 12, 0, 2)));
            else if (text.StartsWith("# "))
                panel.Children.Add(NewsText(text[2..], 20, "#3498db", FontWeight.Bold, new Thickness(0, 0, 0, 4)));
            else if (text.StartsWith("- ") || text.StartsWith("* "))
                panel.Children.Add(NewsBullet(text[2..], indent / 2));
            else
                panel.Children.Add(NewsText(text, 13, "#FFFFFF", FontWeight.Normal, new Thickness(0, 4, 0, 0)));
        }

        // Room at the bottom so the last line clears the panel's edge when scrolled all the way down.
        panel.Children.Add(new Border { Height = 24 });
    }

    private static string NewsPlain(string text)
    {
        string unlinked = NewsLink.Replace(text, "${text} (${url})");
        return NewsEmphasis.Replace(unlinked, "${text}");
    }

    private static TextBlock NewsText(string text, double size, string color, FontWeight weight, Thickness margin)
    {
        return new TextBlock
        {
            Text = NewsPlain(text),
            TextWrapping = TextWrapping.Wrap,
            FontSize = size,
            FontWeight = weight,
            Foreground = Brush.Parse(color),
            Margin = margin
        };
    }

    private static Control NewsBullet(string text, int level)
    {
        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*"),
            Margin = new Thickness(8 + 16 * level, 0, 0, 0)
        };

        var dot = new TextBlock { Text = "\u2022", FontSize = 13, Foreground = Brushes.White, Margin = new Thickness(0, 0, 6, 0) };
        TextBlock body = NewsText(text, 13, "#FFFFFF", FontWeight.Normal, new Thickness(0));

        Grid.SetColumn(dot, 0);
        Grid.SetColumn(body, 1);
        grid.Children.Add(dot);
        grid.Children.Add(body);

        return grid;
    }
}
