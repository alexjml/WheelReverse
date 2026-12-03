using System.Windows;
using System.Windows.Media.Imaging;
using DrawingIcon = System.Drawing.Icon;
using Forms = System.Windows.Forms;

namespace WheelReverse.Helpers;

internal static class AppIcon
{
    private static readonly Uri IconUri =
        new("pack://application:,,,/Assets/app.ico", UriKind.Absolute);

    public static BitmapSource LoadWindowIcon()
    {
        using var stream = OpenResourceStream();
        var decoder = BitmapDecoder.Create(
            stream,
            BitmapCreateOptions.PreservePixelFormat,
            BitmapCacheOption.OnLoad);

        var frame = decoder.Frames
            .OrderBy(candidate => Math.Abs(candidate.PixelWidth - 32))
            .First();
        frame.Freeze();
        return frame;
    }

    public static DrawingIcon LoadTrayIcon()
    {
        using var stream = OpenResourceStream();
        return new DrawingIcon(stream, Forms.SystemInformation.SmallIconSize);
    }

    private static Stream OpenResourceStream()
    {
        var resource = Application.GetResourceStream(IconUri);
        if (resource is null)
        {
            throw new InvalidOperationException("内置应用图标资源缺失。");
        }

        return resource.Stream;
    }
}
