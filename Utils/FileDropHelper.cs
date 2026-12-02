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

        /// <summary>读取整个文件的字节。</summary>
        public static byte[] ReadAllBytes(string filePath)
        {
            return File.ReadAllBytes(filePath);
        }
    }
}
