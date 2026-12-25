using System.IO;

namespace PersonalTools.Utils.Hash
{
    /// <summary>CRC 算法参数。</summary>
    internal sealed record CrcAlgorithm
    {
        // 全部使用 init：Algorithms 是进程级共享的只读单例表，init 使对象构造后不可再被就地改写，
        // 保护共享不变量（避免任意调用方 Algorithms[i].Polynomial = ... 破坏其他使用方且非线程安全）。
        public required string Name { get; init; }
        public required string PolynomialFormula { get; init; }
        public int Width { get; init; }
        public uint Polynomial { get; init; }
        public uint InitialValue { get; init; }
        public uint FinalXor { get; init; }
        public bool ReverseInput { get; init; }
        public bool ReverseOutput { get; init; }
    }

    /// <summary>
    /// CRC 计算核心（与 UI 无关）：内置常用算法表 + 位串行计算，
    /// 把 CRC 算法域从 CrcComputeControl 中剥离，降低控件类耦合。
    /// </summary>
    internal static class CrcCalculator
    {
        public static IReadOnlyList<CrcAlgorithm> Algorithms { get; } = Presets.Create();

        private static class Presets
        {
            public static IReadOnlyList<CrcAlgorithm> Create() => [.. Crc8(), .. Crc16(), .. Crc32()];

            private static CrcAlgorithm[] Crc8() => [.. Crc8Poly07(), Make("CRC-8/MAXIM", Max8(), 0, 0, true)];
            private static CrcAlgorithm[] Crc8Poly07() =>
            [
                Make("CRC-8", Standard8(), 0, 0, false),
                Make("CRC-8/ITU", Standard8(), 0, 0x55, false),
                Make("CRC-8/ROHC", Standard8(), 0xFF, 0, true),
            ];

            private static CrcAlgorithm[] Crc16() => [.. Crc16Ibm(), .. Crc16Ccitt(), Make("CRC-16/DNP", Dnp(), 0, 0xFFFF, true)];
            private static CrcAlgorithm[] Crc16Ibm() =>
            [
                Make("CRC-16/IBM", Ibm16(), 0, 0, true),
                Make("CRC-16/MAXIM", Ibm16(), 0, 0xFFFF, true),
                Make("CRC-16/USB", Ibm16(), 0xFFFF, 0xFFFF, true),
                Make("CRC-16/MODBUS", Ibm16(), 0xFFFF, 0, true),
            ];
            private static CrcAlgorithm[] Crc16Ccitt() =>
            [
                Make("CRC-16/CCITT", Ccitt16(), 0, 0, true),
                Make("CRC-16/CCITT-FALSE", Ccitt16(), 0xFFFF, 0, false),
                Make("CRC-16/X25", Ccitt16(), 0xFFFF, 0xFFFF, true),
                Make("CRC-16/XMODEM", Ccitt16(), 0, 0, false),
            ];
            private static CrcAlgorithm[] Crc32() =>
            [
                Make("CRC-32", Ieee32(), uint.MaxValue, uint.MaxValue, true),
                Make("CRC-32/MPEG-2", Ieee32(), uint.MaxValue, 0, false),
            ];

            private static Polynomial Standard8() => new(8, 0x07, "x8 + x2 + x + 1");
            private static Polynomial Max8() => new(8, 0x31, "x8 + x5 + x4 + 1");
            private static Polynomial Ibm16() => new(16, 0x8005, "x16 + x15 + x2 + 1");
            private static Polynomial Ccitt16() => new(16, 0x1021, "x16 + x12 + x5 + 1");
            private static Polynomial Dnp() => new(16, 0x3D65, "x16 + x13 + x12 + x11 + x10 + x8 + x6 + x5 + x2 + 1");
            private static Polynomial Ieee32() => new(32, 0x04C11DB7, "x32 + x26 + x23 + x22 + x16 + x12 + x11 + x10 + x8 + x7 + x5 + x4 + x2 + x + 1");

            private readonly record struct Polynomial(int Width, uint Bits, string Formula);

            private static CrcAlgorithm Make(string name, Polynomial polynomial, uint initial, uint finalXor, bool reflected) => Seed(name, polynomial) with
            {
                InitialValue = initial,
                FinalXor = finalXor,
                ReverseInput = reflected,
                ReverseOutput = reflected,
            };

            private static CrcAlgorithm Seed(string name, Polynomial polynomial) => new()
            {
                Name = name,
                PolynomialFormula = polynomial.Formula,
                Width = polynomial.Width,
                Polynomial = polynomial.Bits,
            };
        }

        public static uint Compute(byte[] data, CrcAlgorithm algo) => Finalize(Accumulate(data, ValidateAlgorithm(algo)), algo);

        // 分块之间只传递寄存器，反转及最后的异或仅在流结束时执行一次。
        internal static uint Compute(Stream input, CrcAlgorithm algo) =>
            Finalize(new StreamAccumulator(ValidateAlgorithm(algo)).Read(input), algo);

        private sealed class StreamAccumulator(CrcAlgorithm algorithm)
        {
            private readonly Register register = new(algorithm);
            private readonly byte[] buffer = new byte[32768];
            private uint crc = algorithm.InitialValue;

            internal uint Read(Stream input)
            {
                ReadChunks(input);
                return crc;
            }

            private void ReadChunks(Stream input)
            {
                while (input.Read(buffer) is > 0 and var count) Append(count);
            }

            private void Append(int count)
            {
                BackgroundWork.CheckCancellation();
                Update(buffer.AsSpan(0, count));
            }

            private void Update(ReadOnlySpan<byte> chunk)
            {
                foreach (byte value in chunk) crc = register.UpdateByte(crc, value);
            }
        }

        private static CrcAlgorithm ValidateAlgorithm(CrcAlgorithm algo)
        {
            ValidateWidth(algo.Width);
            return algo;
        }

        private static void ValidateWidth(int width)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(width, 8);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(width, 32);
        }

        private static uint Accumulate(byte[] data, CrcAlgorithm algo) =>
            data.Aggregate(algo.InitialValue, new Register(algo).UpdateByte);

        private readonly struct Register(CrcAlgorithm algo)
        {
            private readonly uint _topBit = TopBit(algo.Width);

            public uint UpdateByte(uint crc, byte value) => AdvanceByte(crc ^ AlignByte(value, algo));

            // 一个输入字节对应八个移位；高于位宽的位不会参与反馈，最后再掩码。
            private uint AdvanceByte(uint crc) => AdvanceNibble(AdvanceNibble(crc));
            private uint AdvanceNibble(uint crc) => AdvancePair(AdvancePair(crc));
            private uint AdvancePair(uint crc) => AdvanceBit(AdvanceBit(crc));
            private uint AdvanceBit(uint crc) => (crc << 1) ^ Feedback(crc);
            private uint Feedback(uint crc) => (crc & _topBit) == 0 ? 0 : algo.Polynomial;
        }

        private static uint AlignByte(byte value, CrcAlgorithm algo) =>
            Reflect(value, 8, algo.ReverseInput) << (algo.Width - 8);

        private static uint Finalize(uint crc, CrcAlgorithm algo) =>
            (Reflect(crc, algo.Width, algo.ReverseOutput) ^ algo.FinalXor) & WidthMask(algo.Width);

        private static uint TopBit(int width) => 1u << (width - 1);

        private static uint WidthMask(int width) => uint.MaxValue >> (32 - width);

        private static uint Reflect(uint value, int width, bool reverse) => reverse ? ConvertUtils.ReverseBits(value, width) : value;
    }
}
