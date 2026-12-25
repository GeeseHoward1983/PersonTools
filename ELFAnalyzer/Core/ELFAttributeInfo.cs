using PersonalTools.ELFAnalyzer.Models;
using PersonalTools.Enums;
using System.Text;
using System.Collections.Frozen;

namespace PersonalTools.ELFAnalyzer.Core
{
    internal static class ELFAttributeInfo
    {
        private const string NoAttributes = "No attribute sections found.";
        private readonly record struct Dialect(string Vendor, ushort Machine, bool LittleEndian);
        private delegate string? ValueReader(ref ReadOnlySpan<byte> bytes);

        public static string GetFormattedAttributeInfo(ELFParser parser) => WithFallback(JoinSections(parser));
        private static string WithFallback(string text) => text.Length == 0 ? NoAttributes + Environment.NewLine : text;
        internal static string JoinSections(ELFParser parser) => ELFSequence.Join(Sections(parser), new SectionFormatter(parser).Format);
        private sealed record SectionFormatter(ELFParser Parser)
        {
            internal string Format(ELFSectionHeader section) => FormatSection(Parser, section);
        }

        private static IEnumerable<ELFSectionHeader> Sections(ELFParser parser) => parser.SectionHeaders.Where(IsAttributeSection);
        private static bool IsAttributeSection(ELFSectionHeader section) => section.sh_type is (uint)SectionType.SHT_GNU_ATTRIBUTES or (uint)SectionType.SHT_ARM_ATTRIBUTES;
        private static string FormatSection(ELFParser parser, ELFSectionHeader section) => FormatSection(parser.SectionBytes(section), parser.Header);
        private static string FormatSection(ReadOnlySpan<byte> bytes, ELFHeader header) => bytes.StartsWith("A"u8) ? FormatVendors(bytes[1..], header) : "";
        private static string FormatVendors(ReadOnlySpan<byte> bytes, ELFHeader header) => WithTrailingLine(FormatVendorBlocks(new StringBuilder(), bytes, header));
        private static string WithTrailingLine(StringBuilder output) => output.Length == 0 ? "" : output.AppendLine().ToString();

        private static StringBuilder FormatVendorBlocks(StringBuilder output, ReadOnlySpan<byte> bytes, ELFHeader header) =>
            WalkVendors(new VendorState(output, header), bytes);

        private sealed record VendorState(StringBuilder Output, ELFHeader Header);
        private static StringBuilder WalkVendors(VendorState state, ReadOnlySpan<byte> bytes)
        {
            ELFVariableData.Walk(state, bytes, AppendVendorBlock);
            return state.Output;
        }

        private static ReadOnlySpan<byte> AppendVendorBlock(VendorState state, ReadOnlySpan<byte> bytes) =>
            AppendVendorBlock(state.Output, bytes, state.Header);

        private static ReadOnlySpan<byte> AppendVendorBlock(StringBuilder output, ReadOnlySpan<byte> bytes, ELFHeader header) =>
            AppendVendorBlock(output, bytes, header, ELFParserUtils.ReadUInt32(bytes, header.IsLittleEndian()));

        private static ReadOnlySpan<byte> AppendVendorBlock(StringBuilder output, ReadOnlySpan<byte> bytes, ELFHeader header, uint length) =>
            Fits(bytes, length, 5) ? AppendBoundedVendor(output, bytes, header, (int)length) : [];

        private static bool Fits(ReadOnlySpan<byte> bytes, uint length, int minimum) => length >= minimum && length <= bytes.Length;

        private static ReadOnlySpan<byte> AppendBoundedVendor(StringBuilder output, ReadOnlySpan<byte> bytes, ELFHeader header, int length)
        {
            AppendVendorPayload(output, bytes, header, length);
            return bytes[length..];
        }

        private static void AppendVendorPayload(StringBuilder output, ReadOnlySpan<byte> bytes, ELFHeader header, int length) => AppendVendor(output, VendorPayload(bytes, length), header);
        private static ReadOnlySpan<byte> VendorPayload(ReadOnlySpan<byte> bytes, int length) => bytes[4..length];

        private static void AppendVendor(StringBuilder output, ReadOnlySpan<byte> bytes, ELFHeader header) =>
            AppendVendor(output, ELFVariableData.ReadCString(ref bytes), bytes, header);

        private static void AppendVendor(StringBuilder output, string? vendor, ReadOnlySpan<byte> bytes, ELFHeader header)
        {
            if (vendor != null) AppendVendor(output, bytes, ToDialect(vendor, header));
        }

        private static Dialect ToDialect(string vendor, ELFHeader header) => new(vendor, header.E_machine, header.IsLittleEndian());

        private static void AppendVendor(StringBuilder output, ReadOnlySpan<byte> bytes, Dialect dialect)
        {
            AppendVendorName(output, dialect.Vendor);
            AppendScopes(output, bytes, dialect);
        }

        private static void AppendVendorName(StringBuilder output, string vendor) => output.AppendLine("Attribute Section: " + vendor);

        private static void AppendScopes(StringBuilder output, ReadOnlySpan<byte> bytes, Dialect dialect)
        {
            while (!bytes.IsEmpty) bytes = AppendScope(output, bytes, dialect);
        }

        private static ReadOnlySpan<byte> AppendScope(StringBuilder output, ReadOnlySpan<byte> bytes, Dialect dialect) =>
            AppendScope(output, bytes, dialect, ELFVariableData.ReadUleb(ref bytes), bytes);

        private static ReadOnlySpan<byte> AppendScope(StringBuilder output, ReadOnlySpan<byte> whole, Dialect dialect, ulong? tag, ReadOnlySpan<byte> rest) =>
            AppendScope(output, whole, dialect, tag, whole.Length - rest.Length, ELFParserUtils.ReadUInt32(rest, dialect.LittleEndian));

        private static ReadOnlySpan<byte> AppendScope(StringBuilder output, ReadOnlySpan<byte> bytes, Dialect dialect, ulong? tag, int width, uint length) =>
            Fits(bytes, length, width + 4) ? AppendBoundedScope(new ScopeState(output, dialect, tag, width + 4), bytes, (int)length) : [];

        private sealed record ScopeState(StringBuilder Output, Dialect Dialect, ulong? Tag, int PayloadOffset);
        private static ReadOnlySpan<byte> AppendBoundedScope(ScopeState state, ReadOnlySpan<byte> bytes, int size) => ELFVariableData.Visit(state, bytes, size, AppendScopeContent);

        private static void AppendScopeContent(ScopeState state, ReadOnlySpan<byte> bytes, int size)
        {
            if (state.Tag == 1) AppendFile(state, ScopeBytes(state, bytes, size));
        }

        private static ReadOnlySpan<byte> ScopeBytes(ScopeState state, ReadOnlySpan<byte> bytes, int size) => bytes[state.PayloadOffset..size];

        private static void AppendFile(ScopeState state, ReadOnlySpan<byte> bytes) => AppendFile(new AttributeState(state.Output, state.Dialect), bytes);

        private static void AppendFile(AttributeState state, ReadOnlySpan<byte> bytes)
        {
            state.AppendTitle();
            WalkFile(state, bytes);
        }

        private static void WalkFile(AttributeState state, ReadOnlySpan<byte> bytes) => ELFVariableData.Walk(state, bytes, AppendAttribute);

        private sealed record AttributeState(StringBuilder Output, Dialect Dialect)
        {
            internal void AppendTitle() => Output.AppendLine("File Attributes");
        }
        private static ReadOnlySpan<byte> AppendAttribute(AttributeState state, ReadOnlySpan<byte> bytes) => AppendAttribute(state.Output, bytes, state.Dialect);

        private static ReadOnlySpan<byte> AppendAttribute(StringBuilder output, ReadOnlySpan<byte> bytes, Dialect dialect) =>
            AppendValue(output, ELFVariableData.ReadUleb(ref bytes), bytes, dialect);

        private static ReadOnlySpan<byte> AppendValue(StringBuilder output, ulong? tag, ReadOnlySpan<byte> bytes, Dialect dialect) =>
            tag is > 0 ? WriteValue(output, bytes, AttributeName(dialect, tag.Value), ValueFormat(dialect, tag.Value)) : [];

        private static ReadOnlySpan<byte> WriteValue(StringBuilder output, ReadOnlySpan<byte> bytes, string name, ValueReader reader)
        {
            ReadAndWriteValue(output, name, reader, ref bytes);
            return bytes;
        }

        private static void ReadAndWriteValue(StringBuilder output, string name, ValueReader reader, ref ReadOnlySpan<byte> bytes) => WriteValue(output, name, reader(ref bytes));

        private static void WriteValue(StringBuilder output, string name, string? value)
        {
            if (value != null) output.AppendLine("  " + name + ": " + value);
        }

        private static string AttributeName(Dialect dialect, ulong tag) => DialectName(dialect, tag) ?? $"Tag_unknown_{tag}";
        private static string? DialectName(Dialect dialect, ulong tag) => dialect.Vendor switch
        {
            "aeabi" => ArmName(tag),
            "riscv" => s_riscvNames.GetValueOrDefault(tag),
            _ => GnuName(dialect.Machine, tag)
        };

        private static string? ArmName(ulong tag) => FindArmTag(tag)?.Name;
        private static string? GnuName(ushort machine, ulong tag) => tag == 32 ? "Tag_compatibility" : MachineName(machine, tag);
        private static string? MachineName(ushort machine, ulong tag) => machine switch
        {
            (ushort)EMachine.EM_MIPS => MipsTag(tag)?.Name,
            (ushort)EMachine.EM_PPC or (ushort)EMachine.EM_PPC64 => s_powerNames.GetValueOrDefault(tag),
            _ => null
        };

        private static ValueReader ValueFormat(Dialect dialect, ulong tag) => dialect.Vendor switch
        {
            "aeabi" => ArmFormat(tag),
            "riscv" => RiscvFormat(tag),
            _ => GnuFormat(dialect.Machine, tag)
        };

        private static ValueReader RiscvFormat(ulong tag) => tag switch
        {
            4 => ReadStackAlignment,
            5 => QuotedString,
            6 => ReadUnalignedAccess,
            _ => GenericFormat(tag)
        };

        private static ValueReader ArmFormat(ulong tag) => ArmSpecialReader(tag) ?? TableReader(tag, ArmValues(tag));
        private static ValueReader? ArmSpecialReader(ulong tag) => tag switch
        {
            4 or 5 or 67 => QuotedString,
            7 => ReadProfile,
            24 => ReadRequiredAlignment,
            25 => ReadPreservedAlignment,
            32 => ArmCompatibility,
            64 => ReadNoDefaults,
            65 => AlsoCompatible,
            _ => null
        };

        private static ValueReader GnuFormat(ushort machine, ulong tag) => tag == 32 ? GnuCompatibility : MachineFormat(machine, tag);
        private static ValueReader MachineFormat(ushort machine, ulong tag) => machine switch
        {
            (ushort)EMachine.EM_MIPS => TableReader(tag, MipsTag(tag)?.Values),
            (ushort)EMachine.EM_PPC or (ushort)EMachine.EM_PPC64 => PowerFormat(tag),
            _ => GenericFormat(tag)
        };

        private static ValueReader PowerFormat(ulong tag) => tag switch
        {
            4 => ReadPowerFloat,
            8 => ReadPowerVector,
            12 => ReadPowerStruct,
            _ => GenericFormat(tag)
        };

        private static ValueReader TableReader(ulong tag, string[]? values) => values is { Length: > 0 } ? EnumReader(values) : GenericFormat(tag);
        private static string? ReadStackAlignment(ref ReadOnlySpan<byte> bytes) => FormatNumber(ref bytes, StackAlignment);
        private static string StackAlignment(ulong value) => Decimal(value) + "-bytes";
        private static string? ReadUnalignedAccess(ref ReadOnlySpan<byte> bytes) => FormatNumber(ref bytes, UnalignedAccess);
        private static string? ReadProfile(ref ReadOnlySpan<byte> bytes) => FormatNumber(ref bytes, Profile);
        private static string? ReadRequiredAlignment(ref ReadOnlySpan<byte> bytes) => FormatNumber(ref bytes, RequiredAlignment);
        private static string? ReadPreservedAlignment(ref ReadOnlySpan<byte> bytes) => FormatNumber(ref bytes, PreserveAlignment);
        private static string? ReadNoDefaults(ref ReadOnlySpan<byte> bytes) => FormatNumber(ref bytes, static _ => "True");
        private static string? ReadPowerFloat(ref ReadOnlySpan<byte> bytes) => FormatNumber(ref bytes, PowerFloat);
        private static string? ReadPowerVector(ref ReadOnlySpan<byte> bytes) => FormatNumber(ref bytes, PowerVector);
        private static string? ReadPowerStruct(ref ReadOnlySpan<byte> bytes) => FormatNumber(ref bytes, PowerStruct);

        private static ValueReader GenericFormat(ulong tag) => (tag & 1) != 0 ? QuotedString : Number;
        private static string? QuotedString(ref ReadOnlySpan<byte> bytes) => Quote(ELFVariableData.ReadCString(ref bytes));
        private static string? Quote(string? text) => text == null ? null : $"\"{text}\"";
        private static string? Number(ref ReadOnlySpan<byte> bytes) => FormatNumber(ref bytes, Decimal);
        private static string Decimal(ulong number) => FormattableString.Invariant($"{number}");
        private static string Unknown(ulong number) => FormattableString.Invariant($"??? ({number})");
        private static string? FormatNumber(ref ReadOnlySpan<byte> bytes, Func<ulong, string> format) =>
            ELFVariableData.ReadUleb(ref bytes) is ulong number ? format(number) : null;
        private static ValueReader EnumReader(string[] values) => NumericReader(number => Lookup(values, number));
        private static ValueReader NumericReader(Func<ulong, string> format) => (ref ReadOnlySpan<byte> bytes) => FormatNumber(ref bytes, format);
        private static string Lookup(string[] values, ulong number) => number < (ulong)values.Length ? values[(int)number] : Unknown(number);
        private static string? ArmCompatibility(ref ReadOnlySpan<byte> bytes) => Compatibility(ref bytes, arm: true);
        private static string? GnuCompatibility(ref ReadOnlySpan<byte> bytes) => Compatibility(ref bytes, arm: false);
        private static string? Compatibility(ref ReadOnlySpan<byte> bytes, bool arm) => Compatibility(ELFVariableData.ReadUleb(ref bytes), ELFVariableData.ReadCString(ref bytes), arm);
        private static string? Compatibility(ulong? flag, string? vendor, bool arm) => flag.HasValue && vendor != null ? CompatibilityText(flag.Value, vendor, arm) : null;
        private static string CompatibilityText(ulong flag, string vendor, bool arm) => arm && flag == 0 ? "No" : FormattableString.Invariant($"flag = {flag}, vendor = {vendor}");
        private static string? AlsoCompatible(ref ReadOnlySpan<byte> bytes) =>
            bytes.StartsWith("\u0006"u8) ? ReadCompatibleArchitecture(ref bytes) : OtherCompatibility(ref bytes);

        private static string? OtherCompatibility(ref ReadOnlySpan<byte> bytes) => EmptyMeansNone(ELFVariableData.ReadCString(ref bytes));
        private static string? EmptyMeansNone(string? value) => value is { Length: 0 } ? "None" : value;

        // Tag_CPU_arch has a ULEB value before the final NUL. Architecture 0
        // (Pre-v4) itself encodes as a zero byte, so this is not an ordinary C string.
        private static string? ReadCompatibleArchitecture(ref ReadOnlySpan<byte> bytes)
        {
            bytes = bytes[1..];
            return ReadCompatibleValue(ref bytes);
        }

        private static string? ReadCompatibleValue(ref ReadOnlySpan<byte> bytes) =>
            CompleteCompatibility(ref bytes, ELFVariableData.ReadUleb(ref bytes));

        private static string? CompleteCompatibility(ref ReadOnlySpan<byte> bytes, ulong? architecture) =>
            architecture.HasValue && bytes.StartsWith("\0"u8) ? CompatibleArchitecture(ref bytes, architecture.Value) : null;

        private static string CompatibleArchitecture(ref ReadOnlySpan<byte> bytes, ulong architecture)
        {
            bytes = bytes[1..];
            return ArchitectureName(architecture);
        }

        private static string ArchitectureName(ulong architecture) => Lookup(s_armTags[6].Values, architecture);

        private static string Profile(ulong val) => val switch { 0 => "None", 'A' => "Application", 'R' => "Realtime", 'M' => "Microcontroller", 'S' => "Application or Realtime", _ => Unknown(val) };
        private static string PreserveAlignment(ulong val) => val switch { 0 => "None", 1 => "8-byte, except leaf SP", 2 => "8-byte", 3 => "??? 3", >= 4 and <= 12 => ExtendedAlign(val) + ", except leaf SP", _ => Unknown(val) };
        private static string RequiredAlignment(ulong val) => val switch { 0 => "None", 1 => "8-byte", 2 => "4-byte", 3 => "??? 3", >= 4 and <= 12 => ExtendedAlign(val), _ => Unknown(val) };
        private static string ExtendedAlign(ulong val) => FormattableString.Invariant($"8-byte and up to {1 << (int)val}-byte extended");
        private static string UnalignedAccess(ulong val) => val switch { 0 => "No unaligned access", 1 => "Unaligned access", _ => Unknown(val) };
        private static string PowerFloat(ulong val) => UnknownPrefix(val, 15) + FloatMode(val) + ", " + LongDoubleMode(val);
        private static string FloatMode(ulong val) => (val & 3) switch { 0 => "unspecified hard/soft float", 1 => "hard float", 2 => "soft float", _ => "single-precision hard float" };
        private static string LongDoubleMode(ulong val) => (val & 12) switch { 0 => "unspecified long double", 4 => "128-bit IBM long double", 8 => "64-bit long double", _ => "128-bit IEEE long double" };
        private static string PowerVector(ulong val) => UnknownPrefix(val, 3) + VectorMode(val);
        private static string VectorMode(ulong val) => (val & 3) switch { 0 => "unspecified", 1 => "generic", 2 => "AltiVec", _ => "SPE" };
        private static string PowerStruct(ulong val) => val switch { 0 => "unspecified", 1 => "r3/r4", 2 => "memory", _ => $"(0x{val:x})" };
        private static string UnknownPrefix(ulong val, ulong max) => val > max ? $"(0x{val:x}), " : "";

        private sealed record TagLabel(string Name, string[] Values);

        private static readonly FrozenDictionary<ulong, TagLabel> s_armTags = ELFLabelTable.Numbered(ELFAttributeLabels.Arm, ParseTag);
        private static readonly FrozenDictionary<ulong, TagLabel> s_mipsTags = ELFLabelTable.Numbered(ELFAttributeLabels.Mips, ParseTag);
        private static readonly FrozenDictionary<ulong, string> s_riscvNames = ELFLabelTable.Numbered(ELFAttributeLabels.Riscv);
        private static readonly FrozenDictionary<ulong, string> s_powerNames = ELFLabelTable.Numbered(ELFAttributeLabels.PowerPc);

        private static TagLabel ParseTag(string[] row) => new(row[1], row[2..]);
        private static string[]? ArmValues(ulong tag) => FindArmTag(tag)?.Values;
        private static TagLabel? FindArmTag(ulong tag) => s_armTags.GetValueOrDefault(tag);
        private static TagLabel? MipsTag(ulong tag) => s_mipsTags.GetValueOrDefault(tag);
    }
}
