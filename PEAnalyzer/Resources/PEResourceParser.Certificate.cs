using PersonalTools.PEAnalyzer.Models;
using PersonalTools.PEAnalyzer.Parsers;
using System.IO;

namespace PersonalTools.PEAnalyzer.Resources;

internal static class PEResourceParserCertificate
{
    private const int HeaderSize = 8;
    private const int Alignment = 8;
    private const int MaximumEntries = 4096;

    // This reads the WIN_CERTIFICATE table, not Authenticode signature validity or trust.
    internal static void ParseCertificateInfo(FileStream fs, BinaryReader reader, PEInfo peInfo)
        => ReadCertificates(peInfo, new PEImageReader(reader, peInfo), fs.Length);

    private static void ReadCertificates(PEInfo info, PEImageReader image, long length)
    {
        SetReport(info);
        Inspect(info, image, length);
    }

    private static void SetReport(PEInfo info) => info.CurrentDirectory = info.Certificates;
    private static void Declare(PEImageReader image) => image.Report.Declare(image.Directory(PEConstants.DirectorySecurity));
    private static void Inspect(PEInfo info, PEImageReader image, long length)
    {
        Declare(image);
        Scan(image, info.AdditionalInfo, length);
    }

    private static void Scan(PEImageReader image, PEAdditionalInfo info, long length)
        => ApplyReport(info, ReadReport(image, length));

    private static void ApplyReport(PEAdditionalInfo info, (bool Present, string Text) report)
        => (info.IsSigned, info.CertificateInfo) = report;

    private static (bool, string) ReadReport(PEImageReader image, long length)
        => ReadReport(image, image.Directory(PEConstants.DirectorySecurity), length);

    private static (bool, string) ReadReport(PEImageReader image, IMAGE_DATA_DIRECTORY dir, long length)
        => IsMissing(dir) ? (false, "未包含数字签名") : ReadDeclaredTable(image, dir, length);

    private static bool IsMissing(IMAGE_DATA_DIRECTORY dir) => dir.VirtualAddress == 0 && dir.Size == 0;

    private static (bool, string) ReadDeclaredTable(PEImageReader image, IMAGE_DATA_DIRECTORY dir, long length)
        => IsTableRangeValid(dir, length) ? ScanTable(image, new(dir.VirtualAddress, dir.Size)) : image.Report.Skip("证书表范围无效", Incomplete);

    private static (bool, string) Incomplete => (false, "证书信息不完整");

    private static (bool, string) ScanTable(PEImageReader image, PEFileRange range)
        => new TableScan(image, range.Length).Scan(range.Offset);

    private static bool IsTableRangeValid(IMAGE_DATA_DIRECTORY dir, long length)
        => IsTableAligned(dir) && dir.Size <= length - dir.VirtualAddress;

    private static bool IsTableAligned(IMAGE_DATA_DIRECTORY dir)
        => dir.VirtualAddress != 0 && dir.VirtualAddress % Alignment == 0 && dir.Size >= HeaderSize && dir.Size % Alignment == 0;

    private sealed class TableScan(PEImageReader image, long remaining)
    {
        private readonly List<string> descriptions = [];

        internal (bool, string) Scan(long position)
        {
            VisitEntries(position);
            return Report();
        }

        private void VisitEntries(long position)
        {
            while (TryAddNext(ref position)) { }
        }

        private bool TryAddNext(ref long position) => CanReadNext && TryAdd(ref position);

        private bool CanReadNext => remaining > 0 && descriptions.Count < MaximumEntries;

        private bool TryAdd(ref long position)
            => TryAdd(ref position, image.ReadStruct<WIN_CERTIFICATE>(position));

        private bool TryAdd(ref long position, WIN_CERTIFICATE header)
            => header.dwLength >= HeaderSize && TryAdd(ref position, header, PaddedLength(header.dwLength));

        private bool TryAdd(ref long position, WIN_CERTIFICATE header, long size)
            => size <= remaining && Add(ref position, header, size);

        private bool Add(ref long position, WIN_CERTIFICATE header, long size)
        {
            StoreDescription(header);
            return Advance(ref position, size);
        }

        private void StoreDescription(WIN_CERTIFICATE header) => descriptions.Add(Describe(header));

        private bool Advance(ref long position, long size)
        {
            ConsumeAlignedBytes(size);
            return AdvancePosition(ref position, size);
        }

        private void ConsumeAlignedBytes(long size) => remaining -= size;

        private static bool AdvancePosition(ref long position, long size)
        {
            position += size;
            return true;
        }

        private (bool, string) Report()
        {
            RecordCount();
            return FinishReport();
        }

        private void RecordCount() => image.Report.RecordCount(descriptions.Count);
        private (bool, string) FinishReport() => CanReadNext ? image.Report.Skip("证书表损坏", Incomplete) : Complete();
        private (bool, string) Complete()
        {
            CheckRemaining();
            return (true, TableSummary());
        }

        private string TableSummary() => FormatTable(descriptions, remaining > 0);
        private void CheckRemaining()
        {
            if (remaining > 0) image.Report.LimitReached("证书表超限");
        }
    }

    private static long PaddedLength(uint length) => ((long)length + (Alignment - 1)) & ~(Alignment - 1L);

    private static string FormatTable(List<string> descriptions, bool skipped)
        => FormatEntries(descriptions) + (skipped ? "（已达到读取上限）" : string.Empty);

    private static string FormatEntries(List<string> descriptions)
        => descriptions.Count == 1 ? descriptions[0] : DescribeEntries(descriptions);

    private static string DescribeEntries(List<string> descriptions)
        => $"{descriptions.Count} 个证书 -> {string.Join("; ", descriptions)}";

    private static string Describe(WIN_CERTIFICATE header)
        => $"类型: {GetTypeName(header.wCertificateType)}, 长度: {header.dwLength} 字节, 修订版: 0x{header.wRevision:X4}";

    private static string GetTypeName(ushort type) => type switch
    {
        0x0001 => "X509",
        0x0002 => "PKCS#7",
        0x0003 => "Reserved(0x0003)",
        0x0004 => "Terminal Server",
        _ => "未知",
    };
}
