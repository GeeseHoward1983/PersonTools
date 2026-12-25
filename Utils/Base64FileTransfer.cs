using System.Buffers;
using System.Buffers.Text;
using System.IO;

namespace PersonalTools.Utils;

// Complete groups only. FromBase64Transform may discard an incomplete trailing quantum.
internal sealed class Base64FileTransfer(Stream input, Stream output, IProgress<int>? progress)
{
    private const int EncodedSize = 64 * 1024;
    private const int DecodedSize = EncodedSize / 4 * 3;
    private readonly byte[] buffer = new byte[DecodedSize];
    private int lastPercent;

    public void Run(bool encode)
    {
        ConvertBlocks(encode);
        BackgroundWork.CheckCancellation();
    }

    private void ConvertBlocks(bool encode)
    {
        if (encode) Transfer(new Encoder(output).Write);
        else Decode(new Decoder(output));
    }

    private void Decode(Decoder decoder)
    {
        Transfer(decoder.Write);
        decoder.Flush();
    }

    private void Transfer(Action<ReadOnlySpan<byte>> write)
    {
        while (Read() is > 0 and var count) Process(write, count);
    }

    private int Read()
    {
        BackgroundWork.CheckCancellation();
        return ReadBlock();
    }

    // A short stream read must not introduce padding in the middle of an encoded file.
    private int ReadBlock() => input.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);

    private void Process(Action<ReadOnlySpan<byte>> write, int count)
    {
        write(Block(count));
        Report(Percent());
    }

    private ReadOnlySpan<byte> Block(int count) => buffer.AsSpan(0, count);
    private int Percent() => (int)(100.0 * input.Position / input.Length);
    private void Report(int percent)
    {
        if (percent > lastPercent) Update(percent);
    }

    private void Update(int percent)
    {
        lastPercent = percent;
        progress?.Report(percent);
    }

    private sealed class Encoder(Stream target)
    {
        private readonly byte[] encoded = new byte[EncodedSize];
        internal void Write(ReadOnlySpan<byte> data) => target.Write(encoded, 0, Encode(data));
        private int Encode(ReadOnlySpan<byte> data) => Length(Base64.EncodeToUtf8(data, encoded, out _, out int written), written);
    }

    private sealed class Decoder(Stream target)
    {
        private readonly byte[] symbols = new byte[EncodedSize];
        private readonly byte[] decoded = new byte[DecodedSize];
        private int used;

        internal void Write(ReadOnlySpan<byte> data)
        {
            foreach (byte value in data) Accept(value);
        }

        private void Accept(byte value)
        {
            if (value is not (9 or 10 or 13 or 32)) Store(value);
        }

        private void Store(byte value)
        {
            EnsureSpace();
            symbols[used++] = value;
        }

        private void EnsureSpace()
        {
            if (used == EncodedSize) NextBlock();
        }

        private void NextBlock()
        {
            RequireUnpaddedBlock();
            Flush();
        }

        // Padding is only valid on the very last block, including across read boundaries.
        private void RequireUnpaddedBlock()
        {
            if (symbols[^1] == '=') throw InvalidData();
        }

        internal void Flush()
        {
            WriteBlock();
            used = 0;
        }

        private ReadOnlySpan<byte> Pending => symbols.AsSpan(0, used);
        private void WriteBlock() => target.Write(decoded, 0, Decode());
        private int Decode() => Length(Base64.DecodeFromUtf8(Pending, decoded, out _, out int written), written);
    }

    private static int Length(OperationStatus status, int written) => status == OperationStatus.Done ? written : throw InvalidData();
    private static FormatException InvalidData() => new("Base64 文件格式错误或末尾不完整。未替换目标文件。");
}
