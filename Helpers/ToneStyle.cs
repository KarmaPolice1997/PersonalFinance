using AtomFinance.WinUI.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace AtomFinance.WinUI.Helpers;

/// <summary>
/// Maps semantic <see cref="Tone"/> values on ViewModels/models to theme-aware brushes
/// from Colors.xaml and updates them automatically when the element's theme changes.
/// </summary>
public static class ToneStyle
{
    private static readonly DependencyProperty IsThemeSubscribedProperty =
        DependencyProperty.RegisterAttached("IsThemeSubscribed", typeof(bool), typeof(ToneStyle), new PropertyMetadata(false));

    public static readonly DependencyProperty TextToneProperty =
        DependencyProperty.RegisterAttached("TextTone", typeof(Tone?), typeof(ToneStyle), new PropertyMetadata(null, OnToneChanged));

    public static readonly DependencyProperty BadgeBackgroundToneProperty =
        DependencyProperty.RegisterAttached("BadgeBackgroundTone", typeof(Tone?), typeof(ToneStyle), new PropertyMetadata(null, OnToneChanged));

    public static readonly DependencyProperty AccentBackgroundToneProperty =
        DependencyProperty.RegisterAttached("AccentBackgroundTone", typeof(Tone?), typeof(ToneStyle), new PropertyMetadata(null, OnToneChanged));

    public static readonly DependencyProperty BorderToneProperty =
        DependencyProperty.RegisterAttached("BorderTone", typeof(Tone?), typeof(ToneStyle), new PropertyMetadata(null, OnToneChanged));

    public static Tone? GetTextTone(DependencyObject obj) => (Tone?)obj.GetValue(TextToneProperty);
    public static void SetTextTone(DependencyObject obj, Tone? value) => obj.SetValue(TextToneProperty, value);

    public static Tone? GetBadgeBackgroundTone(DependencyObject obj) => (Tone?)obj.GetValue(BadgeBackgroundToneProperty);
    public static void SetBadgeBackgroundTone(DependencyObject obj, Tone? value) => obj.SetValue(BadgeBackgroundToneProperty, value);

    public static Tone? GetAccentBackgroundTone(DependencyObject obj) => (Tone?)obj.GetValue(AccentBackgroundToneProperty);
    public static void SetAccentBackgroundTone(DependencyObject obj, Tone? value) => obj.SetValue(AccentBackgroundToneProperty, value);

    public static Tone? GetBorderTone(DependencyObject obj) => (Tone?)obj.GetValue(BorderToneProperty);
    public static void SetBorderTone(DependencyObject obj, Tone? value) => obj.SetValue(BorderToneProperty, value);

    private static void OnToneChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement element) return;

        if (!(bool)element.GetValue(IsThemeSubscribedProperty))
        {
            element.SetValue(IsThemeSubscribedProperty, true);
            element.ActualThemeChanged += (s, _) => ApplyAll(s);
            element.Loaded += (s, _) => { if (s is FrameworkElement fe) ApplyAll(fe); };
        }

        ApplyAll(element);
    }

    private static void ApplyAll(FrameworkElement element)
    {
        if (GetTextTone(element) is { } textTone)
        {
            var brush = ResolveBrush(element, textTone switch
            {
                Tone.Positive => "AccentMintTextBrush",
                Tone.Negative => "AccentRedTextBrush",
                Tone.Info => "AccentPurpleTextBrush",
                Tone.Warning => "AccentYellowTextBrush",
                _ => "TextSecondaryBrush"
            });

            if (brush != null)
            {
                if (element is TextBlock tb) tb.Foreground = brush;
                else if (element is IconElement icon) icon.Foreground = brush;
            }
        }

        if (GetBadgeBackgroundTone(element) is { } badgeTone)
        {
            var brush = ResolveBrush(element, badgeTone switch
            {
                Tone.Positive => "AccentMintBgBrush",
                Tone.Negative => "AccentRedBgBrush",
                Tone.Info => "AccentPurpleBgBrush",
                Tone.Warning => "AccentYellowBgBrush",
                _ => "SurfaceHighlightBrush"
            });

            if (brush != null)
            {
                if (element is Border border) border.Background = brush;
                else if (element is Panel panel) panel.Background = brush;
            }
        }

        if (GetAccentBackgroundTone(element) is { } accentTone)
        {
            var brush = ResolveBrush(element, accentTone switch
            {
                Tone.Positive => "AccentMintBrush",
                Tone.Negative => "AccentRedBrush",
                Tone.Info => "AccentPurpleBrush",
                Tone.Warning => "AccentYellowBrush",
                _ => "TextSecondaryBrush"
            });

            if (brush != null)
            {
                if (element is Border border) border.Background = brush;
                else if (element is Panel panel) panel.Background = brush;
            }
        }

        if (GetBorderTone(element) is { } borderTone && element is Border targetBorder)
        {
            var brush = ResolveBrush(element, borderTone switch
            {
                Tone.Positive => "AccentMintTextBrush",
                Tone.Negative => "AccentRedTextBrush",
                Tone.Info => "AccentPurpleTextBrush",
                Tone.Warning => "AccentYellowTextBrush",
                _ => "BorderBrush"
            });

            if (brush != null)
                targetBorder.BorderBrush = brush;
        }
    }

    private static Brush? ResolveBrush(FrameworkElement element, string key)
    {
        if (Application.Current?.Resources is not ResourceDictionary appResources)
            return null;

        string themeKey = element.ActualTheme == ElementTheme.Light ? "Light" : "Default";
        if (FindThemeDictionary(appResources, themeKey) is { } themeDict &&
            themeDict.TryGetValue(key, out object? themedObj) && themedObj is Brush themedBrush)
        {
            return themedBrush;
        }

        return appResources.TryGetValue(key, out object? fallbackObj) ? fallbackObj as Brush : null;
    }

    private static ResourceDictionary? FindThemeDictionary(ResourceDictionary root, string themeKey)
    {
        if (root.ThemeDictionaries.TryGetValue(themeKey, out object? directObj) && directObj is ResourceDictionary directDict)
            return directDict;

        foreach (var merged in root.MergedDictionaries)
        {
            if (FindThemeDictionary(merged, themeKey) is { } found)
                return found;
        }

        return null;
    }
}
