using PersonalTools.Enums;
using System.Collections.Frozen;
using System.Globalization;

namespace PersonalTools.ELFAnalyzer.Core
{
    // Built-in catalogs are tab-separated and decoded once at static initialization.
    // Index builders reject duplicate keys; flag tables preserve their declared order.
    internal static class ELFLabelTable
    {
        internal static FrozenDictionary<T, string> Named<T>(string table) where T : struct, Enum =>
            BuildIndex(table, EnumKey<T>, Label);

        internal static FrozenDictionary<ulong, string> Numbered(string table) =>
            Numbered(table, Label);

        internal static FrozenDictionary<ulong, T> Numbered<T>(string table, Func<string[], T> value) =>
            BuildIndex(table, NumberKey, value);

        private static FrozenDictionary<TKey, TValue> BuildIndex<TKey, TValue>(string table,
            Func<string[], TKey> key, Func<string[], TValue> value) where TKey : notnull =>
            IndexRows(Rows(table), key, value);

        private static FrozenDictionary<TKey, TValue> IndexRows<TKey, TValue>(IEnumerable<string[]> rows,
            Func<string[], TKey> key, Func<string[], TValue> value) where TKey : notnull =>
            rows.ToDictionary(key, value).ToFrozenDictionary();

        internal static (uint Mask, string Label)[] Flags(string table) => Rows(table).Select(ParseFlag).ToArray();
        internal static (SectionAttributes Flag, char Char)[] SectionFlags(string table) => Rows(table).Select(ParseSectionFlag).ToArray();

        private static IEnumerable<string[]> Rows(string table) => Lines(table).Select(Columns);
        private static string[] Lines(string table) => table.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        private static string[] Columns(string line) => line.Split('\t');
        private static string Code(string[] row) => row[0];
        private static string Label(string[] row) => row[1];
        private static ulong NumberKey(string[] row) => ulong.Parse(Code(row), NumberStyles.None, CultureInfo.InvariantCulture);
        private static T EnumKey<T>(string[] row) where T : struct, Enum => Enum.Parse<T>(Code(row));
        private static uint Mask(string[] row) => uint.Parse(Code(row), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
        private static (uint, string) ParseFlag(string[] row) => (Mask(row), Label(row));
        private static (SectionAttributes, char) ParseSectionFlag(string[] row) => (EnumKey<SectionAttributes>(row), char.Parse(Label(row)));
    }
}
