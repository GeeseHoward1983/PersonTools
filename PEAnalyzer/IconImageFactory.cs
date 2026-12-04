using PersonalTools.PEAnalyzer.Models;
using PersonalTools.Utils;
using System.IO;
using System.Windows.Media.Imaging;

namespace PersonalTools.PEAnalyzer;

internal static class IconImageFactory
{
    private const int MaxIconBytes = 10 * 1024 * 1024;
    private const int MaxDecodeDimension = 256;

    internal static IconViewModel? TryCreate(IconInfo icon)
        => CanDecode(icon) ? new DecodeAttempt(icon).Run() : null;

    private static bool CanDecode(IconInfo icon)
        => icon.Data is { Length: > 0 and <= MaxIconBytes }
            && icon.Width is > 0 and <= MaxDecodeDimension && icon.Height is > 0 and <= MaxDecodeDimension;

    private sealed class DecodeAttempt(IconInfo icon)
    {
        private IconViewModel? result;

        internal IconViewModel? Run()
        {
            DecodeOnce();
            return result;
        }

        private void DecodeOnce()
        {
            try { SetResult(); }
#pragma warning disable CA1031 // HandleError rethrows errors that are not image-decoding failures.
            catch (Exception ex) { HandleError(ex); }
#pragma warning restore CA1031
        }

        private void SetResult() => result = Decode(icon);
    }

    private static bool IsDecodeError(Exception ex)
        => ex is IOException or NotSupportedException or ArgumentException or InvalidOperationException
            or FormatException or System.Runtime.InteropServices.COMException;

    private static void HandleError(Exception ex)
    {
        if (IsDecodeError(ex)) LogDecodeError(ex);
        else System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(ex);
    }

    private static void LogDecodeError(Exception ex)
        => AppLogger.Log($"图标解码失败: {ex.Message}");

    private static IconViewModel Decode(IconInfo icon) => DecodeAndClose(icon, OpenIcon(icon.Data));

    private static IconViewModel DecodeAndClose(IconInfo icon, MemoryStream stream)
    {
        using (stream) return Decode(icon, stream);
    }

    private static MemoryStream OpenIcon(byte[] bytes) => new(bytes, writable: false);
    private static IconViewModel Decode(IconInfo icon, Stream stream) => CreateViewModel(icon, DecodeFrame(stream));

    // Each extracted ICO has one frame and dimensions already validated from its PNG/DIB header.
    private static BitmapFrame DecodeFrame(Stream stream)
        => Freeze(BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad));

    private static BitmapFrame Freeze(BitmapFrame frame)
    {
        frame.Freeze();
        return frame;
    }

    private static IconViewModel CreateViewModel(IconInfo icon, BitmapSource bitmap) => new()
    {
        Width = icon.Width,
        Height = icon.Height,
        BitsPerPixel = icon.BitsPerPixel,
        Size = icon.Size,
        ImageSource = bitmap,
    };
}
