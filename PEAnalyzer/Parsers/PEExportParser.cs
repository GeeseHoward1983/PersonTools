using PersonalTools.PEAnalyzer.Models;
using System.IO;

namespace PersonalTools.PEAnalyzer.Parsers
{
    internal static class PEExportParser
    {
        internal static void ParseExportTable(FileStream fs, BinaryReader reader, PEInfo info)
            => info.ExportFunctions.AddRange(new ExportTableReader(new PEImageReader(reader, info)).ReadExports());

        private sealed class ExportTableReader(PEImageReader image)
        {
            internal IEnumerable<ExportFunctionInfo> ReadExports()
                => ReadExports(image.Directory(PEConstants.DirectoryExport));

            private IEnumerable<ExportFunctionInfo> ReadExports(IMAGE_DATA_DIRECTORY directory)
                => image.MapDirectory(directory).GetOffset(PEConstants.ExportDirectorySize) is >= 0 and var offset
                    ? ReadExports(image.ReadStruct<IMAGE_EXPORT_DIRECTORY>(offset), directory) : [];

            private IEnumerable<ExportFunctionInfo> ReadExports(IMAGE_EXPORT_DIRECTORY table, IMAGE_DATA_DIRECTORY directory)
                => ReadAddresses(table).Index().Where(entry => entry.Item != 0)
                    .SelectMany(WithNames(ReadNames(table), table.Base, directory));

            private Func<(int Index, uint Item), IEnumerable<ExportFunctionInfo>> WithNames(ILookup<ushort, string> names, uint baseOrdinal, IMAGE_DATA_DIRECTORY directory)
                => entry => BuildExports(entry.Item, (long)baseOrdinal + entry.Index, names[(ushort)entry.Index], directory);

            private uint[] ReadAddresses(IMAGE_EXPORT_DIRECTORY table)
                => ReadTable<uint>(table.AddressOfFunctions, table.NumberOfFunctions);

            private ILookup<ushort, string> ReadNames(IMAGE_EXPORT_DIRECTORY table)
                => CreateNameLookup(ReadNameAddresses(table).Zip(ReadOrdinals(table)).Select(ReadNamedOrdinal));

            private (ushort Ordinal, string Name) ReadNamedOrdinal((uint First, ushort Second) pair)
                => (pair.Second, image.ReadName(pair.First));

            private static ILookup<ushort, string> CreateNameLookup(IEnumerable<(ushort Ordinal, string Name)> entries)
                => entries.Where(HasName).ToLookup(entry => entry.Ordinal, entry => entry.Name);

            private static bool HasName((ushort Ordinal, string Name) entry) => entry.Name.Length != 0;

            private uint[] ReadNameAddresses(IMAGE_EXPORT_DIRECTORY table)
                => ReadTable<uint>(table.AddressOfNames, table.NumberOfNames);

            private ushort[] ReadOrdinals(IMAGE_EXPORT_DIRECTORY table)
                => ReadTable<ushort>(table.AddressOfNameOrdinals, table.NumberOfNames);

            private T[] ReadTable<T>(uint rva, uint count) where T : unmanaged
                => image.ReadTable<T>(image.Map(rva), (int)Math.Min(count, PEConstants.MaxExportEntries));

            private IEnumerable<ExportFunctionInfo> BuildExports(uint rva, long ordinal, IEnumerable<string> names, IMAGE_DATA_DIRECTORY directory)
                => ordinal > int.MaxValue ? [] : FormatExports(rva, (int)ordinal, names, ReadForwarder(rva, directory));

            private static IEnumerable<ExportFunctionInfo> FormatExports(uint rva, int ordinal, IEnumerable<string> names, string forwarder)
                => names.DefaultIfEmpty($"Ordinal_{ordinal}").Select(name => new ExportFunctionInfo { Ordinal = ordinal, RVA = rva, Name = ExportName(name, forwarder) });

            private static string ExportName(string name, string forwarder)
                => forwarder.Length == 0 ? name : $"{name} (forwarded -> {forwarder})";

            private string ReadForwarder(uint rva, IMAGE_DATA_DIRECTORY directory)
                => ForwarderBytes(rva, directory) is > 0 and var length ? image.ReadName(image.Map(rva).Limit(length)) : string.Empty;

            private static long ForwarderBytes(uint rva, IMAGE_DATA_DIRECTORY directory)
                => rva < directory.VirtualAddress ? 0 : (long)directory.VirtualAddress + directory.Size - rva;
        }
    }
}
