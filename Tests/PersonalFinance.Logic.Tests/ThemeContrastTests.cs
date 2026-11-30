using System.Globalization;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PersonalFinance.Logic.Tests;

[TestClass]
public class ThemeContrastTests
{
    private static readonly string[] BackgroundKeys =
    [
        "AppBackgroundBrush",
        "SurfaceCardBrush",
        "SurfaceAltBrush"
    ];

    [TestMethod]
    public void TextAndAccentTextBrushes_MeetWcagAaContrast_InDarkAndLightThemes()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Themes", "Colors.xaml");
        Assert.IsTrue(File.Exists(path), $"Colors.xaml not copied to test output: {path}");

        XDocument doc = XDocument.Load(path);
        XNamespace xNs = "http://schemas.microsoft.com/winfx/2006/xaml";
        XNamespace xamlNs = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

        var dictionaries = doc.Descendants(xamlNs + "ResourceDictionary")
            .Where(d => d.Attribute(xNs + "Key") != null)
            .ToDictionary(
                d => d.Attribute(xNs + "Key")!.Value,
                d => d.Elements(xamlNs + "SolidColorBrush")
                    .ToDictionary(
                        b => b.Attribute(xNs + "Key")!.Value,
                        b => b.Attribute("Color")!.Value));

        Assert.IsTrue(dictionaries.ContainsKey("Default"), "Missing Dark ('Default') theme dictionary.");
        Assert.IsTrue(dictionaries.ContainsKey("Light"), "Missing Light theme dictionary.");

        foreach (string theme in new[] { "Default", "Light" })
        {
            var colors = dictionaries[theme];

            foreach (string fg in new[] { "TextPrimaryBrush", "TextSecondaryBrush" })
            {
                foreach (string bg in BackgroundKeys)
                {
                    AssertContrastAtLeast45(theme, colors, fg, bg);
                }
            }

            (string TextKey, string BadgeBgKey)[] accentPairs =
            [
                ("AccentMintTextBrush", "AccentMintBgBrush"),
                ("AccentRedTextBrush", "AccentRedBgBrush"),
                ("AccentPurpleTextBrush", "AccentPurpleBgBrush"),
                ("AccentYellowTextBrush", "AccentYellowBgBrush")
            ];

            foreach (var (textKey, badgeBgKey) in accentPairs)
            {
                foreach (string bg in BackgroundKeys)
                {
                    AssertContrastAtLeast45(theme, colors, textKey, bg);
                }
                AssertContrastAtLeast45(theme, colors, textKey, badgeBgKey);
            }
        }
    }

    private static void AssertContrastAtLeast45(
        string theme,
        IReadOnlyDictionary<string, string> colors,
        string foregroundKey,
        string backgroundKey)
    {
        double ratio = ComputeContrastRatio(colors[foregroundKey], colors[backgroundKey]);
        Assert.IsTrue(
            ratio >= 4.5,
            $"[{theme}] {foregroundKey} ({colors[foregroundKey]}) on {backgroundKey} ({colors[backgroundKey]}) contrast {ratio:F2}:1 is below 4.5:1.");
    }

    private static double ComputeContrastRatio(string hex1, string hex2)
    {
        double l1 = RelativeLuminance(hex1);
        double l2 = RelativeLuminance(hex2);
        return (Math.Max(l1, l2) + 0.05) / (Math.Min(l1, l2) + 0.05);
    }

    private static double RelativeLuminance(string hex)
    {
        string raw = hex.TrimStart('#');
        if (raw.Length == 8) raw = raw[2..];

        double r = Linearize(byte.Parse(raw[0..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0);
        double g = Linearize(byte.Parse(raw[2..4], NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0);
        double b = Linearize(byte.Parse(raw[4..6], NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0);

        return 0.2126 * r + 0.7152 * g + 0.0722 * b;
    }

    private static double Linearize(double channel) =>
        channel <= 0.03928 ? channel / 12.92 : Math.Pow((channel + 0.055) / 1.055, 2.4);
}
