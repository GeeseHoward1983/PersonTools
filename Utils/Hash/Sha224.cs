using System.IO;
using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace PersonalTools.Utils.Hash
{
    /// <summary>
    /// SHA-224 (FIPS 180-4) 实现。
    /// .NET 的 System.Security.Cryptography 未内置 SHA-224，这里基于 SHA-256 压缩函数 +
    /// SHA-224 专属初值实现真正的 SHA-224（并非对 SHA-256 结果的简单截断）。
    /// </summary>
    internal static class Sha224
    {
        private const int BlockSize = 64;
        private const int WordSize = sizeof(uint);
        private const int WordsInBlock = BlockSize / WordSize;
        private const int DigestWords = 7;
        private const int LengthFieldSize = sizeof(ulong);

        public static byte[] HashData(byte[] data)
        {
            ArgumentNullException.ThrowIfNull(data);
            return Hash(data);
        }

        public static byte[] HashData(Stream stream) => HashStream(stream, stackalloc uint[8]);

        // 多摘要共用此读取循环。观察者只接收原始输入（含末尾短块），不接收填充字节。
        internal static byte[] HashAndObserve(Stream stream, Action<ReadOnlySpan<byte>> observe) =>
            HashObserved(new StreamBlocks(stream) { Observe = observe }, stackalloc uint[8]);

        private static byte[] HashObserved(StreamBlocks input, Span<uint> state)
        {
            CompressObserved(input, InitializeState(state));
            return WriteDigest(state);
        }

        private static void CompressObserved(StreamBlocks input, Span<uint> state) =>
            CompressStream(input, new BlockCompressor(state, stackalloc uint[64]), stackalloc byte[4096]);

        private static byte[] HashStream(Stream stream, Span<uint> state)
        {
            CompressStreamWithState(stream, InitializeState(state));
            return WriteDigest(state);
        }

        private static void CompressStreamWithState(Stream stream, Span<uint> state) =>
            CompressStream(stream, new BlockCompressor(state, stackalloc uint[64]));

        private static void CompressStream(Stream stream, BlockCompressor blocks) =>
            CompressStream(stream, blocks, stackalloc byte[4096]);

        private static void CompressStream(Stream stream, BlockCompressor blocks, Span<byte> buffer)
        {
            CompressStream(new StreamBlocks(stream), blocks, buffer);
        }

        private static void CompressStream(StreamBlocks input, BlockCompressor blocks, Span<byte> buffer)
        {
            CompressFullBuffers(ref input, blocks, buffer);
            input.CompressFinalBuffer(blocks, buffer);
        }

        private static void CompressFullBuffers(ref StreamBlocks input, BlockCompressor blocks, Span<byte> buffer)
        {
            while (input.ReadFullBuffer(buffer)) CompressBlocks(buffer, blocks);
        }

        private struct StreamBlocks(Stream stream)
        {
            private ulong total;
            private int count;
            internal Action<ReadOnlySpan<byte>>? Observe { get; init; }

            public bool ReadFullBuffer(Span<byte> buffer)
            {
                ReadAndPublish(buffer);
                return IsFull(buffer);
            }

            private void ReadAndPublish(Span<byte> buffer)
            {
                CountBytes(ReadBuffer(buffer));
                Publish(buffer);
            }

            private readonly void Publish(ReadOnlySpan<byte> buffer) => Observe?.Invoke(buffer[..count]);

            private readonly bool IsFull(ReadOnlySpan<byte> buffer) => count == buffer.Length;

            private readonly int ReadBuffer(Span<byte> buffer) => stream.ReadAtLeast(buffer, buffer.Length, false);

            private void CountBytes(int read)
            {
                count = read;
                total += (uint)read;
            }

            public readonly void CompressFinalBuffer(BlockCompressor blocks, Span<byte> buffer) => CompressFinalBuffer(blocks, (ReadOnlySpan<byte>)buffer[..count]);

            private readonly void CompressFinalBuffer(BlockCompressor blocks, ReadOnlySpan<byte> final)
            {
                CompressFullBlocks(final, blocks);
                WriteFinalPadding(blocks, final);
            }

            private readonly void WriteFinalPadding(BlockCompressor blocks, ReadOnlySpan<byte> final) =>
                WriteFinalPadding(blocks, final, stackalloc byte[2 * BlockSize]);

            private readonly void WriteFinalPadding(BlockCompressor blocks, ReadOnlySpan<byte> final, Span<byte> tail) =>
                CompressBlocks(WriteTail(final, tail, total), blocks);
        }

        private static ReadOnlySpan<uint> InitialState =>
        [
            0xc1059ed8, 0x367cd507, 0x3070dd17, 0xf70e5939,
            0xffc00b31, 0x68581511, 0x64f98fa7, 0xbefa4fa4,
        ];

        private static byte[] Hash(ReadOnlySpan<byte> data) => Hash(data, stackalloc uint[8]);

        private static byte[] Hash(ReadOnlySpan<byte> data, Span<uint> state)
        {
            CompressMessage(data, InitializeState(state));
            return WriteDigest(state);
        }

        private static Span<uint> InitializeState(Span<uint> state)
        {
            InitialState.CopyTo(state);
            return state;
        }

        private static void CompressMessage(ReadOnlySpan<byte> data, Span<uint> state) =>
            CompressMessage(data, new BlockCompressor(state, stackalloc uint[64]));

        private static void CompressMessage(ReadOnlySpan<byte> data, BlockCompressor blocks)
        {
            CompressFullBlocks(data, blocks);
            CompressTail(data, blocks);
        }

        private static void CompressFullBlocks(ReadOnlySpan<byte> data, BlockCompressor blocks) =>
            CompressBlocks(data[..FullBlockLength(data)], blocks);

        private static int FullBlockLength(ReadOnlySpan<byte> data) => data.Length & ~(BlockSize - 1);

        [InlineArray(BlockSize)]
        private struct Block
        {
            private byte _firstByte;
        }

        private static void CompressBlocks(ReadOnlySpan<byte> data, BlockCompressor blocks) =>
            CompressBlocks(MemoryMarshal.Cast<byte, Block>(data), blocks);

        private static void CompressBlocks(ReadOnlySpan<Block> chunks, BlockCompressor blocks)
        {
            foreach (ref readonly Block chunk in chunks)
            {
                blocks.Compress(chunk);
            }
        }

        private static void CompressTail(ReadOnlySpan<byte> data, BlockCompressor blocks) =>
            CompressTail(data, blocks, stackalloc byte[2 * BlockSize]);

        private static void CompressTail(ReadOnlySpan<byte> data, BlockCompressor blocks, Span<byte> tail) =>
            CompressBlocks(WriteTail(data, tail), blocks);

        private static Span<byte> WriteTail(ReadOnlySpan<byte> data, Span<byte> tail) =>
            WriteTail(data, tail, (ulong)data.Length);

        private static Span<byte> WriteTail(ReadOnlySpan<byte> data, Span<byte> tail, ulong total) =>
            Padding.WriteBitLength(total, Padding.Write(data[FullBlockLength(data)..], tail));

        private static class Padding
        {
            // 0x80、补零、最后 8 字节为消息总位数（大端）。余量 >= 56 时需要两个尾块。
            public static Span<byte> Write(ReadOnlySpan<byte> remainder, Span<byte> tail) =>
                PadBlock(remainder, tail[..PaddedLength(remainder.Length)]);

            private static Span<byte> PadBlock(ReadOnlySpan<byte> remainder, Span<byte> tail)
            {
                CopyTail(remainder, tail);
                return tail;
            }

            private static void CopyTail(ReadOnlySpan<byte> remainder, Span<byte> tail)
            {
                remainder.CopyTo(tail);
                PadRemainder(tail[remainder.Length..]);
            }

            private static void PadRemainder(Span<byte> padding)
            {
                padding.Clear();
                padding[0] = 0x80;
            }

            private static int PaddedLength(int remainder) => remainder < BlockSize - LengthFieldSize ? BlockSize : 2 * BlockSize;

            public static Span<byte> WriteBitLength(ulong dataLength, Span<byte> tail)
            {
                WriteBitLengthField(dataLength, tail[^LengthFieldSize..]);
                return tail;
            }

            private static void WriteBitLengthField(ulong dataLength, Span<byte> field) =>
                BinaryPrimitives.WriteUInt64BigEndian(field, dataLength * 8);
        }

        private static byte[] WriteDigest(ReadOnlySpan<uint> state) => WriteDigest(state[..DigestWords], new byte[DigestWords * WordSize]);

        private static byte[] WriteDigest(ReadOnlySpan<uint> words, byte[] digest)
        {
            CopyBigEndianWords(words, MemoryMarshal.Cast<byte, uint>(digest.AsSpan()));
            return digest;
        }

        // Converting to/from the wire representation is the same operation on 32-bit words.
        private static void CopyBigEndianWords(ReadOnlySpan<uint> source, Span<uint> destination)
        {
            if (BitConverter.IsLittleEndian)
                BinaryPrimitives.ReverseEndianness(source, destination);
            else
                source.CopyTo(destination);
        }

        private readonly ref struct BlockCompressor(Span<uint> state, Span<uint> schedule)
        {
            private readonly Span<uint> _state = state;
            private readonly Span<uint> _schedule = schedule;

            public void Compress(ReadOnlySpan<byte> block) => Rounds.Compress(MessageSchedule.Expand(block, _schedule), _state);
        }

        private static class MessageSchedule
        {
            public static Span<uint> Expand(ReadOnlySpan<byte> block, Span<uint> schedule)
            {
                Load(block, schedule);
                return CompleteSchedule(schedule);
            }

            private static void Load(ReadOnlySpan<byte> block, Span<uint> schedule) =>
                CopyBigEndianWords(MemoryMarshal.Cast<byte, uint>(block), schedule);

            private static Span<uint> CompleteSchedule(Span<uint> schedule)
            {
                ExtendSchedule(schedule);
                return schedule;
            }

            private static void ExtendSchedule(Span<uint> schedule) =>
                ExtendSchedule(schedule[WordsInBlock..], new ScheduleCursor(schedule, WordsInBlock));

            private static void ExtendSchedule(Span<uint> remaining, ScheduleCursor cursor)
            {
                foreach (ref uint word in remaining)
                {
                    word = cursor.Next();
                }
            }

            private ref struct ScheduleCursor(ReadOnlySpan<uint> schedule, int index)
            {
                private readonly ReadOnlySpan<uint> _schedule = schedule;
                private int _index = index;

                public uint Next() => ScheduleWord(_schedule, _index++);
            }

            private static uint ScheduleWord(ReadOnlySpan<uint> w, int i) =>
                unchecked(w[i - 16] + SmallSigma0(w[i - 15]) + w[i - 7] + SmallSigma1(w[i - 2]));

            private static uint SmallSigma0(uint x) => BitOperations.RotateRight(x, 7) ^ BitOperations.RotateRight(x, 18) ^ (x >> 3);
            private static uint SmallSigma1(uint x) => BitOperations.RotateRight(x, 17) ^ BitOperations.RotateRight(x, 19) ^ (x >> 10);
        }

        private static class RoundConstants
        {
            // FIPS 180-4 §4.2.2 的 64 个轮常量，按原序每 16 轮一组。
            private static ReadOnlySpan<uint> Rounds0To15() =>
            [
                0x428a2f98, 0x71374491, 0xb5c0fbcf, 0xe9b5dba5, 0x3956c25b, 0x59f111f1, 0x923f82a4, 0xab1c5ed5,
                0xd807aa98, 0x12835b01, 0x243185be, 0x550c7dc3, 0x72be5d74, 0x80deb1fe, 0x9bdc06a7, 0xc19bf174,
            ];
            private static ReadOnlySpan<uint> Rounds16To31() =>
            [
                0xe49b69c1, 0xefbe4786, 0x0fc19dc6, 0x240ca1cc, 0x2de92c6f, 0x4a7484aa, 0x5cb0a9dc, 0x76f988da,
                0x983e5152, 0xa831c66d, 0xb00327c8, 0xbf597fc7, 0xc6e00bf3, 0xd5a79147, 0x06ca6351, 0x14292967,
            ];
            private static ReadOnlySpan<uint> Rounds32To47() =>
            [
                0x27b70a85, 0x2e1b2138, 0x4d2c6dfc, 0x53380d13, 0x650a7354, 0x766a0abb, 0x81c2c92e, 0x92722c85,
                0xa2bfe8a1, 0xa81a664b, 0xc24b8b70, 0xc76c51a3, 0xd192e819, 0xd6990624, 0xf40e3585, 0x106aa070,
            ];
            private static ReadOnlySpan<uint> Rounds48To63() =>
            [
                0x19a4c116, 0x1e376c08, 0x2748774c, 0x34b0bcb5, 0x391c0cb3, 0x4ed8aa4a, 0x5b9cca4f, 0x682e6ff3,
                0x748f82ee, 0x78a5636f, 0x84c87814, 0x8cc70208, 0x90befffa, 0xa4506ceb, 0xbef9a3f7, 0xc67178f2,
            ];
            public static readonly uint[] Values = [.. Rounds0To15(), .. Rounds16To31(), .. Rounds32To47(), .. Rounds48To63()];
        }

        private static class Rounds
        {
            private static uint BigSigma0(uint x) => BitOperations.RotateRight(x, 2) ^ BitOperations.RotateRight(x, 13) ^ BitOperations.RotateRight(x, 22);
            private static uint BigSigma1(uint x) => BitOperations.RotateRight(x, 6) ^ BitOperations.RotateRight(x, 11) ^ BitOperations.RotateRight(x, 25);

            public static void Compress(ReadOnlySpan<uint> schedule, Span<uint> state) =>
                CompressRounds(schedule, state, stackalloc uint[8]);

            private static void CompressRounds(ReadOnlySpan<uint> schedule, Span<uint> state, Span<uint> work)
            {
                RunRounds(schedule, CopyState(state, work));
                AddState(state, work);
            }

            private static Span<uint> CopyState(ReadOnlySpan<uint> state, Span<uint> work)
            {
                state.CopyTo(work);
                return work;
            }

            private static void RunRounds(ReadOnlySpan<uint> schedule, Span<uint> work) =>
                RunRounds(new RoundCursor(schedule, work));

            private static void RunRounds(RoundCursor cursor)
            {
                foreach (uint constant in RoundConstants.Values)
                {
                    cursor.Apply(constant);
                }
            }

            private ref struct RoundCursor(ReadOnlySpan<uint> schedule, Span<uint> work)
            {
                private readonly ReadOnlySpan<uint> _schedule = schedule;
                private int _index;

                private readonly Span<uint> _work = work;

                public void Apply(uint constant) => Round(_work, Next(constant));

                private uint Next(uint constant) => unchecked(_schedule[_index++] + constant);
            }

            private static void Round(Span<uint> work, uint roundWord) =>
                ShiftWork(work, Temp1(work, roundWord), Temp2(work));

            private static uint Temp1(ReadOnlySpan<uint> work, uint roundWord) =>
                unchecked(work[7] + BigSigma1(work[4]) + Choose(work[4], work[5], work[6]) + roundWord);

            private static uint Temp2(ReadOnlySpan<uint> work) =>
                unchecked(BigSigma0(work[0]) + Majority(work[0], work[1], work[2]));

            private static uint Choose(uint e, uint f, uint g) => (e & f) ^ (~e & g);
            private static uint Majority(uint a, uint b, uint c) => (a & b) ^ (a & c) ^ (b & c);

            // 工作寄存器按 [a, b, c, d, e, f, g, h] 排列。移位后只需重新计算 a 和 e。
            private static void ShiftWork(Span<uint> work, uint temp1, uint temp2)
            {
                ShiftRegisters(work);
                SetRoundResult(work, temp1, temp2);
            }

            private static void ShiftRegisters(Span<uint> work) => work[..7].CopyTo(work[1..]);

            private static void SetRoundResult(Span<uint> work, uint temp1, uint temp2) =>
                (work[0], work[4]) = unchecked((temp1 + temp2, work[4] + temp1));

            private static void AddState(Span<uint> state, ReadOnlySpan<uint> work) =>
                AddState(MemoryMarshal.Cast<uint, Vector256<uint>>(state), MemoryMarshal.Read<Vector256<uint>>(MemoryMarshal.AsBytes(work)));

            private static void AddState(Span<Vector256<uint>> state, Vector256<uint> work) => state[0] += work;
        }
    }
}
