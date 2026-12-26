using PersonalTools.PEAnalyzer.Models;
using PersonalTools.PEAnalyzer.Parsers;
using System.IO;
using static System.Buffers.Binary.BinaryPrimitives;

namespace PersonalTools.PEAnalyzer.Resources;

internal static class PEResourceParserIcon
{
    private const uint IconType = 3;
    private const uint GroupType = 14;
    private const int DirectorySize = 6;
    private const int FileEntrySize = 16;
    private const int GroupEntrySize = 14;
    private const int MaxIconBytes = 10 * 1024 * 1024;
    private const int MaxIcons = 4096;
    private const long MaxOutputBytes = 256L * 1024 * 1024;

    internal static void ParseIconInfo(FileStream fs, BinaryReader reader, PEInfo peInfo)
        => Collect(new ResourceDirectoryReader(new PEImageReader(reader, peInfo), peInfo.IconReport), peInfo);

    private static void Collect(ResourceDirectoryReader resources, PEInfo info)
    {
        CollectImages(resources, info.Icons);
        RecordCount(info);
    }

    private static void RecordCount(PEInfo info)
        => RecordIcons(info.IconReport, info.Icons.Count);

    private static void RecordIcons(DirectoryReport report, int count)
    {
        if (count > 0) report.Found();
        report.RecordCount(count);
    }
    private static void CollectImages(ResourceDirectoryReader resources, List<IconInfo> icons) => new IconCollector(resources, icons).Collect();

    private sealed class IconCollector(ResourceDirectoryReader resources, List<IconInfo> icons)
    {
        private readonly HashSet<ResourceLeaf> consumed = [];
        private long outputBytes;
        private int groupEntriesRemaining = 65_536;
        private readonly Dictionary<uint, bool> namedIconMatches = [];

        internal void Collect() => CollectFrom(resources.FindLeaves(IsIconType).ToArray());

        private void CollectFrom(ResourceLeaf[] candidates)
        {
            VisitGroupCandidates(candidates, MakeImageIndex(candidates));
            ReadUngrouped(candidates);
        }

        private static bool IsIconType(uint type)
            => type is IconType or GroupType || ResourceDirectoryReader.IsNamed(type);

        private static IconIndex MakeImageIndex(ResourceLeaf[] candidates) => new(candidates.Where(IsImageLeaf));
        private static bool IsImageLeaf(ResourceLeaf leaf) => leaf.Type == IconType;
        private static bool IsGroupLeaf(ResourceLeaf leaf) => leaf.Type == GroupType;

        private void VisitGroupCandidates(IEnumerable<ResourceLeaf> candidates, IconIndex images)
            => VisitGroups(candidates.Where(IsGroupLeaf), images);

        private void VisitGroups(IEnumerable<ResourceLeaf> groups, IconIndex images)
        {
            foreach (var group in groups.TakeWhile(CanReadNextGroup)) ReadGroup(group, images);
        }

        private bool CanReadNextGroup(ResourceLeaf _) => CanReadGroupEntry;
        private bool CanReadGroupEntry => HasGroupRoom || resources.Report.Skip("分组图标超限", false);
        private bool HasGroupRoom => !AtOutputLimit && groupEntriesRemaining > 0;

        private void ReadGroup(ResourceLeaf group, IconIndex images)
            => ReadGroup(resources.ReadData(group, DirectorySize + ushort.MaxValue * GroupEntrySize), group.Language, images);

        private void ReadGroup(ReadOnlyMemory<byte> group, uint language, IconIndex images)
        {
            foreach (var entry in GroupEntries(group)) AddGroupImage(entry.Span, language, images);
        }

        private IEnumerable<ReadOnlyMemory<byte>> GroupEntries(ReadOnlyMemory<byte> group)
            => IconEntries(group, GroupEntrySize).TakeWhile(ReserveGroupEntry);

        private bool ReserveGroupEntry(ReadOnlyMemory<byte> _) => CanReadGroupEntry && UseGroupBudget();

        private bool UseGroupBudget()
        {
            groupEntriesRemaining--;
            return true;
        }

        private void AddGroupImage(ReadOnlySpan<byte> entry, uint language, IconIndex images)
        {
            if (FindGroupImage(entry, language, images) is { } leaf) AddGroupImage(leaf, entry[..8]);
            else resources.Report.Warn("图标分组引用无效");
        }

        private static ResourceLeaf? FindGroupImage(ReadOnlySpan<byte> entry, uint language, IconIndex images)
            => FindGroupImage(images, GroupImageId(entry), language, ImageByteCount(entry));

        private static ResourceLeaf? FindGroupImage(IconIndex images, ushort id, uint language, uint size)
            => IsIconByteCount(size) ? images.Find(id, language, size) : null;

        private static ushort GroupImageId(ReadOnlySpan<byte> entry) => ReadUInt16LittleEndian(entry[12..]);
        private static bool IsIconByteCount(uint size) => size is > 0 and <= MaxIconBytes - DirectorySize - FileEntrySize;

        private void AddGroupImage(ResourceLeaf leaf, ReadOnlySpan<byte> directory)
        {
            if (consumed.Add(leaf)) TryGroup(leaf, directory, icons.Count);
        }

        private void TryGroup(ResourceLeaf leaf, ReadOnlySpan<byte> directory, int before)
        {
            AddImage(ReadIcon(leaf), directory);
            RetryIfUnused(leaf, before);
        }

        private byte[] ReadIcon(ResourceLeaf leaf) => resources.ReadData(leaf, MaxIconBytes);
        private void RetryIfUnused(ResourceLeaf leaf, int before)
        {
            if (before == icons.Count) consumed.Remove(leaf);
        }

        private void ReadUngrouped(IEnumerable<ResourceLeaf> candidates)
        {
            foreach (ResourceLeaf leaf in candidates.TakeWhile(CanAddAnotherIcon)) ReadUngrouped(leaf);
        }

        private bool CanAddAnotherIcon(ResourceLeaf _) => !AtOutputLimit || resources.Report.Skip("图标数量或大小超限", false);

        private void ReadUngrouped(ResourceLeaf leaf)
        {
            if (IsStandalone(leaf) && consumed.Add(leaf)) ReadStandalone(resources.ReadData(leaf, MaxIconBytes));
        }

        private bool IsStandalone(ResourceLeaf leaf) => IsImageLeaf(leaf) || IsNamedIcon(leaf);

        private bool IsNamedIcon(ResourceLeaf leaf)
            => ResourceDirectoryReader.IsNamed(leaf.Type) && (MatchesIconName(leaf.Type) || MatchesIconName(leaf.Name));

        private bool MatchesIconName(uint id) => ResourceDirectoryReader.IsNamed(id) && GetIconNameMatch(id);

        private bool GetIconNameMatch(uint id)
            => namedIconMatches.TryGetValue(id, out bool matches) ? matches : RecordIconNameMatch(id);

        private bool RecordIconNameMatch(uint id) => CacheNameMatch(id, IsIconName(resources.ReadName(id)));

        private bool CacheNameMatch(uint id, bool matches)
        {
            namedIconMatches.Add(id, matches);
            return matches;
        }

        private static bool IsIconName(string name) => HasWord(name, "icon") || HasWord(name, ".ico") || HasWord(name, "app");
        private static bool HasWord(string name, string fragment) => name.Contains(fragment, StringComparison.OrdinalIgnoreCase);

        private void ReadStandalone(ReadOnlyMemory<byte> data)
        {
            if (HasIconDirectory(data.Span)) ReadIconFile(data);
            else AddImage(data.Span, []);
        }

        private void ReadIconFile(ReadOnlyMemory<byte> file)
            => ReadIconFile(file, IconDirectoryEnd(file.Span));

        private void ReadIconFile(ReadOnlyMemory<byte> file, int payloadStart)
        {
            foreach (var entry in IconEntries(file, FileEntrySize).TakeWhile(CanReadFileEntry)) AddFileImage(file.Span, payloadStart, entry.Span);
        }

        private bool CanReadFileEntry(ReadOnlyMemory<byte> _) => !AtOutputLimit;

        private void AddFileImage(ReadOnlySpan<byte> file, int payloadStart, ReadOnlySpan<byte> entry)
            => AddFileImage(file, payloadStart, entry, ImageFileOffset(entry), ImageByteCount(entry));

        private void AddFileImage(ReadOnlySpan<byte> file, int payloadStart, ReadOnlySpan<byte> entry, uint offset, uint size)
        {
            if (IsFilePayload(file.Length, payloadStart, offset, size)) AddFileImage(file, entry, (int)offset, (int)size);
        }

        private void AddFileImage(ReadOnlySpan<byte> file, ReadOnlySpan<byte> entry, int offset, int size)
            => AddImage(file.Slice(offset, size), entry[..8]);

        private static bool IsFilePayload(int end, int start, uint offset, uint size)
            => offset >= start && (long)offset + size <= end;

        private void AddImage(ReadOnlySpan<byte> data, ReadOnlySpan<byte> directory)
            => AddImage(data, directory, EncodedFileSize(data.Length));

        private void AddImage(ReadOnlySpan<byte> data, ReadOnlySpan<byte> directory, int size)
        {
            if (CanStoreIcon(size)) AddSizedImage(ReadDimensions(data), data, directory, size);
        }

        private void AddSizedImage(IconDimensions image, ReadOnlySpan<byte> data, ReadOnlySpan<byte> directory, int size)
        {
            if (MatchesDimensions(image, directory)) StoreIcon(CreateIcon(image, data, directory, size));
        }

        private void StoreIcon(IconInfo icon)
        {
            icons.Add(icon);
            CountIconBytes(icon.Size);
        }

        private void CountIconBytes(int size) => outputBytes += size;

        private bool CanStoreIcon(int size) => Fits(size) || resources.Report.LimitReached("图标输出超限");
        private bool Fits(int size) => size <= MaxIconBytes && size <= MaxOutputBytes - outputBytes;
        private bool AtOutputLimit => icons.Count >= MaxIcons || outputBytes >= MaxOutputBytes;
    }

    // Index the image resources once; the same ID may have multiple languages and sizes.
    private sealed class IconIndex
    {
        private readonly Dictionary<(uint Id, uint Size, uint Language), ResourceLeaf> byLanguage = [];
        private readonly Dictionary<(uint Id, uint Size), ResourceLeaf> first = [];

        internal IconIndex(IEnumerable<ResourceLeaf> images) => AddImages(images);

        internal ResourceLeaf? Find(uint id, uint language, uint size)
            => FindLanguage(id, size, language) ?? FindFallback(id, size);

        private void AddImages(IEnumerable<ResourceLeaf> images)
        {
            foreach (var image in images) IndexImage(image, image.Data.Size);
        }

        private void IndexImage(ResourceLeaf image, uint size)
        {
            IndexLanguage(image, size);
            IndexFirst(image, size);
        }

        private void IndexFirst(ResourceLeaf image, uint size) => first.TryAdd((image.Name, size), image);
        private void IndexLanguage(ResourceLeaf image, uint size) => byLanguage.TryAdd((image.Name, size, image.Language), image);

        private ResourceLeaf? FindFallback(uint id, uint size)
            => FindLanguage(id, size, 0) ?? (first.TryGetValue((id, size), out var alternative) ? alternative : null);

        private ResourceLeaf? FindLanguage(uint id, uint size, uint language)
            => byLanguage.TryGetValue((id, size, language), out var image) ? image : null;
    }

    private static IEnumerable<ReadOnlyMemory<byte>> IconEntries(ReadOnlyMemory<byte> data, int width)
        => Enumerable.Range(0, GetEntryCount(data.Span, width)).Select(EntryAt(data, width));

    private static Func<int, ReadOnlyMemory<byte>> EntryAt(ReadOnlyMemory<byte> data, int width)
        => index => EntryAt(data, width, index);

    private static ReadOnlyMemory<byte> EntryAt(ReadOnlyMemory<byte> data, int width, int index)
        => data.Slice(DirectorySize + index * width, width);

    private static bool HasIconDirectory(ReadOnlySpan<byte> data) => GetEntryCount(data, FileEntrySize) > 0;
    private static int IconDirectoryEnd(ReadOnlySpan<byte> data) => DirectorySize + GetEntryCount(data, FileEntrySize) * FileEntrySize;
    private static int EncodedFileSize(int imageSize) => DirectorySize + FileEntrySize + imageSize;

    private static int GetEntryCount(ReadOnlySpan<byte> data, int width)
        => HasDirectoryHeader(data) ? BoundedEntryCount(data, width, ReadUInt16LittleEndian(data[4..])) : 0;

    private static bool HasDirectoryHeader(ReadOnlySpan<byte> data)
        => data.Length >= DirectorySize && ReadUInt32LittleEndian(data) == 0x00010000;

    private static int BoundedEntryCount(ReadOnlySpan<byte> data, int width, int count)
        => count <= (data.Length - DirectorySize) / width ? count : 0;

    private static uint ImageByteCount(ReadOnlySpan<byte> entry) => ReadUInt32LittleEndian(entry[8..]);
    private static uint ImageFileOffset(ReadOnlySpan<byte> entry) => ReadUInt32LittleEndian(entry[12..]);

    private static IconDimensions ReadDimensions(ReadOnlySpan<byte> data)
        => data.Length < 4 ? default : ReadImageHeader(data, ReadUInt32LittleEndian(data));

    private static IconDimensions ReadImageHeader(ReadOnlySpan<byte> data, uint signature)
        => signature == 0x474E5089 ? ReadPng(data) : ReadDib(data, signature);

    private static IconDimensions ReadPng(ReadOnlySpan<byte> data)
        => HasPngHeader(data) ? PngDimensions(data, PngBitsPerPixel(data)) : default;

    private static bool HasPngHeader(ReadOnlySpan<byte> data)
        => data.Length >= 33 && ReadUInt64BigEndian(data) == 0x89504E470D0A1A0A && HasImageHeader(data[8..]);

    private static bool HasImageHeader(ReadOnlySpan<byte> chunk)
        => ReadUInt32BigEndian(chunk) == 13 && chunk.Slice(4, 4).SequenceEqual("IHDR"u8);

    private static int PngBitsPerPixel(ReadOnlySpan<byte> data) => data[24] * PngChannels(data[25]);
    private static int PngChannels(byte colorType) => colorType switch { 0 or 3 => 1, 2 => 3, 4 => 2, 6 => 4, _ => 0 };

    private static IconDimensions PngDimensions(ReadOnlySpan<byte> data, int bits)
        => new(ReadInt32BigEndian(data[16..]), ReadInt32BigEndian(data[20..]), bits, 1);

    private static IconDimensions ReadDib(ReadOnlySpan<byte> data, uint headerSize)
        => IsDibHeaderSize(headerSize, data.Length) ? ReadDibDimensions(data, ReadInt32LittleEndian(data[8..])) : default;

    private static bool IsDibHeaderSize(uint size, int available) => size is (40 or 108 or 124) && size < available;

    private static IconDimensions ReadDibDimensions(ReadOnlySpan<byte> data, int height)
        => IsDibHeight(height) ? DibDimensions(data, Math.Abs(height) / 2) : default;

    private static bool IsDibHeight(int height) => height is >= -512 and <= 512 && height % 2 == 0;

    private static IconDimensions DibDimensions(ReadOnlySpan<byte> data, int height)
        => new(ReadInt32LittleEndian(data[4..]), height, ReadUInt16LittleEndian(data[14..]), ReadUInt16LittleEndian(data[12..]));

    private static bool MatchesDimensions(IconDimensions image, ReadOnlySpan<byte> directory)
        => IsValidImage(image) && (directory.IsEmpty || MatchDirectorySize(image, directory));

    private static bool IsValidImage(IconDimensions image)
        => image.Width is > 0 and <= 256 && image.Height is > 0 and <= 256 && image.Bits > 0;

    private static bool MatchDirectorySize(IconDimensions image, ReadOnlySpan<byte> directory)
        => (byte)image.Width == directory[0] && (byte)image.Height == directory[1];

    private static IconInfo CreateIcon(IconDimensions image, ReadOnlySpan<byte> data, ReadOnlySpan<byte> directory, int size)
        => CreateIcon(image, CreateIconFile(new byte[size], image, data, directory));

    private static IconInfo CreateIcon(IconDimensions image, byte[] file)
        => new() { Data = file, Width = image.Width, Height = image.Height, BitsPerPixel = image.Bits, Size = file.Length };

    private static byte[] CreateIconFile(byte[] file, IconDimensions image, ReadOnlySpan<byte> data, ReadOnlySpan<byte> directory)
    {
        FillIconFile(file, image, data, directory);
        return file;
    }

    private static void FillIconFile(byte[] file, IconDimensions image, ReadOnlySpan<byte> data, ReadOnlySpan<byte> directory)
    {
        WriteDirectory(file, directory);
        WriteIconImage(file, image, data);
    }

    private static void WriteDirectory(Span<byte> file, ReadOnlySpan<byte> directory)
    {
        WriteDirectoryHeader(file);
        CopyDirectoryEntry(file, directory);
    }

    private static void CopyDirectoryEntry(Span<byte> file, ReadOnlySpan<byte> directory)
        => directory.CopyTo(file[DirectorySize..]);

    private static void WriteDirectoryHeader(Span<byte> file)
    {
        WriteUInt32LittleEndian(file, 0x00010000);
        WriteUInt16LittleEndian(file[4..], 1);
    }

    private static void WriteIconImage(byte[] file, IconDimensions image, ReadOnlySpan<byte> data)
    {
        WriteImageEntry(file, image, data);
        CopyIconPayload(file, data);
    }

    private static void WriteImageEntry(byte[] file, IconDimensions image, ReadOnlySpan<byte> data)
        => WriteIconEntry(file, image, data.Length);

    private static void WriteIconEntry(byte[] file, IconDimensions image, int length)
        => WriteIconEntry(file.AsSpan(DirectorySize), image, length);

    private static void WriteIconEntry(Span<byte> entry, IconDimensions image, int length)
    {
        WriteIconDimensions(entry, image);
        WriteIconLocation(entry, length);
    }

    private static void WriteIconDimensions(Span<byte> entry, IconDimensions image)
    {
        WriteIconSize(entry, image);
        WritePixelLayout(entry, image);
    }

    private static void WriteIconSize(Span<byte> entry, IconDimensions image)
        => (entry[0], entry[1]) = ((byte)image.Width, (byte)image.Height);

    private static void WritePixelLayout(Span<byte> entry, IconDimensions image)
    {
        WritePixelLayout(entry[4..], image.Planes, (ushort)image.Bits);
    }

    private static void WritePixelLayout(Span<byte> entry, ushort planes, ushort bits)
    {
        WriteUInt16LittleEndian(entry, planes);
        WriteUInt16LittleEndian(entry[2..], bits);
    }

    private static void WriteIconLocation(Span<byte> entry, int length)
    {
        WriteIconLocation(entry[8..], (uint)length);
    }

    private static void WriteIconLocation(Span<byte> fields, uint length)
        => WriteUInt64LittleEndian(fields, PackIconLocation(length));

    // The ICO entry stores byte length followed by file offset, both little-endian DWORDs.
    private static ulong PackIconLocation(uint length) => (ulong)(DirectorySize + FileEntrySize) << 32 | length;

    private static void CopyIconPayload(byte[] file, ReadOnlySpan<byte> data) => data.CopyTo(PayloadBuffer(file));

    private static Span<byte> PayloadBuffer(byte[] file) => file.AsSpan(DirectorySize + FileEntrySize);

    private readonly record struct IconDimensions(int Width, int Height, int Bits, ushort Planes);
}
