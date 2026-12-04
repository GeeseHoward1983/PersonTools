using System.IO;
using System.Windows;

namespace PersonalTools.Utils
{
    /// <summary>
    /// 文件拖放共享辅助：取首个拖入文件 + 读全部字节，消除各控件里重复的拖放/读取样板。
    /// </summary>
    internal static class FileDropHelper
    {
        /// <summary>从拖放事件取第一个文件路径；无文件返回 null。</summary>
        public static string? GetFirstDroppedFile(DragEventArgs e)
        {
            return e.Data.GetDataPresent(DataFormats.FileDrop) switch
            {
                true when e.Data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } files => files[0],
                _ => null,
            };
        }

        // hex/Base64 展示到 TextBox 的实用大小上限：超过则提示用户取消，避免数百 MB 文件转成巨串后卡死 UI 渲染。
        // 远低于 ReadAllBytes 的 2GB 硬上限，目的是可用性而非内存安全。
        public const long HexDisplayWarnBytes = 50L * 1024 * 1024;

        /// <summary>拒绝已确认超过显示上限的文件；不可访问的文件交给后续读盘处理。</summary>
        public static bool IsWithinHexDisplayLimit(string filePath) => !IsKnownOversize(filePath);

        private static bool IsKnownOversize(string path) => File.Exists(path) && IsOversize(new FileInfo(path));

        private static bool IsOversize(FileInfo file) => file.Exists && file.Length > HexDisplayWarnBytes;

        // Open before checking length; read at most that length even if the file grows concurrently.
        public static byte[] ReadDisplayBytes(string path)
        {
            using FileStream stream = File.OpenRead(path);
            return ReadDisplayBytes(stream);
        }

        internal static byte[] ReadDisplayBytes(Stream stream) => ReadDisplayBytes(stream, stream.Length);

        private static byte[] ReadDisplayBytes(Stream stream, long length) => length <= HexDisplayWarnBytes
            ? ReadExactly(stream, (int)length)
            : throw new IOException("文件超过 50 MB，已取消转换显示。");

        private static byte[] ReadExactly(Stream stream, int length) => ReadExactly(stream, new byte[length]);

        private static byte[] ReadExactly(Stream stream, byte[] bytes)
        {
            stream.ReadExactly(bytes);
            return bytes;
        }

        /// <summary>读取整个文件的字节。</summary>
        public static byte[] ReadAllBytes(string filePath)
        {
            return File.ReadAllBytes(filePath);
        }
    }
}
