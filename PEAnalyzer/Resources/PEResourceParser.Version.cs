using PersonalTools.PEAnalyzer.Models;
using PersonalTools.PEAnalyzer.Parsers;
using System.IO;
using System.Runtime.InteropServices;
using static System.Buffers.Binary.BinaryPrimitives;

namespace PersonalTools.PEAnalyzer.Resources;

internal static class PEResourceParserVersion
{
    private const uint VersionType = 16;
    private static readonly Dictionary<string, Action<PEAdditionalInfo, string>> VersionFields = new(StringComparer.OrdinalIgnoreCase)
    {
        ["CompanyName"] = (info, value) => info.CompanyName = value,
        ["FileDescription"] = (info, value) => info.FileDescription = value,
        ["FileVersion"] = (info, value) => info.FileVersion = value,
        ["ProductName"] = (info, value) => info.ProductName = value,
        ["ProductVersion"] = (info, value) => info.ProductVersion = value,
        ["LegalCopyright"] = (info, value) => info.LegalCopyright = value,
        ["LegalTrademarks"] = (info, value) => info.LegalTrademarks = value,
        ["OriginalFilename"] = (info, value) => info.OriginalFileName = value,
        ["InternalName"] = (info, value) => info.InternalName = value,
        ["Copyright"] = (info, value) => info.Copyright = value,
    };

    internal static void ParseVersionInfo(FileStream fs, BinaryReader reader, PEInfo peInfo)
        => ApplyVersion(new ResourceDirectoryReader(new PEImageReader(reader, peInfo)), peInfo);

    private static void ApplyVersion(ResourceDirectoryReader resources, PEInfo info)
        => StoreVersion(info, ResolveVersion(resources));

    private static void StoreVersion(PEInfo image, PEAdditionalInfo version)
    {
        CopyCertificateInfo(image.AdditionalInfo, version);
        image.AdditionalInfo = version;
    }

    private static void CopyCertificateInfo(PEAdditionalInfo source, PEAdditionalInfo target)
        => (target.IsSigned, target.CertificateInfo) = (source.IsSigned, source.CertificateInfo);

    private static PEAdditionalInfo ResolveVersion(ResourceDirectoryReader resources)
        => WithVersionMessage(FindVersion(resources) ?? new(), MissingVersionMessage(resources));

    private static PEAdditionalInfo WithVersionMessage(PEAdditionalInfo version, string message)
    {
        SupplyDefaultVersion(version, message);
        return version;
    }

    private static void SupplyDefaultVersion(PEAdditionalInfo version, string message)
    {
        if (!HasFileVersion(version)) version.FileVersion = message;
    }

    private static string MissingVersionMessage(ResourceDirectoryReader resources)
        => resources.HasDirectory ? "未找到有效的版本资源" : "文件不包含版本资源";

    private static PEAdditionalInfo? FindVersion(ResourceDirectoryReader resources)
        => PreferVersion(VersionCandidates(resources));

    private static IEnumerable<PEAdditionalInfo> VersionCandidates(ResourceDirectoryReader resources)
        => VersionLeaves(resources).Select(VersionReader(resources)).OfType<PEAdditionalInfo>();

    private static IEnumerable<ResourceLeaf> VersionLeaves(ResourceDirectoryReader resources)
        => resources.FindLeaves(static type => type == VersionType);

    private static Func<ResourceLeaf, PEAdditionalInfo?> VersionReader(ResourceDirectoryReader resources)
        => leaf => ReadVersion(resources.ReadData(leaf, ushort.MaxValue));

    private static PEAdditionalInfo? PreferVersion(IEnumerable<PEAdditionalInfo> candidates)
    {
        using var versions = candidates.GetEnumerator();
        return SelectVersion(versions);
    }

    private static PEAdditionalInfo? SelectVersion(IEnumerator<PEAdditionalInfo> versions)
        => versions.MoveNext() ? SelectVersion(versions.Current, versions) : null;

    private static PEAdditionalInfo SelectVersion(PEAdditionalInfo first, IEnumerator<PEAdditionalInfo> remaining)
        => HasFileVersion(first) ? first : FindCompleteVersion(remaining) ?? first;

    private static PEAdditionalInfo? FindCompleteVersion(IEnumerator<PEAdditionalInfo> candidates)
        => RemainingVersions(candidates).FirstOrDefault(HasFileVersion);

    private static IEnumerable<PEAdditionalInfo> RemainingVersions(IEnumerator<PEAdditionalInfo> candidates)
    {
        while (candidates.MoveNext()) yield return candidates.Current;
    }

    private static bool HasFileVersion(PEAdditionalInfo info) => info.FileVersion.Length != 0;

    private static PEAdditionalInfo? ReadVersion(ReadOnlySpan<byte> data)
        => VersionNodeReader.TryRead(ref data, out var root) && IsVersionRoot(root) ? ReadVersion(root) : null;

    private static bool IsVersionRoot(VersionNodeReader root) => !root.IsText && root.Key.SequenceEqual("VS_VERSION_INFO");

    private static PEAdditionalInfo? ReadVersion(VersionNodeReader root)
        => PopulateVersion(root.Children, ReadFixedVersions(root.Value));

    private static PEAdditionalInfo? PopulateVersion(ReadOnlySpan<byte> children, PEAdditionalInfo info)
    {
        ReadTranslation(children, info);
        return ReadStringOrFixedInfo(children, info);
    }

    private static PEAdditionalInfo? ReadStringOrFixedInfo(ReadOnlySpan<byte> children, PEAdditionalInfo info)
        => ReadStringInfo(children, info) || HasFixedOrTranslation(info) ? info : null;

    private static bool HasFixedOrTranslation(PEAdditionalInfo info) => HasFileVersion(info) || info.TranslationInfo.Length != 0;

    private static PEAdditionalInfo ReadFixedVersions(ReadOnlySpan<byte> value)
        => IsFixedVersion(value) ? FixedVersions(value) : new();

    private static bool IsFixedVersion(ReadOnlySpan<byte> value) => value.Length >= 52 && ReadUInt32LittleEndian(value) == 0xFEEF04BD;

    private static PEAdditionalInfo FixedVersions(ReadOnlySpan<byte> value) => new()
    {
        FileVersion = FormatVersion(value[8..]), ProductVersion = FormatVersion(value[16..]),
    };

    private static string FormatVersion(ReadOnlySpan<byte> value)
        => $"{ReadUInt16LittleEndian(value[2..])}.{ReadUInt16LittleEndian(value)}.{ReadUInt16LittleEndian(value[6..])}.{ReadUInt16LittleEndian(value[4..])}";

    private static bool ReadStringInfo(ReadOnlySpan<byte> children, PEAdditionalInfo info)
        => TryFindChild(ref children, "StringFileInfo", out var node) && ReadStringTables(node.Children, info);

    private static bool TryFindChild(ref ReadOnlySpan<byte> children, string key, out VersionNodeReader node)
        => TryFindNode(ref children, out node, key, HasKey);

    private delegate bool NodeMatch<T>(VersionNodeReader node, T state);

    private static bool TryFindNode<T>(ref ReadOnlySpan<byte> children, out VersionNodeReader node, T state, NodeMatch<T> matches)
    {
        return TryFindNode(ref children, out node, (State: state, Matches: matches));
    }

    private static bool TryFindNode<T>(ref ReadOnlySpan<byte> children, out VersionNodeReader node, (T State, NodeMatch<T> Matches) filter)
    {
        SkipNonMatching(ref children, out node, filter);
        return node.IsValid;
    }

    private static void SkipNonMatching<T>(ref ReadOnlySpan<byte> children, out VersionNodeReader node, (T State, NodeMatch<T> Matches) filter)
    {
        while (ShouldSkip(ref children, out node, filter)) { }
    }

    private static bool ShouldSkip<T>(ref ReadOnlySpan<byte> children, out VersionNodeReader node, (T State, NodeMatch<T> Matches) filter)
        => ReadNext(ref children, out node) && !IsMatch(node, filter);

    private static bool IsMatch<T>(VersionNodeReader node, (T State, NodeMatch<T> Matches) filter)
        => filter.Matches(node, filter.State);

    private static bool HasKey(VersionNodeReader node, string key) => node.Key.Equals(key, StringComparison.OrdinalIgnoreCase);

    private static bool ReadNext(ref ReadOnlySpan<byte> siblings, out VersionNodeReader node)
    {
        while (ShouldSkip(ref siblings, out node)) { }
        return node.IsValid;
    }

    private static bool ShouldSkip(ref ReadOnlySpan<byte> siblings, out VersionNodeReader node)
        => !VersionNodeReader.TryRead(ref siblings, out node) && !siblings.IsEmpty;

    // Display one string table, rather than mixing fields from different languages.
    private static bool ReadStringTables(ReadOnlySpan<byte> children, PEAdditionalInfo info)
        => TryFindNode(ref children, out _, info, ReadTable);

    private static bool ReadTable(VersionNodeReader table, PEAdditionalInfo info) => ReadStrings(table.Children, info);

    private static bool ReadStrings(ReadOnlySpan<byte> children, PEAdditionalInfo info)
    {
        return TryFindNode(ref children, out _, info, ApplyString) && ReadTailStrings(children, info);
    }

    private static bool ReadTailStrings(ReadOnlySpan<byte> children, PEAdditionalInfo info)
    {
        ApplyRemainingStrings(children, info);
        return true;
    }

    private static void ApplyRemainingStrings(ReadOnlySpan<byte> children, PEAdditionalInfo info)
    {
        while (ReadNext(ref children, out var node)) ApplyString(node, info);
    }

    private static bool ApplyString(VersionNodeReader node, PEAdditionalInfo info)
        => node.IsText && TryApplyKnownField(node, info);

    private static bool TryApplyKnownField(VersionNodeReader node, PEAdditionalInfo info)
        => VersionFields.TryGetValue(node.Key.ToString(), out var write) && ApplyText(info, write, GetText(node.Value));

    private static bool ApplyText(PEAdditionalInfo info, Action<PEAdditionalInfo, string> write, string text)
        => text.Length > 0 && StoreText(info, write, text);

    private static bool StoreText(PEAdditionalInfo info, Action<PEAdditionalInfo, string> write, string text)
    {
        write(info, text);
        return true;
    }

    private static string GetText(ReadOnlySpan<byte> value) => BeforeNull(MemoryMarshal.Cast<byte, char>(value)).ToString();

    private static ReadOnlySpan<char> BeforeNull(ReadOnlySpan<char> value)
        => value.IndexOf('\0') is >= 0 and var end ? value[..end] : value;

    private static void ReadTranslation(ReadOnlySpan<byte> children, PEAdditionalInfo info)
    {
        if (TryFindChild(ref children, "VarFileInfo", out var node)) ApplyTranslation(node.Children, info);
    }

    private static void ApplyTranslation(ReadOnlySpan<byte> children, PEAdditionalInfo info)
    {
        if (TryFindChild(ref children, "Translation", out var node)) ApplyTranslation(node, info);
    }

    private static void ApplyTranslation(VersionNodeReader node, PEAdditionalInfo info)
    {
        if (HasTranslation(node)) info.TranslationInfo = FormatTranslation(node.Value);
    }

    private static bool HasTranslation(VersionNodeReader node) => !node.IsText && node.Value.Length >= 4;

    private static string FormatTranslation(ReadOnlySpan<byte> value)
        => PEResourceParserVersionLanguage.GetReadableTranslationInfo(ReadUInt16LittleEndian(value), ReadUInt16LittleEndian(value[2..]));
}
