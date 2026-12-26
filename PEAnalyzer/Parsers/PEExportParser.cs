using PersonalTools.PEAnalyzer.Models;
using System.IO;

namespace PersonalTools.PEAnalyzer.Parsers
{
    internal static class PEExportParser
    {
        internal static void ParseExportTable(FileStream fs, BinaryReader reader, PEInfo info)
            => new ExportTableReader(new PEImageReader(reader, info)).Parse(info);

        private sealed class ExportTableReader(PEImageReader image)
        {
            internal void Parse(PEInfo info)
            {
                image.Begin(info.Exports, PEConstants.DirectoryExport);
                CollectPresent(info);
            }

            private void CollectPresent(PEInfo info)
            {
                if (info.Exports.State != DirectoryState.Absent) Collect(info);
            }

            private void Collect(PEInfo info)
            {
                ReadInto(info.ExportFunctions);
                RecordCount(info);
            }

            private void RecordCount(PEInfo info) => image.Report.RecordCount(info.ExportFunctions.Count);
            private void ReadInto(List<ExportFunctionInfo> exports) => exports.AddRange(ReadExports());
            private IEnumerable<ExportFunctionInfo> ReadExports()
                => ReadExports(image.Directory(PEConstants.DirectoryExport));

            private IEnumerable<ExportFunctionInfo> ReadExports(IMAGE_DATA_DIRECTORY directory)
                => image.MapDirectory(directory).GetOffset(PEConstants.ExportDirectorySize) is >= 0 and var offset
                    ? ReadExports(image.ReadStruct<IMAGE_EXPORT_DIRECTORY>(offset), directory) : image.Report.Skip("导出目录头缺失", Array.Empty<ExportFunctionInfo>());

            private IEnumerable<ExportFunctionInfo> ReadExports(IMAGE_EXPORT_DIRECTORY table, IMAGE_DATA_DIRECTORY directory)
                => NonEmptyAddresses(table).SelectMany(WithNames(ReadNames(table), table.Base, directory));

            private IEnumerable<(int Index, uint Item)> NonEmptyAddresses(IMAGE_EXPORT_DIRECTORY table)
                => ReadAddresses(table).Index().Where(HasAddress);

            private static bool HasAddress((int Index, uint Item) entry) => entry.Item != 0;

            private Func<(int Index, uint Item), IEnumerable<ExportFunctionInfo>> WithNames(ILookup<ushort, string> names, uint baseOrdinal, IMAGE_DATA_DIRECTORY directory)
                => entry => BuildNamedExports(entry, names, baseOrdinal, directory);

            private IEnumerable<ExportFunctionInfo> BuildNamedExports((int Index, uint Item) entry, ILookup<ushort, string> names,
                uint baseOrdinal, IMAGE_DATA_DIRECTORY directory)
                => BuildExports(entry.Item, (long)baseOrdinal + entry.Index, names[(ushort)entry.Index], directory);

            private uint[] ReadAddresses(IMAGE_EXPORT_DIRECTORY table)
                => ReadTable<uint>(table.AddressOfFunctions, table.NumberOfFunctions);

            private ILookup<ushort, string> ReadNames(IMAGE_EXPORT_DIRECTORY table)
                => CreateNameLookup(ReadNameAddresses(table).Zip(ReadOrdinals(table)).Select(ReadNamedOrdinal));

            private (ushort Ordinal, string Name) ReadNamedOrdinal((uint First, ushort Second) pair)
                => (pair.Second, image.ReadName(pair.First));

            private static ILookup<ushort, string> CreateNameLookup(IEnumerable<(ushort Ordinal, string Name)> entries)
                => entries.Where(HasName).ToLookup(NameOrdinal, ExportAlias);

            private static ushort NameOrdinal((ushort Ordinal, string Name) entry) => entry.Ordinal;
            private static string ExportAlias((ushort Ordinal, string Name) entry) => entry.Name;

            private static bool HasName((ushort Ordinal, string Name) entry) => entry.Name.Length != 0;

            private uint[] ReadNameAddresses(IMAGE_EXPORT_DIRECTORY table)
                => ReadTable<uint>(table.AddressOfNames, table.NumberOfNames);

            private ushort[] ReadOrdinals(IMAGE_EXPORT_DIRECTORY table)
                => ReadTable<ushort>(table.AddressOfNameOrdinals, table.NumberOfNames);

            private T[] ReadTable<T>(uint rva, uint count) where T : unmanaged
                => CheckLength(image.ReadTable<T>(image.Map(rva), (int)Math.Min(count, PEConstants.MaxExportEntries)), count);

            private T[] CheckLength<T>(T[] rows, uint declared) => rows.Length == declared ? rows
                : image.Report.Skip($"导出表截断或超限：{rows.Length}/{declared}", rows);

            private IEnumerable<ExportFunctionInfo> BuildExports(uint rva, long ordinal, IEnumerable<string> names, IMAGE_DATA_DIRECTORY directory)
                => ordinal > int.MaxValue ? image.Report.Skip("导出序号越界", Array.Empty<ExportFunctionInfo>()) : FormatExports(rva, (int)ordinal, names, ReadForwarder(rva, directory));

            private static IEnumerable<ExportFunctionInfo> FormatExports(uint rva, int ordinal, IEnumerable<string> names, string forwarder)
                => NamesOrOrdinal(names, ordinal).Select(ExportFactory(ordinal, rva, forwarder));

            private static Func<string, ExportFunctionInfo> ExportFactory(int ordinal, uint rva, string forwarder)
                => name => CreateExport(name, ordinal, rva, forwarder);

            private static IEnumerable<string> NamesOrOrdinal(IEnumerable<string> names, int ordinal)
                => names.DefaultIfEmpty($"Ordinal_{ordinal}");

            private static ExportFunctionInfo CreateExport(string name, int ordinal, uint rva, string forwarder)
                => new() { Ordinal = ordinal, RVA = rva, Name = ExportName(name, forwarder) };

            private static string ExportName(string name, string forwarder)
                => forwarder.Length == 0 ? name : $"{name} (forwarded -> {forwarder})";

            private string ReadForwarder(uint rva, IMAGE_DATA_DIRECTORY directory)
                => ForwarderBytes(rva, directory) is > 0 and var length ? image.ReadReference(image.Map(rva).Limit(length)) : string.Empty;

            private static long ForwarderBytes(uint rva, IMAGE_DATA_DIRECTORY directory)
                => rva < directory.VirtualAddress ? 0 : (long)directory.VirtualAddress + directory.Size - rva;
        }
    }
}
