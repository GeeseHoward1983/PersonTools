using PersonalTools.PEAnalyzer.Models;
using PersonalTools.PEAnalyzer.Resources;
using System.IO;
using System.Runtime.ExceptionServices;

namespace PersonalTools.PEAnalyzer.Parsers
{
    internal static class PEParser
    {
        private delegate void ContentParser(FileStream stream, BinaryReader reader, PEInfo info);

        private static readonly ContentParser[] ContentParsers = CreateContentParsers();

        private static ContentParser[] CreateContentParsers() =>
        [
            PEDebugParser.ParseDebugDirectory, .. ImportAndExportParsers(), .. MetadataParsers(), PEResourceParserIcon.ParseIconInfo,
        ];

        private static ContentParser[] ImportAndExportParsers() => [PEImportParser.ParseImportTable, PEImportParser.ParseDelayImports, PEExportParser.ParseExportTable];

        private static ContentParser[] MetadataParsers()
            => [PEResourceParserVersion.ParseVersionInfo, PEResourceParserCertificate.ParseCertificateInfo, PEParserCLR.ParseCLRHeaderInfo];

        public static PEInfo ParsePEFile(string filePath)
        {
            using BinaryReader reader = OpenReader(filePath);
            return ParseBounded(reader);
        }

        private static PEInfo ParseBounded(BinaryReader reader)
        {
            CheckLength(reader.BaseStream);
            return ParseImage(reader);
        }

        private static void CheckLength(Stream stream) => Utils.AnalysisBudget.CheckFile(stream.Length);

        private static BinaryReader OpenReader(string filePath) => new(File.OpenRead(filePath));

        private static PEInfo ParseImage(BinaryReader reader)
            => new DirectoryPipeline(reader, ReadHeaders(reader)).ParseContentDirectories(ContentParsers);

        private static PEInfo ReadHeaders(BinaryReader reader)
            => PEHeaderParser.ParseHeaders(reader, GetFileStream(reader).Name);

        private static FileStream GetFileStream(BinaryReader reader) => (FileStream)reader.BaseStream;

        // 同一次解析的源流、读取器和结果由流水线共享；每个目录仍自行定位。
        private sealed class DirectoryPipeline(BinaryReader reader, PEInfo info)
        {
            private readonly FileStream stream = GetFileStream(reader);

            internal PEInfo ParseContentDirectories(ContentParser[] parsers)
            {
                Array.ForEach(parsers, ParseDirectory);
                return info;
            }

            private void ParseDirectory(ContentParser parse)
            {
                try
                {
                    ReadDirectory(parse);
                }
#pragma warning disable CA1031 // HandleDirectoryError 通过 ExceptionDispatchInfo 原样传播非预期异常。
                catch (Exception ex)
#pragma warning restore CA1031
                {
                    Recover(ex);
                }
            }

            private void Recover(Exception error)
            {
                HandleDirectoryError(error);
                info.CurrentDirectory.Warn(error.Message);
            }

            private void ReadDirectory(ContentParser parse)
            {
                Utils.BackgroundWork.CheckCancellation();
                parse(stream, reader, info);
            }
        }

        // 识别可跳过的目录错误；其余异常按原始堆栈传播。
        private static void HandleDirectoryError(Exception ex)
        {
            if (IsDirectoryError(ex)) LogDirectoryError(ex);
            else ExceptionDispatchInfo.Throw(ex);
        }

        private static bool IsDirectoryError(Exception ex)
            => ex is IOException or UnauthorizedAccessException or ArgumentOutOfRangeException
                or InvalidDataException or BadImageFormatException or OverflowException;

        private static void LogDirectoryError(Exception ex)
            => Utils.AppLogger.Log($"内容目录解析错误（已跳过该步）: {ex.Message}");
    }
}
