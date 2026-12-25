using System.Security.Cryptography;

namespace PersonalTools.Utils.Crypto
{
    /// <summary>
    /// AES 加解密；每次操作独占加密实例。hexMode 决定明文侧的表示方式，密文始终为十六进制。
    /// </summary>
    internal static class AesCryptoService
    {
        private const int BlockSizeBytes = 16;

        public static string Encrypt(string input, byte[] key, byte[]? iv, CipherMode mode, PaddingMode padding, bool hexMode) =>
            Encrypt(ConvertUtils.InputBytes(input, hexMode), new Settings(key, iv, mode, padding));

        public static string Decrypt(string input, byte[] key, byte[]? iv, CipherMode mode, PaddingMode padding, bool hexMode) =>
            ConvertUtils.OutputString(DecryptBytes(input, key, iv, mode, padding), hexMode);

        internal static byte[] DecryptBytes(string input, byte[] key, byte[]? iv, CipherMode mode, PaddingMode padding) =>
            Transform(DecodeCiphertext(input, padding), new Settings(key, iv, mode, padding), false);

        private static string Encrypt(byte[] input, Settings settings) =>
            ConvertUtils.ToHexString(Transform(input, settings, true));

        private static byte[] DecodeCiphertext(string input, PaddingMode padding) =>
            CanHaveEmptyCiphertext(input, padding) ? [] : ConvertUtils.HexStringToByteArray(input);

        private static bool CanHaveEmptyCiphertext(string input, PaddingMode padding) =>
            input is "" && padding is PaddingMode.None or PaddingMode.Zeros;

        private static byte[] Transform(byte[] input, Settings settings, bool encrypt) =>
            Transform(new TransformRequest(input, settings, encrypt));

        private static byte[] Transform(TransformRequest request)
        {
            using Aes aes = Aes.Create();
            return request.Apply(aes);
        }

        private readonly struct TransformRequest(byte[] input, Settings settings, bool encrypt)
        {
            public byte[] Apply(Aes aes) => TransformByMode(SetKey(aes, settings.Key), input, settings, encrypt);
        }

        private static Aes SetKey(Aes aes, byte[] key)
        {
            aes.Key = key;
            return aes;
        }

#pragma warning disable CA5358, CA5401 // 兼容工具允许显式选择 ECB；CBC/CFB 的 IV 由调用方提供。
        private static byte[] TransformByMode(Aes aes, byte[] input, Settings settings, bool encrypt) => settings.Mode switch
        {
            CipherMode.CBC => Cbc(aes, input, settings, encrypt),
            CipherMode.CFB => Cfb(aes, input, settings, encrypt),
            CipherMode.ECB => Ecb(aes, input, settings.Padding, encrypt),
            _ => throw UnsupportedMode(),
        };

        private static ArgumentException UnsupportedMode() => new("AES 仅支持 CBC、CFB 和 ECB 模式", "mode");

        private static byte[] Cbc(Aes aes, byte[] input, Settings settings, bool encrypt) =>
            Cbc(aes, input, RequireIV(settings.IV), settings.Padding, encrypt);

        private static byte[] Cbc(Aes aes, byte[] input, byte[] iv, PaddingMode padding, bool encrypt) =>
            encrypt ? aes.EncryptCbc(input, iv, padding) : aes.DecryptCbc(input, iv, padding);

        // .NET 默认为 CFB8，本工具显式使用 CFB128 以便和外部密文互通。
        private static byte[] Cfb(Aes aes, byte[] input, Settings settings, bool encrypt) =>
            Cfb(aes, input, RequireIV(settings.IV), settings.Padding, encrypt);

        private static byte[] Cfb(Aes aes, byte[] input, byte[] iv, PaddingMode padding, bool encrypt) =>
            encrypt ? aes.EncryptCfb(input, iv, padding, 128) : aes.DecryptCfb(input, iv, padding, 128);

        private static byte[] Ecb(Aes aes, byte[] input, PaddingMode padding, bool encrypt) =>
            encrypt ? aes.EncryptEcb(input, padding) : aes.DecryptEcb(input, padding);
#pragma warning restore CA5358, CA5401

        private static byte[] RequireIV(byte[]? iv) => iv is { Length: BlockSizeBytes }
            ? iv
            : throw new ArgumentException("CBC/CFB 模式必须提供 16 字节的 IV", nameof(iv));

        private readonly record struct Settings(byte[] Key, byte[]? IV, CipherMode Mode, PaddingMode Padding);
    }
}
