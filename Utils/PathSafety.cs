using System.Buffers;
using System.IO;

namespace PersonalTools.Utils
{
    /// <summary>限制不可信模块名为 Windows 裸文件名；不解析路径、不打开文件。</summary>
    internal static class PathSafety
    {
        private static readonly SearchValues<char> InvalidNameCharacters = SearchValues.Create(Path.GetInvalidFileNameChars());
        private const string DeviceDigits = "123456789¹²³";

        public static bool IsBareFileName(string? name) =>
            HasFileNameSyntax(name) && !IsReservedDeviceName(DeviceStem(name!));

        private static bool HasFileNameSyntax(string? name) =>
            !string.IsNullOrWhiteSpace(name) && HasValidCharacters(name);

        // 无效字符集已包含 Windows 路径分隔符和冒号。尾部点/空格会被 Win32 归一化，
        // 同时拒绝它们即可排除目录引用 "." / ".."，不需要再调用路径解析 API。
        private static bool HasValidCharacters(string name) =>
            !HasNormalizedSuffix(name[^1]) && !name.AsSpan().ContainsAny(InvalidNameCharacters);

        private static bool HasNormalizedSuffix(char last) => last is '.' or ' ';

        // 设备名判断使用第一个点之前的部分，并忽略扩展名前的 ASCII 空格。
        private static ReadOnlySpan<char> DeviceStem(string name) => BeforeFirstDot(name.AsSpan()).TrimEnd(' ');

        private static ReadOnlySpan<char> BeforeFirstDot(ReadOnlySpan<char> name) => SliceAtDot(name, name.IndexOf('.'));

        private static ReadOnlySpan<char> SliceAtDot(ReadOnlySpan<char> name, int dot) => dot < 0 ? name : name[..dot];

        private static bool IsReservedDeviceName(ReadOnlySpan<char> stem) =>
            IsFixedDeviceName(stem) || IsNumberedDeviceName(stem);

        private static bool IsFixedDeviceName(ReadOnlySpan<char> stem) =>
            IsBasicDeviceName(stem) || IsConsoleDeviceName(stem);

        private static bool IsBasicDeviceName(ReadOnlySpan<char> stem) =>
            IsDevice(stem, "CON") || IsDevice(stem, "PRN") || IsDevice(stem, "AUX") || IsDevice(stem, "NUL");

        private static bool IsConsoleDeviceName(ReadOnlySpan<char> stem) =>
            IsDevice(stem, "CONIN$") || IsDevice(stem, "CONOUT$");

        // Win32 也将 ISO-8859-1 的上标 ¹/²/³ 识别为设备号。
        private static bool IsNumberedDeviceName(ReadOnlySpan<char> stem) =>
            stem.Length == 4 && HasDeviceNumber(stem) && IsPortName(stem[..3]);

        private static bool HasDeviceNumber(ReadOnlySpan<char> stem) => DeviceDigits.Contains(stem[^1], StringComparison.Ordinal);

        private static bool IsPortName(ReadOnlySpan<char> stem) => IsDevice(stem, "COM") || IsDevice(stem, "LPT");

        private static bool IsDevice(ReadOnlySpan<char> stem, string reserved) =>
            stem.Equals(reserved, StringComparison.OrdinalIgnoreCase);
    }
}
