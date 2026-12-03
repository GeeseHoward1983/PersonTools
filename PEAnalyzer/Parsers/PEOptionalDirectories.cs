using PersonalTools.PEAnalyzer.Models;
using System.IO;

namespace PersonalTools.PEAnalyzer.Parsers;

/// <summary>Reads only complete data-directory entries inside the declared optional header.</summary>
internal static class PEOptionalDirectories
{
    internal static IMAGE_OPTIONAL_HEADER Read(BinaryReader reader, IMAGE_OPTIONAL_HEADER header, long end)
        => Finish(reader.BaseStream, end, WithDirectories(reader, header, end));

    private static IMAGE_OPTIONAL_HEADER WithDirectories(BinaryReader reader, IMAGE_OPTIONAL_HEADER header, long end)
    {
        SetDirectories(reader, ref header, end);
        return header;
    }

    private static void SetDirectories(BinaryReader reader, ref IMAGE_OPTIONAL_HEADER header, long end)
        => (header.LoaderFlags, header.NumberOfRvaAndSizes, header.DataDirectory) = ReadFields(reader, end);

    private static (uint Flags, uint Count, IMAGE_DATA_DIRECTORY[] Entries) ReadFields(BinaryReader reader, long end)
        => ReadFields(reader, end, reader.ReadUInt32(), reader.ReadUInt32());

    private static (uint Flags, uint Count, IMAGE_DATA_DIRECTORY[] Entries) ReadFields(BinaryReader reader, long end, uint flags, uint count)
        => (flags, count, ReadDirectories(reader, DirectoryCount(end - reader.BaseStream.Position, count)));

    private static int DirectoryCount(long available, uint declared)
        => (int)Math.Min(Math.Min(declared, PEConstants.MaxDataDirectories), available / PEConstants.DataDirectoryEntrySize);

    private static IMAGE_DATA_DIRECTORY[] ReadDirectories(BinaryReader reader, int count)
        => Enumerable.Repeat(DirectoryReader(reader), count).Select(ReadEntry).ToArray();

    private static Func<IMAGE_DATA_DIRECTORY> DirectoryReader(BinaryReader reader) => () => ReadDirectory(reader);
    private static IMAGE_DATA_DIRECTORY ReadEntry(Func<IMAGE_DATA_DIRECTORY> read) => read();

    private static IMAGE_DATA_DIRECTORY ReadDirectory(BinaryReader reader)
        => new() { VirtualAddress = reader.ReadUInt32(), Size = reader.ReadUInt32() };

    private static IMAGE_OPTIONAL_HEADER Finish(Stream stream, long end, IMAGE_OPTIONAL_HEADER header)
    {
        // The section table starts after the declared optional header, including padding.
        stream.Position = end;
        return header;
    }
}
