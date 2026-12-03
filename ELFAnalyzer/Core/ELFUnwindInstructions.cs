using System.Text;

namespace PersonalTools.ELFAnalyzer.Core
{
    internal static class ELFUnwindInstructions
    {
        internal static void Append(StringBuilder output, ReadOnlySpan<byte> bytes)
        {
            while (!bytes.IsEmpty) bytes = AppendInstruction(output, bytes, bytes[0]);
        }

        private static ReadOnlySpan<byte> AppendInstruction(StringBuilder output, ReadOnlySpan<byte> bytes, byte opcode) => opcode switch
        {
            0xb2 => AppendUleb(output, bytes),
            0x80 or >= 0x81 and <= 0x8f or 0xb1 or 0xb3 or >= 0xc6 and <= 0xc9 => AppendPair(output, bytes),
            _ => AppendSingle(output, bytes, opcode)
        };

        private static ReadOnlySpan<byte> AppendSingle(StringBuilder output, ReadOnlySpan<byte> bytes, byte opcode)
        {
            AppendSingleCommand(output, bytes, opcode);
            return bytes[1..];
        }

        private static void AppendSingleCommand(StringBuilder output, ReadOnlySpan<byte> bytes, byte opcode) => AppendCommand(output, bytes[..1], Single(opcode));

        private static ReadOnlySpan<byte> AppendPair(StringBuilder output, ReadOnlySpan<byte> bytes) =>
            bytes.Length >= 2 ? AppendValidPair(output, bytes) : Truncated(output, bytes);

        private static ReadOnlySpan<byte> AppendValidPair(StringBuilder output, ReadOnlySpan<byte> bytes)
        {
            AppendPairCommand(output, bytes);
            return bytes[2..];
        }

        private static void AppendPairCommand(StringBuilder output, ReadOnlySpan<byte> bytes) => AppendCommand(output, bytes[..2], DescribePair(bytes));
        private static string DescribePair(ReadOnlySpan<byte> bytes) => Pair(bytes[0], bytes[1]);

        private static ReadOnlySpan<byte> Truncated(StringBuilder output, ReadOnlySpan<byte> bytes)
        {
            AppendCommand(output, bytes, "truncated instruction");
            return [];
        }

        private static ReadOnlySpan<byte> AppendUleb(StringBuilder output, ReadOnlySpan<byte> bytes) => ReadUleb(output, bytes, bytes[1..]);
        private static ReadOnlySpan<byte> ReadUleb(StringBuilder output, ReadOnlySpan<byte> whole, ReadOnlySpan<byte> operand) =>
            AppendUleb(output, whole, ELFVariableData.ReadUleb(ref operand), operand);
        private static ReadOnlySpan<byte> AppendUleb(StringBuilder output, ReadOnlySpan<byte> bytes, ulong? value, ReadOnlySpan<byte> rest) =>
            value is <= (ulong.MaxValue - 0x204) / 4 ? AppendVsp(output, bytes, value.Value, rest) : Truncated(output, bytes);
        private static ReadOnlySpan<byte> AppendVsp(StringBuilder output, ReadOnlySpan<byte> bytes, ulong value, ReadOnlySpan<byte> rest)
        {
            AppendOperand(output, bytes, rest, value);
            return rest;
        }

        private static void AppendOperand(StringBuilder output, ReadOnlySpan<byte> bytes, ReadOnlySpan<byte> rest, ulong value) =>
            AppendCommand(output, WithoutTail(bytes, rest.Length), LargeVsp(value));
        private static ReadOnlySpan<byte> WithoutTail(ReadOnlySpan<byte> bytes, int remaining) => bytes[..(bytes.Length - remaining)];

        private static string LargeVsp(ulong value) => FormattableString.Invariant($"vsp = vsp + {0x204 + value * 4}");
        private static void AppendCommand(StringBuilder output, ReadOnlySpan<byte> bytes, string description) => output.AppendLine("  " + Hex(bytes) + "  " + description);
        private static string Hex(ReadOnlySpan<byte> bytes) => string.Join(' ', bytes.ToArray().Select(HexByte));
        private static string HexByte(byte value) => $"0x{value:x2}";

        private static string Single(byte opcode) => opcode < 0xb0 ? CoreRegister(opcode) : Coprocessor(opcode);
        private static string CoreRegister(byte opcode) => opcode switch
        {
            <= 0x3f => SmallVsp(opcode, '+'),
            <= 0x7f => SmallVsp(opcode, '-'),
            <= 0x9f => SetVsp(opcode & 15),
            _ => PopCore(opcode)
        };

        private static string Coprocessor(byte opcode) => opcode switch
        {
            0xb0 => "finish",
            0xb4 => "pop {ra_auth_code}",
            >= 0xb8 and <= 0xbf or >= 0xd0 and <= 0xd7 => PopRange("D", 8, opcode & 7),
            >= 0xc0 and <= 0xc5 => PopRange("wR", 10, opcode & 7),
            _ => "Spare"
        };

        private static string SmallVsp(byte opcode, char sign) => FormattableString.Invariant($"vsp = vsp {sign} {VspDelta(opcode)}");
        private static int VspDelta(byte opcode) => ((opcode & 63) + 1) * 4;
        private static string SetVsp(int register) => register is 13 or 15 ? "reserved" : FormattableString.Invariant($"vsp = r{register}");
        private static string PopCore(byte opcode) => Pop(WithLinkRegister(RegisterRange("r", 4, opcode & 7), opcode));
        private static IEnumerable<string> WithLinkRegister(IEnumerable<string> registers, byte opcode) => (opcode & 8) == 0 ? registers : registers.Append("r14");

        private static string Pair(byte opcode, byte operand) => opcode < 0xb0 ? CoreMask(opcode, operand) : Extension(opcode, operand);
        private static string CoreMask(byte opcode, byte operand) => PopCoreMask(((opcode & 15) << 8) | operand);
        private static string PopCoreMask(int mask) => mask == 0 ? "Refuse to unwind" : PopMask("r", 4, 12, mask);
        private static string Extension(byte opcode, byte operand) => opcode switch
        {
            0xb1 => SmallMask("r", operand),
            0xc7 => SmallMask("wCGR", operand),
            0xc6 => PopEncodedRange("wR", 0, operand),
            0xc8 => PopEncodedRange("D", 16, operand),
            _ => PopEncodedRange("D", 0, operand)
        };
        private static string SmallMask(string prefix, byte operand) => operand is >= 1 and <= 15 ? PopMask(prefix, 0, 4, operand) : "Spare";
        private static string PopEncodedRange(string prefix, int first, byte operand) => PopRange(prefix, first + (operand >> 4), operand & 15);
        private static string PopRange(string prefix, int first, int count) => Pop(RegisterRange(prefix, first, count));
        private static IEnumerable<string> RegisterRange(string prefix, int first, int count) => Range(first, count).Select(new RegisterNames(prefix, 0).Name);
        private static string PopMask(string prefix, int first, int count, int mask) => Pop(MaskedRegisters(prefix, first, count, mask));
        private static IEnumerable<string> MaskedRegisters(string prefix, int first, int count, int mask) =>
            RegisterIndices(count, mask).Select(new RegisterNames(prefix, first).Name);
        private static IEnumerable<int> Range(int first, int count) => Enumerable.Range(first, count + 1);
        private static IEnumerable<int> RegisterIndices(int count, int mask) => Enumerable.Range(0, count).Where(new RegisterMask(mask).Includes);
        private readonly record struct RegisterMask(int Mask)
        {
            internal bool Includes(int index) => HasBit(Mask, index);
        }
        private readonly record struct RegisterNames(string Prefix, int First)
        {
            internal string Name(int index) => Register(Prefix, First + index);
        }

        private static bool HasBit(int mask, int index) => (mask & (1 << index)) != 0;
        private static string Register(string prefix, int index) => FormattableString.Invariant($"{prefix}{index}");
        private static string Pop(IEnumerable<string> registers) => "pop {" + string.Join(", ", registers) + "}";
    }
}
