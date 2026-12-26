using PersonalTools.ELFAnalyzer.Models;
using PersonalTools.Enums;
using System.IO;

namespace PersonalTools.ELFAnalyzer.Core
{
    internal sealed class ELFParser
    {
        public ELFHeader Header => _file.Header;
        public List<ELFProgramHeader>? ProgramHeaders { get; set; } = [];
        private List<ELFSectionHeader> _sections = [];
        public List<ELFSectionHeader> SectionHeaders
        {
            get => _sections;
            set => _sections = value ?? [];
        }
        private Dictionary<SectionType, List<ELFSymbol>> _symbols = [];
        public Dictionary<SectionType, List<ELFSymbol>> Symbols
        {
            get => _symbols;
            set => _symbols = value ?? [];
        }

        private List<ELFDynamic> _dynamicEntries = [];
        public List<ELFDynamic> DynamicEntries
        {
            get => _dynamicEntries;
            set => _dynamicEntries = value ?? [];
        }
        public byte[] FileData => _file.Data;
        public bool Is64Bit => Header.Is64Bit();
        public Dictionary<SectionType, uint> LinkedStrTabIdx { get; } = [];
        // One parser per snapshot. Symbol indices and their version slots are local to sh_link.
        internal Dictionary<(uint Table, uint Index), string> RelocationNames { get; } = [];
        internal Dictionary<uint, ushort[]> VersionTables { get; } = [];
        public ushort[] VersionSymbols { get; set; } = [];
        public Dictionary<ushort, string> VersionDefinitions { get; set; } = [];
        public Dictionary<ushort, string> VersionDependencies { get; set; } = [];
        internal ELFSectionHeader SectionZero { get; private set; }
        internal uint SectionNameIndex => Header.E_shstrndx == 0xffff ? SectionZero.sh_link : Header.E_shstrndx;

        private sealed record FileHeader(byte[] Data, ELFHeader Header);
        private readonly FileHeader _file;

        private readonly Dictionary<int, byte[]> _sectionDataCache = [];
        private readonly Dictionary<int, List<ELFSymbol>> _parsedSymbolCache = [];
        private readonly Dictionary<int, ELFRelocationSectionData> relocationCache = [];

        private ILookup<ulong, ELFRelocationReference>? relocationIndex;
        internal ILookup<ulong, ELFRelocationReference> RelocationIndex => relocationIndex ??= ELFGotReader.BuildIndex(this);

        internal ELFRelocationSectionData GetRelocations(int index) => GetCached(relocationCache, index, RelocationFactory(index));
        private Func<ELFRelocationSectionData> RelocationFactory(int index) => () => ReadRelocations(index);
        private ELFRelocationSectionData ReadRelocations(int index) => ELFRelocationReader.ReadByIndex(this, index);

        internal List<ELFSymbol> GetOrParseSymbols(int index, Func<List<ELFSymbol>> factory) =>
            GetCached(_parsedSymbolCache, index, factory);

        internal byte[] GetSectionData(int index) => GetCached(_sectionDataCache, index, SectionFactory(index));
        private Func<byte[]> SectionFactory(int index) => () => ReadSectionData(index);

        private static T GetCached<T>(Dictionary<int, T> cache, int index, Func<T> factory) where T : class =>
            cache.TryGetValue(index, out T? value) ? value : Cache(cache, index, factory());

        private static T Cache<T>(Dictionary<int, T> cache, int index, T value)
        {
            cache[index] = value;
            return value;
        }

        private byte[] ReadSectionData(int index) => (uint)index < SectionHeaders.Count ? CopySectionData(SectionHeaders[index]) : [];

        internal byte[] CopySectionData(in ELFSectionHeader section) => Copy(SectionBytes(section));

        private static byte[] Copy(ReadOnlySpan<byte> bytes)
        {
            Utils.AnalysisBudget.Charge(bytes.Length);
            return bytes.ToArray();
        }

        internal ReadOnlySpan<byte> SectionBytes(in ELFSectionHeader section) =>
            HasFileContent(section) ? ELFParserUtils.FileRange(FileData, section.sh_offset, section.sh_size) : [];

        private static bool HasFileContent(in ELFSectionHeader section) =>
            section.sh_type is not ((uint)SectionType.SHT_NOBITS or (uint)SectionType.SHT_NULL);

        public ELFParser(string filePath) : this(ElfFileInput.ReadFile(filePath)) { }

        public ELFParser(byte[] fileData) : this(new FileHeader(fileData, ELFHeaderInfo.ReadELFHeader(fileData))) { }

        private ELFParser(FileHeader file)
        {
            _file = file;
            ParseTables();
        }

        private void ReadSectionZero()
        {
            SectionZero = ELFSectionHeaderReader.ReadSectionZero(this);
        }

        private void ParseTables()
        {
            ReadHeaders();
            ReadLinkedTables();
        }

        private void ReadHeaders()
        {
            ReadSections();
            ELFProgramHeaderInfo.ReadProgramHeaders(this);
        }

        private void ReadSections()
        {
            ReadSectionZero();
            ELFSectionHeaderReader.ReadSectionHeaders(this);
        }

        private void ReadLinkedTables()
        {
            ELFSymbolTableReader.ReadSymbolTables(this);
            ELFDynamicReader.ReadDynamicEntries(this);
            VersionSymbolParser.ReadVersionInformation(this);
        }
    }

    internal static class ElfFileInput
    {
        internal static byte[] ReadFile(string path)
        {
            using var input = File.OpenRead(path);
            return ReadFile(input);
        }

        private static byte[] ReadFile(Stream input)
        {
            Utils.AnalysisBudget.CheckFile(input.Length);
            return ReadExactly(input);
        }

        private static byte[] ReadExactly(Stream input) => ReadBytes(input, new byte[input.Length]);
        private static ValueTask Fill(Stream input, byte[] bytes) => input.ReadExactlyAsync(bytes, Utils.BackgroundWork.CurrentToken);

        private static void ReadFully(Stream input, byte[] bytes) => WaitForRead(Fill(input, bytes));
        private static void WaitForRead(ValueTask completion) => completion.AsTask().GetAwaiter().GetResult();
        private static byte[] ReadBytes(Stream input, byte[] bytes)
        {
            ReadFully(input, bytes);
            return bytes;
        }
    }
}
