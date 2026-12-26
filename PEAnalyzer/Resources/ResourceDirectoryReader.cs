using PersonalTools.PEAnalyzer.Models;
using PersonalTools.PEAnalyzer.Parsers;
using System.Text;

namespace PersonalTools.PEAnalyzer.Resources;

/// <summary>目录、名称和数据描述符相对资源根寻址；只有实际数据使用 RVA。</summary>
internal sealed class ResourceDirectoryReader(PEImageReader image, DirectoryReport report)
{
    internal DirectoryReport Report { get; } = Begin(image, report);
    private static DirectoryReport Begin(PEImageReader image, DirectoryReport report)
    {
        image.Begin(report, PEConstants.DirectoryResource);
        return Reset(report);
    }

    private static DirectoryReport Reset(DirectoryReport report)
    {
        report.ResetPresence();
        return report;
    }
    private const int DirectoryHeaderSize = 16;
    private const int EntrySize = 8;
    private const uint DirectoryFlag = 0x80000000;
    private const uint OffsetMask = ~DirectoryFlag;
    private readonly PEFileRange root = image.MapDirectory(image.Directory(PEConstants.DirectoryResource));
    private int entriesRemaining = 65_536;
    private long bytesRemaining = 512L * 1024 * 1024;

    internal bool HasDirectory => root.Length >= DirectoryHeaderSize;

    // 固定为类型 → 名称 → 语言，不跟随额外层级。重复引用不会形成递归。
    internal IEnumerable<ResourceLeaf> FindLeaves(Func<uint, bool> matchesType)
        => FindTypes(matchesType).SelectMany(ReadType);

    private IEnumerable<IMAGE_RESOURCE_DIRECTORY_ENTRY> FindTypes(Func<uint, bool> matchesType)
        => ReadEntries(0).Where(TypeFilter(matchesType)).Select(MarkFound);

    private IMAGE_RESOURCE_DIRECTORY_ENTRY MarkFound(IMAGE_RESOURCE_DIRECTORY_ENTRY entry)
    {
        MarkDeclaredType(entry.NameOrId);
        return entry;
    }

    // A named type is only a candidate; the icon reader confirms its payload.
    private void MarkDeclaredType(uint type)
    {
        if (!IsNamed(type)) Report.Found();
    }

    private static Func<IMAGE_RESOURCE_DIRECTORY_ENTRY, bool> TypeFilter(Func<uint, bool> matchesType)
        => entry => matchesType(entry.NameOrId);

    internal static bool IsNamed(uint nameOrId) => (nameOrId & DirectoryFlag) != 0;

    internal string ReadName(uint nameOrId) => IsNamed(nameOrId) ? ReadNameAt(nameOrId & OffsetMask) : string.Empty;

    internal byte[] ReadData(ResourceLeaf leaf, int maximumBytes)
        => ReadPayload(leaf.Data, maximumBytes);

    private IEnumerable<ResourceLeaf> ReadType(IMAGE_RESOURCE_DIRECTORY_ENTRY type)
        => ReadSubdirectory(type).SelectMany(NameReader(type.NameOrId));

    private Func<IMAGE_RESOURCE_DIRECTORY_ENTRY, IEnumerable<ResourceLeaf>> NameReader(uint type)
        => name => ReadNameLeaves(type, name);

    private IEnumerable<ResourceLeaf> ReadNameLeaves(uint type, IMAGE_RESOURCE_DIRECTORY_ENTRY name)
        => ReadSubdirectory(name).Select(LeafReader(type, name.NameOrId)).Where(HasData);

    private Func<IMAGE_RESOURCE_DIRECTORY_ENTRY, ResourceLeaf> LeafReader(uint type, uint name)
        => language => MakeLeaf(type, name, language);

    private ResourceLeaf MakeLeaf(uint type, uint name, IMAGE_RESOURCE_DIRECTORY_ENTRY language)
        => new(type, name, language.NameOrId, ReadDataEntry(language.OffsetToData));

    private static bool HasData(ResourceLeaf leaf) => leaf.Data.Size != 0;

    private IEnumerable<IMAGE_RESOURCE_DIRECTORY_ENTRY> ReadSubdirectory(IMAGE_RESOURCE_DIRECTORY_ENTRY entry)
        => IsNamed(entry.OffsetToData) ? ReadEntries(entry.OffsetToData & OffsetMask) : [];

    private IEnumerable<IMAGE_RESOURCE_DIRECTORY_ENTRY> ReadEntries(uint offset)
        => Contains(offset, DirectoryHeaderSize) ? ReadEntryRows(offset + DirectoryHeaderSize, GetEntryCount(offset)) : [];

    private IEnumerable<IMAGE_RESOURCE_DIRECTORY_ENTRY> ReadEntryRows(uint first, int declared)
        => EntryIndices(first, declared).Select(EntryReader(first));

    private IEnumerable<int> EntryIndices(uint first, int declared)
        => Enumerable.Range(0, BoundedEntryCount(first, declared)).TakeWhile(HasEntryBudget);

    private int BoundedEntryCount(uint first, int declared) => Bound(declared, (root.Length - first) / EntrySize);
    private int Bound(int declared, long available) => declared <= available ? declared : Report.Skip("资源目录截断", (int)available);
    private bool HasEntryBudget(int _) => entriesRemaining > 0 || Report.Skip("资源条目超限", false);

    private Func<int, IMAGE_RESOURCE_DIRECTORY_ENTRY> EntryReader(uint first)
        => index => ReadEntryAt(first, index);

    private IMAGE_RESOURCE_DIRECTORY_ENTRY ReadEntryAt(uint first, int index) => ReadEntry(first + (long)index * EntrySize);

    private IMAGE_RESOURCE_DIRECTORY_ENTRY ReadEntry(long offset)
    {
        entriesRemaining--;
        return ReadEntryStruct(offset);
    }

    private IMAGE_RESOURCE_DIRECTORY_ENTRY ReadEntryStruct(long offset)
        => image.ReadStruct<IMAGE_RESOURCE_DIRECTORY_ENTRY>(root.Offset + offset);

    private int GetEntryCount(uint offset) => CountEntries(image.ReadStruct<IMAGE_RESOURCE_DIRECTORY>(root.Offset + offset));
    private static int CountEntries(IMAGE_RESOURCE_DIRECTORY header) => header.NumberOfNamedEntries + header.NumberOfIdEntries;

    private IMAGE_RESOURCE_DATA_ENTRY ReadDataEntry(uint offset)
        => IsLeafOffset(offset) ? image.ReadStruct<IMAGE_RESOURCE_DATA_ENTRY>(root.Offset + offset) : default;

    private bool IsLeafOffset(uint offset) => !IsNamed(offset) && Contains(offset, 16);
    private bool Contains(uint offset, int size) => size <= root.Length - offset;

    private string ReadNameAt(uint offset)
        => Contains(offset, sizeof(ushort)) ? ReadNameBody(offset + sizeof(ushort), ReadNameSize(offset)) : string.Empty;

    private int ReadNameSize(uint offset) => sizeof(char) * image.ReadStruct<ushort>(root.Offset + offset);

    // The scan uses names only as a hint for custom icons; bound their decoding work.
    private string ReadNameBody(uint start, int size)
        => size <= 512 && Contains(start, size) ? DecodeName(start, size) : string.Empty;

    private string DecodeName(uint start, int size) => Encoding.Unicode.GetString(image.ReadBytes(root.Offset + start, size));

    private byte[] ReadPayload(IMAGE_RESOURCE_DATA_ENTRY entry, int maximumBytes)
        => CanReadPayload(entry.Size, maximumBytes) ? ReadMappedPayload(entry) : Report.Skip("资源大小超限", Array.Empty<byte>());

    private bool CanReadPayload(uint size, int maximumBytes) => size <= maximumBytes && size <= bytesRemaining;

    private byte[] ReadMappedPayload(IMAGE_RESOURCE_DATA_ENTRY entry)
        => ReadMappedPayload(image.Map(entry.OffsetToData).GetOffset(entry.Size), entry.Size);

    private byte[] ReadMappedPayload(long offset, uint size) => offset < 0 ? Report.Skip("资源范围无效", Array.Empty<byte>()) : ReadPayloadBytes(offset, (int)size);

    private void ConsumeBytes(int size) => bytesRemaining -= size;

    private byte[] ReadPayloadBytes(long offset, int size)
    {
        ConsumeBytes(size);
        return image.ReadBytes(offset, size);
    }
}

internal readonly record struct ResourceLeaf(uint Type, uint Name, uint Language, IMAGE_RESOURCE_DATA_ENTRY Data);
