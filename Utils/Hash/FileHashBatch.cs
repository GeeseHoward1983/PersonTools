using System.IO;
using System.Security.Cryptography;

namespace PersonalTools.Utils.Hash;

// 由 SHA224 驱动分块读取；平台算法逐块追加，不重绕流或复制文件。
internal sealed class FileHashBatch(Stream stream, string[] names) : IDisposable
{
    internal const string Sha224Name = "SHA224";
    private readonly Dictionary<string, IncrementalHash> platform = new(StringComparer.Ordinal);

    internal static string[] Compute(Stream stream, string[] names) => ReadAndDispose(new FileHashBatch(stream, names));

    private static string[] ReadAndDispose(FileHashBatch batch)
    {
        using (batch) return batch.Read();
    }

    private string[] Read()
    {
        Initialize();
        return Finish(ReadBlocks());
    }

    private byte[] ReadBlocks()
    {
        SeekToStart();
        return Sha224.HashAndObserve(stream, Append);
    }

    private void SeekToStart()
    {
        if (stream.CanSeek && stream.Position != 0) stream.Position = 0;
    }

    private void Initialize()
    {
        foreach (string name in names) AddPlatformHash(name);
    }

    private void AddPlatformHash(string name)
    {
        if (name != Sha224Name) platform.Add(name, IncrementalHash.CreateHash(new HashAlgorithmName(name)));
    }

    private void Append(ReadOnlySpan<byte> bytes)
    {
        BackgroundWork.CheckCancellation();
        foreach (var hash in platform.Values) hash.AppendData(bytes);
    }

    private string[] Finish(byte[] sha224) => Array.ConvertAll(names, name => Digest(name, sha224));

    private string Digest(string name, byte[] sha224) =>
        Convert.ToHexString(name == Sha224Name ? sha224 : platform[name].GetHashAndReset());

    public void Dispose()
    {
        foreach (var hash in platform.Values) hash.Dispose();
    }
}
