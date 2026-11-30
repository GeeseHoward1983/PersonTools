using PersonalTools.PEAnalyzer.Models;
using System.IO;
using System.Runtime.CompilerServices;

namespace PersonalTools.PEAnalyzer.Parsers
{
    internal static class PEImportParser
    {
        private const uint DelayFieldsAreRvas = 1;
        private const int ThunksPerPage = 256;

        internal static void ParseImportTable(FileStream fs, BinaryReader reader, PEInfo info)
            => new ImportTableReader(new PEImageReader(reader, info), info).Parse();

        private sealed class ImportTableReader(PEImageReader image, PEInfo info)
        {
            private readonly HashSet<string> dependencies = new(StringComparer.OrdinalIgnoreCase);

            internal void Parse()
            {
                info.ImportFunctions.AddRange(StandardImports().Concat(DelayImports()).Take(PEConstants.MaxTotalImports));
            }

            private IEnumerable<ImportFunctionInfo> StandardImports()
                => Imports(ReadDescriptors<IMAGE_IMPORT_DESCRIPTOR>(PEConstants.DirectoryImport).Select(StandardFields));

            private IEnumerable<ImportFunctionInfo> DelayImports()
                => Imports(ReadDescriptors<IMAGE_DELAYLOAD_DESCRIPTOR>(PEConstants.DirectoryDelayImport).Select(DelayFields));

            private IEnumerable<ImportFunctionInfo> Imports(IEnumerable<ImportModule> modules)
                => modules.TakeWhile(HasModule).SelectMany(ReadModule);

            private static bool HasModule(ImportModule module) => !module.IsTerminator;

            private T[] ReadDescriptors<T>(int index) where T : unmanaged
                => image.ReadTable<T>(image.MapDirectory(image.Directory(index)), PEConstants.MaxImportDescriptors);

            private static ImportModule StandardFields(IMAGE_IMPORT_DESCRIPTOR descriptor)
                => new(descriptor.Name, LookupTable(descriptor), false, descriptor.Equals(default(IMAGE_IMPORT_DESCRIPTOR)));

            // 已绑定而且没有 ILT 时，IAT 中是地址，不是 IMAGE_IMPORT_BY_NAME 的 RVA。
            private static uint LookupTable(IMAGE_IMPORT_DESCRIPTOR descriptor) => descriptor switch
            {
                { OriginalFirstThunk: not 0 } => descriptor.OriginalFirstThunk,
                { TimeDateStamp: 0 } => descriptor.FirstThunk,
                _ => 0,
            };


            private ImportModule DelayFields(IMAGE_DELAYLOAD_DESCRIPTOR descriptor)
                => new(DelayRva(descriptor.DllNameRVA, descriptor.Attributes), DelayRva(descriptor.ImportNameTableRVA, descriptor.Attributes),
                    true, descriptor.Equals(default(IMAGE_DELAYLOAD_DESCRIPTOR)), (descriptor.Attributes & DelayFieldsAreRvas) == 0);

            private uint DelayRva(uint address, uint attributes) => (address, attributes) switch
            {
                (_, DelayFieldsAreRvas) => address,
                (not 0, 0) when address > image.ImageBase => (uint)(address - image.ImageBase),
                _ => 0,
            };

            private IEnumerable<ImportFunctionInfo> ReadModule(ImportModule module)
                => ReadModuleThunks(module, image.ReadName(module.NameRva));

            private IEnumerable<ImportFunctionInfo> ReadModuleThunks(ImportModule module, string dllName)
            {
                RecordDependency(dllName);
                return ReadNamedModule(module, dllName);
            }

            private IEnumerable<ImportFunctionInfo> ReadNamedModule(ImportModule module, string dllName)
                => dllName.Length == 0 ? [] : ReadThunks(module, dllName);

            private void RecordDependency(string dllName)
            {
                if (Utils.PathSafety.IsBareFileName(dllName) && dependencies.Add(dllName))
                    info.Dependencies.Add(new DependencyInfo { Name = dllName });
            }

            private IEnumerable<ImportFunctionInfo> ReadThunks(ImportModule module, string dllName)
                => DecodeThunks(ReadThunkValues(image.Map(module.ThunkRva)), module, dllName);

            private IEnumerable<ulong> ReadThunkValues(PEFileRange range) => image.Is64Bit
                ? ReadThunkPages<ulong>(range)
                : ReadThunkPages<uint>(range).Select(ToUInt64);

            private static ulong ToUInt64(uint value) => value;

            private IEnumerable<T> ReadThunkPages<T>(PEFileRange range) where T : unmanaged
                => ReadThunkPages<T>(range, range.Count(Unsafe.SizeOf<T>(), PEConstants.MaxThunksPerModule));

            // Thunk 表没有声明长度。分块读取，遇到零项可立即停止，不预读整个节。
            private IEnumerable<T> ReadThunkPages<T>(PEFileRange range, int count) where T : unmanaged
                => PageStarts(count).SelectMany(ThunkPageReader<T>(range, count));

            private Func<int, T[]> ThunkPageReader<T>(PEFileRange range, int count) where T : unmanaged
                => start => ReadThunkPage<T>(range, start, count - start);

            private static IEnumerable<int> PageStarts(int count)
                => Enumerable.Range(0, (count + ThunksPerPage - 1) / ThunksPerPage).Select(PageStart);

            private static int PageStart(int index) => index * ThunksPerPage;

            private T[] ReadThunkPage<T>(PEFileRange range, int start, int remaining) where T : unmanaged
                => image.ReadTable<T>(range.Advance(start * Unsafe.SizeOf<T>()), Math.Min(remaining, ThunksPerPage));

            private IEnumerable<ImportFunctionInfo> DecodeThunks(IEnumerable<ulong> values, ImportModule module, string dllName)
                => values.TakeWhile(IsNonZero).Select(ThunkDecoder(module, dllName));

            private Func<ulong, ImportFunctionInfo> ThunkDecoder(ImportModule module, string dllName)
                => value => DecodeThunk(value, module, dllName);

            private static bool IsNonZero(ulong value) => value != 0;

            private ImportFunctionInfo DecodeThunk(ulong value, ImportModule module, string dllName)
                => IsOrdinal(value) ? OrdinalImport(value, dllName, module.DelayLoaded) : NamedImport(value, dllName, module);

            private bool IsOrdinal(ulong value)
                => (value & (image.Is64Bit ? PEConstants.OrdinalFlag64 : PEConstants.OrdinalFlag32)) != 0;

            private static ImportFunctionInfo OrdinalImport(ulong value, string dllName, bool delayLoaded)
                => new() { DllName = dllName, FunctionName = $"#{(ushort)value}", Ordinal = (ushort)value, IsOrdinalImport = true, IsDelayLoaded = delayLoaded };

            private ImportFunctionInfo NamedImport(ulong value, string dllName, ImportModule module)
                => CreateNamedImport(dllName, module.DelayLoaded, ReadImportName(value, module.UsesVirtualAddresses));

            private static ImportFunctionInfo CreateNamedImport(string dllName, bool delayLoaded, (string Name, ushort Hint) entry)
                => new() { DllName = dllName, FunctionName = entry.Name, Ordinal = entry.Hint, IsDelayLoaded = delayLoaded };

            private (string, ushort) ReadImportName(ulong value, bool usesVirtualAddresses)
                => value <= int.MaxValue ? ReadHintName(NameRva((uint)value, usesVirtualAddresses), value) : InvalidRva(value);

            private uint NameRva(uint address, bool usesVirtualAddresses)
                => usesVirtualAddresses ? DelayRva(address, 0) : address;

            private (string, ushort) ReadHintName(uint rva, ulong value)
                => image.Map(rva) is { Length: > sizeof(ushort) } range ? ReadHintName(range) : InvalidRva(value);

            private (string, ushort) ReadHintName(PEFileRange range)
                => (ReadNameAfterHint(range), image.ReadStruct<ushort>(range.Offset));

            private string ReadNameAfterHint(PEFileRange range)
                => image.ReadName(range.Advance(sizeof(ushort))) is { Length: > 0 } name ? name : "EMPTY_NAME";

            private static (string, ushort) InvalidRva(ulong value) => ($"INVALID_RVA_{value:X8}", 0);
        }

        private readonly record struct ImportModule(uint NameRva, uint ThunkRva, bool DelayLoaded, bool IsTerminator, bool UsesVirtualAddresses = false);
    }
}
