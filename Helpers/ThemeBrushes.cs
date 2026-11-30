using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace AtomFinance.WinUI.Helpers;

/// <summary>
/// Looks up theme-scoped Brush resources matching an element's ActualTheme across all merged dictionaries.
/// </summary>
public static class ThemeBrushes
{
    public static Brush? Find(FrameworkElement element, string key)
    {
        if (Application.Current?.Resources is not ResourceDictionary appResources)
            return null;

        string themeKey = element.ActualTheme == ElementTheme.Light ? "Light" : "Default";
        if (FindInMergedDictionaries(appResources, themeKey, key) is { } themedBrush)
            return themedBrush;

        return appResources.TryGetValue(key, out object? fallbackObj) ? fallbackObj as Brush : null;
    }

    private static Brush? FindInMergedDictionaries(ResourceDictionary root, string themeKey, string key)
    {
        if (root.ThemeDictionaries.TryGetValue(themeKey, out object? directObj) &&
            directObj is ResourceDictionary directDict &&
            directDict.TryGetValue(key, out object? directVal) &&
            directVal is Brush directBrush)
        {
            return directBrush;
        }

        for (int i = root.MergedDictionaries.Count - 1; i >= 0; i--)
        {
            if (FindInMergedDictionaries(root.MergedDictionaries[i], themeKey, key) is { } nestedBrush)
                return nestedBrush;
        }

        return null;
    }
}
