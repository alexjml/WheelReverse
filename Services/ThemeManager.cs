using System.Windows;
using System.Windows.Interop;
using WheelReverse.Helpers;
using WheelReverse.Models;

namespace WheelReverse.Services;

public static class ThemeManager
{
    private static readonly Uri LightThemeUri =
        new("pack://application:,,,/WheelReverse;component/Themes/LightTheme.xaml", UriKind.Absolute);

    private static readonly Uri DarkThemeUri =
        new("pack://application:,,,/WheelReverse;component/Themes/DarkTheme.xaml", UriKind.Absolute);

    public static AppTheme CurrentTheme { get; private set; } = AppTheme.Light;

    public static event EventHandler? ThemeChanged;

    public static void Initialize(AppTheme theme)
    {
        ApplyThemeDictionary(theme);
        CurrentTheme = theme;
    }

    public static void Apply(AppTheme theme)
    {
        if (CurrentTheme == theme)
        {
            return;
        }

        ApplyThemeDictionary(theme);
        CurrentTheme = theme;
        ThemeChanged?.Invoke(null, EventArgs.Empty);
    }

    public static void ApplyWindowChrome(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero)
        {
            return;
        }

        var darkMode = CurrentTheme == AppTheme.Dark ? 1 : 0;
        _ = NativeMethods.DwmSetWindowAttribute(handle, 20, ref darkMode, sizeof(int));
        _ = NativeMethods.DwmSetWindowAttribute(handle, 19, ref darkMode, sizeof(int));

        var (captionColor, captionTextColor, borderColor) = CurrentTheme == AppTheme.Dark
            ? (RgbToColorRef(0x0B, 0x0F, 0x14), RgbToColorRef(0xF1, 0xF5, 0xF9), RgbToColorRef(0x26, 0x32, 0x41))
            : (RgbToColorRef(0xFF, 0xFF, 0xFF), RgbToColorRef(0x0F, 0x17, 0x2A), RgbToColorRef(0xE2, 0xE8, 0xF0));

        _ = NativeMethods.DwmSetWindowAttribute(handle, 35, ref captionColor, sizeof(int));
        _ = NativeMethods.DwmSetWindowAttribute(handle, 36, ref captionTextColor, sizeof(int));
        _ = NativeMethods.DwmSetWindowAttribute(handle, 34, ref borderColor, sizeof(int));
    }

    private static void ApplyThemeDictionary(AppTheme theme)
    {
        var application = Application.Current;
        if (application is null)
        {
            return;
        }

        // Load the new dictionary before removing the old one so a load failure
        // leaves the current theme intact.
        var newThemeDictionary = new ResourceDictionary
        {
            Source = theme == AppTheme.Dark ? DarkThemeUri : LightThemeUri
        };

        var dictionaries = application.Resources.MergedDictionaries;
        for (var index = dictionaries.Count - 1; index >= 0; index--)
        {
            var source = dictionaries[index].Source?.OriginalString;
            if (!string.IsNullOrEmpty(source) &&
                source.Contains("Themes/", StringComparison.OrdinalIgnoreCase))
            {
                dictionaries.RemoveAt(index);
            }
        }

        dictionaries.Insert(0, newThemeDictionary);
    }

    private static int RgbToColorRef(int red, int green, int blue)
    {
        return red | (green << 8) | (blue << 16);
    }
}
