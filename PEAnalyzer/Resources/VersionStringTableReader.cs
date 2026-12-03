using PersonalTools.PEAnalyzer.Models;
using System.Globalization;
using System.Runtime.InteropServices;
using static System.Buffers.Binary.BinaryPrimitives;

namespace PersonalTools.PEAnalyzer.Resources;

/// <summary>Reads one localized string table from a version resource.</summary>
internal static class VersionStringTableReader
{
    internal static bool Read(ReadOnlySpan<byte> children, PEAdditionalInfo info)
        => Read(children, info, ReadPreferredTranslation(children));

    private static bool Read(ReadOnlySpan<byte> children, PEAdditionalInfo info, uint? preferred)
    {
        StoreTranslation(info, preferred);
        return ReadStringInfo(children, info, preferred);
    }

    private static bool ReadStringInfo(ReadOnlySpan<byte> children, PEAdditionalInfo info, uint? preferred)
        => TryFindChild(ref children, "StringFileInfo", out var node) && ReadStringTables(node.Children, info, preferred);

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

    // Prefer the declared translation, otherwise use the first populated table without mixing languages.
    private static bool ReadStringTables(ReadOnlySpan<byte> children, PEAdditionalInfo info, uint? preferred)
        => ReadPreferredTable(children, info, preferred) || TryFindNode(ref children, out _, info, ReadTable);

    private static bool ReadPreferredTable(ReadOnlySpan<byte> children, PEAdditionalInfo info, uint? preferred)
        => preferred.HasValue && TryFindNode(ref children, out _, (info, preferred.Value), ReadMatchingTable);

    private static bool ReadMatchingTable(VersionNodeReader table, (PEAdditionalInfo Info, uint Id) preferred)
        => ReadTableId(table) == preferred.Id && ReadTable(table, preferred.Info);

    private static bool ReadTable(VersionNodeReader table, PEAdditionalInfo info)
        => ReadStrings(table.Children, info) && RecordTableTranslation(table, info);

    private static bool RecordTableTranslation(VersionNodeReader table, PEAdditionalInfo info)
    {
        StoreTranslation(info, ReadTableId(table));
        return true;
    }

    private static uint? ReadTableId(VersionNodeReader table) => ParseTableId(table.Key);

    private static uint? ParseTableId(ReadOnlySpan<char> key)
        => key.Length == 8 && uint.TryParse(key, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint id) ? id : null;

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
        => VersionStringFields.TryGetSetter(node.Key, out var write) && ApplyText(info, write, GetText(node.Value));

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

    private static uint? ReadPreferredTranslation(ReadOnlySpan<byte> children)
        => TryFindChild(ref children, "VarFileInfo", out var node) ? ReadTranslation(node.Children) : null;

    private static uint? ReadTranslation(ReadOnlySpan<byte> children)
        => TryFindChild(ref children, "Translation", out var node) ? ReadTranslation(node) : null;

    private static uint? ReadTranslation(VersionNodeReader node)
        => !node.IsText && node.Value.Length >= sizeof(uint) ? DecodeTranslation(node.Value) : null;

    private static uint DecodeTranslation(ReadOnlySpan<byte> value)
        => MakeTranslationId(ReadUInt16LittleEndian(value), ReadUInt16LittleEndian(value[2..]));

    private static uint MakeTranslationId(uint language, uint codePage) => (language << 16) | codePage;

    private static void StoreTranslation(PEAdditionalInfo info, uint? id)
    {
        if (id is uint value) info.TranslationInfo = FormatTranslation(value);
    }

    private static string FormatTranslation(uint id)
        => PEResourceParserVersionLanguage.GetReadableTranslationInfo(id >> 16, (ushort)id);
}
