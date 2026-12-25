using System.Security.Cryptography;

namespace PersonalTools.Utils.Crypto;

// Hex envelope: authenticated format version | random 96-bit nonce | ciphertext | 128-bit tag.
internal static class AuthenticatedAes
{
    private const byte Version = 1;
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const int HeaderSize = 1 + NonceSize;
    private const int Overhead = HeaderSize + TagSize;

    internal static string Encrypt(byte[] plaintext, byte[] key) => Seal(plaintext, key, CreateEnvelope(plaintext.Length));

    private static byte[] CreateEnvelope(int size)
    {
        return Initialize(new byte[checked(size + Overhead)]);
    }

    private static byte[] Initialize(byte[] frame)
    {
        frame[0] = Version;
        return Randomize(frame);
    }

    private static byte[] Randomize(byte[] frame)
    {
        RandomNumberGenerator.Fill(Nonce(frame));
        return frame;
    }

    private static string Seal(byte[] plaintext, byte[] key, byte[] frame)
    {
        using (AesGcm aes = new(key, TagSize)) return EncryptFrame(aes, plaintext, frame);
    }

    private static string EncryptFrame(AesGcm aes, byte[] plaintext, byte[] frame)
    {
        EncryptPayload(aes, plaintext, frame);
        return Convert.ToHexString(frame);
    }

    private static void EncryptPayload(AesGcm aes, byte[] plaintext, byte[] frame) =>
        aes.Encrypt(Nonce(frame), plaintext, Payload(frame), Tag(frame), VersionBytes(frame));

    internal static byte[] Decrypt(string input, byte[] key) => Open(ConvertUtils.HexStringToByteArray(input), key);

    private static byte[] Open(byte[] frame, byte[] key) => IsSupported(frame)
        ? Authenticate(frame, key, new byte[frame.Length - Overhead])
        : throw new CryptographicException("GCM 数据不完整或版本不支持。");

    private static bool IsSupported(byte[] frame) => frame.Length >= Overhead && frame[0] == Version;

    private static byte[] Authenticate(byte[] frame, byte[] key, byte[] plaintext)
    {
        using (AesGcm aes = new(key, TagSize)) return ReadFrame(aes, frame, plaintext);
    }

    private static void DecryptPayload(AesGcm aes, byte[] frame, byte[] plaintext) =>
        aes.Decrypt(Nonce(frame), Payload(frame), Tag(frame), plaintext, VersionBytes(frame));

    private static byte[] ReadFrame(AesGcm aes, byte[] frame, byte[] plaintext)
    {
        DecryptPayload(aes, frame, plaintext);
        return plaintext;
    }

    private static Span<byte> Nonce(byte[] frame) => frame.AsSpan(1, NonceSize);
    private static Span<byte> Payload(byte[] frame) => frame.AsSpan(HeaderSize, frame.Length - Overhead);
    private static Span<byte> Tag(byte[] frame) => frame.AsSpan(^TagSize);
    private static ReadOnlySpan<byte> VersionBytes(byte[] frame) => frame.AsSpan(0, 1);
}
