using PersonalTools.PEAnalyzer.Models;
using PersonalTools.PEAnalyzer.Parsers;
using System.IO;
using static System.Buffers.Binary.BinaryPrimitives;

namespace PersonalTools.PEAnalyzer.Resources;

internal static class PEResourceParserVersion
{
    private const uint VersionType = 16;
    internal static void ParseVersionInfo(FileStream fs, BinaryReader reader, PEInfo peInfo)
        => ApplyVersion(new ResourceDirectoryReader(new PEImageReader(reader, peInfo), peInfo.Versions), peInfo);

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
        => FindVersion(resources) ?? WithVersionMessage(new(), MissingVersionMessage(resources));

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
        => leaf => ReadCandidate(resources, leaf);

    private static PEAdditionalInfo? ReadCandidate(ResourceDirectoryReader resources, ResourceLeaf leaf)
        => ReportVersion(resources.Report, ReadVersion(resources.ReadData(leaf, ushort.MaxValue)));

    private static PEAdditionalInfo? ReportVersion(DirectoryReport report, PEAdditionalInfo? value)
        => value is null ? report.Skip<PEAdditionalInfo?>("版本资源无效", null) : CountVersion(report, value);

    private static PEAdditionalInfo CountVersion(DirectoryReport report, PEAdditionalInfo version)
    {
        report.Count++;
        return version;
    }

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
        => VersionStringTableReader.Read(children, info) || HasFixedOrTranslation(info) ? info : null;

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
}
