using PersonalTools.PEAnalyzer.Models;
using System.IO;
using System.Reflection.PortableExecutable;
using System.Runtime.InteropServices;

namespace PersonalTools.PEAnalyzer.Parsers;

internal static class PEDebugParser
{
    private const int EntrySize = 28;
    private const int PageEntries = 256;

    // Only IMAGE_DEBUG_DIRECTORY.Type matters. A REPRO marker need not have a payload.
    [StructLayout(LayoutKind.Explicit, Size = EntrySize)]
    private struct DebugEntry
    {
        [FieldOffset(12)] public DebugDirectoryEntryType Type;
    }

    internal static void ParseDebugDirectory(FileStream fs, BinaryReader reader, PEInfo info)
        => info.NtHeaders = info.NtHeaders with { IsReproducible = HasReproMarker(new PEImageReader(reader, info)) };

    private static bool HasReproMarker(PEImageReader image)
        => HasReproMarker(image, image.MapDirectory(image.Directory(PEConstants.DirectoryDebug)));

    private static bool HasReproMarker(PEImageReader image, PEFileRange range)
        => image.ReadPages<DebugEntry>(range, PageEntries).Any(ContainsRepro);

    private static bool ContainsRepro(DebugEntry[] page) => Array.Exists(page, IsRepro);

    private static bool IsRepro(DebugEntry entry) => entry.Type == DebugDirectoryEntryType.Reproducible;
}
