using System.IO;
using System.Security.Cryptography;
using PersonalTools.Utils;
using PersonalTools.Utils.Hash;

namespace PersonalTools.UserControls;

internal sealed record FileHashAlgorithm(string Name, Func<byte[], byte[]> BufferHash, Func<Stream, byte[]> StreamHash)
{
    internal static FileHashAlgorithm Md5 => new("MD5", MD5.HashData, MD5.HashData);
    internal static FileHashAlgorithm Sha1 => new("SHA1", SHA1.HashData, SHA1.HashData);
    internal static FileHashAlgorithm Sha224Bits => new(FileHashBatch.Sha224Name, Sha224.HashData, Sha224.HashData);
    internal static FileHashAlgorithm Sha256 => new("SHA256", SHA256.HashData, SHA256.HashData);
    internal static FileHashAlgorithm Sha384 => new("SHA384", SHA384.HashData, SHA384.HashData);
    internal static FileHashAlgorithm Sha512 => new("SHA512", SHA512.HashData, SHA512.HashData);

    public string Compute(byte[] bytes) => ConvertUtils.ToHexString(BufferHash(bytes));

    public string Compute(Stream stream)
    {
        stream.Position = 0;
        return ComputeCurrentStream(stream);
    }

    private string ComputeCurrentStream(Stream stream) => ConvertUtils.ToHexString(StreamHash(stream));
}
