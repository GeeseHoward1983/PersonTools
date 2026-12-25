using System.Security.Cryptography;

namespace PersonalTools.Utils.Crypto
{
    /// <summary>
    /// RSA 加解密/签名核心。加解密使用 OAEP-SHA256，签名/验签使用 PKCS#1 + SHA256。
    /// isString=true 时明文按 UTF-8，否则按十六进制。
    /// </summary>
    internal static class RsaCryptoService
    {
        public static string Encrypt(string input, string publicKey, bool isString) =>
            Run(publicKey, new Request(input, isString), Encrypt, "导入公钥或加密失败，请检查公钥格式与输入数据。");

        public static string Decrypt(string input, string privateKey, bool isString) =>
            ConvertUtils.OutputString(DecryptBytes(input, privateKey), !isString);

        internal static byte[] DecryptBytes(string input, string privateKey) =>
            Run(privateKey, new Request(input, false), Decrypt, "导入私钥或解密失败，请检查私钥格式与密文。");

        public static string Sign(string input, string privateKey, bool isString) =>
            Run(privateKey, new Request(input, isString), Sign, "导入私钥或签名失败，请检查私钥格式与输入数据。");

        public static bool Verify(string input, string signature, string publicKey, bool isString) =>
            Run(publicKey, new Request(input, isString, signature), Verify, "导入公钥或解析输入/签名失败，请检查公钥格式与输入数据。");

        private static string Encrypt(RSA rsa, Request input) => ConvertUtils.ToHexString(Encrypt(rsa, input.ReadBytes()));

        private static byte[] Encrypt(RSA rsa, byte[] input) =>
            rsa.Encrypt(CheckedPlaintext(rsa, input), RSAEncryptionPadding.OaepSHA256);

        private static byte[] CheckedPlaintext(RSA rsa, byte[] input)
        {
            CheckPlaintext(input.Length, OaepCapacity(rsa));
            return input;
        }

        private static int OaepCapacity(RSA rsa) => rsa.GetMaxOutputSize() - 2 * SHA256.HashSizeInBytes - 2;

        private static void CheckPlaintext(int length, int capacity)
        {
            if (length > capacity) throw new PlaintextLengthException(LengthMessage(length, capacity));
        }

        private static string LengthMessage(int length, int capacity) => capacity < 1
            ? "此密钥过短，不能使用 OAEP-SHA256 加密。"
            : $"当前 RSA 密钥使用 OAEP-SHA256 最多加密 {capacity} 字节，实际为 {length} 字节。";

        private sealed class PlaintextLengthException : CryptographicException
        {
            public PlaintextLengthException() { }
            public PlaintextLengthException(string message) : base(message) { }
            public PlaintextLengthException(string message, Exception innerException) : base(message, innerException) { }
        }

        private static byte[] Decrypt(RSA rsa, Request input) =>
            Decrypt(rsa, ConvertUtils.HexStringToByteArray(input.Text));

        private static byte[] Decrypt(RSA rsa, byte[] input) => rsa.Decrypt(input, RSAEncryptionPadding.OaepSHA256);

        private static string Sign(RSA rsa, Request input) => ConvertUtils.ToHexString(Sign(rsa, input.ReadBytes()));

        private static byte[] Sign(RSA rsa, byte[] input) => rsa.SignData(input, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

        private static bool Verify(RSA rsa, Request input) => Verify(rsa, input.ReadBytes(), input.ReadSignature());

        private static bool Verify(RSA rsa, byte[] input, byte[] signature) =>
            rsa.VerifyData(input, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

        private static T Run<T>(string pem, Request input, Func<RSA, Request, T> operation, string error) =>
            Run(new KeyOperation<T>(pem, input, operation), error);

        private static T Run<T>(KeyOperation<T> operation, string error) =>
            new Attempt<T>(operation.Invoke).Execute().GetResult(error);

        private sealed class Attempt<T>(Func<T> operation)
        {
            private T _result = default!;
            private Exception? _error;
            public bool Succeeded => _error is null;

            public Attempt<T> Execute()
            {
                TryInvoke();
                return this;
            }

            private void TryInvoke()
            {
                try
                {
                    InvokeCore();
                }
                catch (Exception ex) when (CaptureInputError(ex))
                {
                    // 只记录预期的输入错误；其他异常按原堆栈传播。
                }
            }

            private void InvokeCore() => _result = operation();

            private bool CaptureInputError(Exception error) => error is not PlaintextLengthException && IsInputError(error) && Remember(error);

            private bool Remember(Exception error)
            {
                _error = error;
                return true;
            }

            public T GetResult(string error) => _error is null ? _result : throw ReportFailure(error, _error);
        }

        private static CryptographicException ReportFailure(string error, Exception cause)
        {
            AppLogger.Log($"{error} {cause}");
            return new CryptographicException(error, cause);
        }

        private readonly struct KeyOperation<T>(string pem, Request input, Func<RSA, Request, T> operation)
        {
            public T Invoke()
            {
                using RSA rsa = RSA.Create();
                return WithImportedKey(rsa);
            }

            private T WithImportedKey(RSA rsa) => operation(Import(rsa, pem), input);
        }

        private static RSA Import(RSA rsa, string pem)
        {
            rsa.ImportFromPem(pem);
            return rsa;
        }

        private static bool IsInputError(Exception ex) => ex is CryptographicException or ArgumentException or FormatException;

        public static bool CheckKeySize(int keySize) => IsLegalKeySize(keySize)
            ? true
            : throw new ArgumentOutOfRangeException(nameof(keySize), keySize, "当前 RSA 提供程序不支持该密钥长度");

        private static bool IsLegalKeySize(int keySize)
        {
            using RSA rsa = RSA.Create();
            return MatchesKeySize(rsa, keySize);
        }

        private static bool MatchesKeySize(RSA rsa, int keySize) => MatchesKeySize(rsa.LegalKeySizes, keySize);

        private static bool MatchesKeySize(KeySizes[] ranges, int keySize) =>
            ranges.Any(range => IsWithinKeySizeRange(range, keySize));

        private static bool IsWithinKeySizeRange(KeySizes range, int keySize) =>
            keySize >= range.MinSize && keySize <= range.MaxSize && IsKeySizeAligned(range, keySize);

        private static bool IsKeySizeAligned(KeySizes range, int keySize) =>
            range.SkipSize == 0 || (keySize - range.MinSize) % range.SkipSize == 0;

        /// <summary>生成指定长度的 RSA 密钥对，返回 (公钥 PEM, 私钥 PEM)。</summary>
        public static (string PublicKey, string PrivateKey) GenerateKeyPair(int keySize)
        {
            CheckKeySize(keySize);
            return ExportKeyPair(keySize);
        }

        private static (string PublicKey, string PrivateKey) ExportKeyPair(int keySize)
        {
            using RSA rsa = RSA.Create(keySize);
            return ExportKeyPair(rsa);
        }

        private static (string PublicKey, string PrivateKey) ExportKeyPair(RSA rsa) =>
            (rsa.ExportRSAPublicKeyPem(), rsa.ExportRSAPrivateKeyPem());

        /// <summary>校验 PEM 是否能作为有效的 RSA 密钥导入。</summary>
        public static bool IsValidPem(string pem) => ValidatePem(new KeyOperation<bool>(pem, default, static (_, _) => true));

        /// <summary>校验导入对话框期望的 PEM 类型；公钥框不接受私钥。</summary>
        public static bool IsValidPem(string pem, bool privateKey) =>
            PemEncoding.TryFind(pem, out PemFields fields) && IsValidPem(pem, fields, privateKey);

        private static bool IsValidPem(string pem, PemFields fields, bool privateKey) =>
            MatchesPemKind(pem.AsSpan()[fields.Label], privateKey) && IsValidPem(pem);

        private static bool MatchesPemKind(ReadOnlySpan<char> label, bool privateKey) =>
            privateKey ? IsPrivateLabel(label) : IsPublicLabel(label);

        private static bool IsPrivateLabel(ReadOnlySpan<char> label) => label is "PRIVATE KEY" or "RSA PRIVATE KEY";
        private static bool IsPublicLabel(ReadOnlySpan<char> label) => label is "PUBLIC KEY" or "RSA PUBLIC KEY";

        private static bool ValidatePem(KeyOperation<bool> operation) => new Attempt<bool>(operation.Invoke).Execute().Succeeded;

        private readonly record struct Request(string Text, bool IsString, string? Signature)
        {
            public Request(string text, bool isString) : this(text, isString, null) { }

            public byte[] ReadBytes() => ConvertUtils.InputBytes(Text, !IsString);
            public byte[] ReadSignature() => ConvertUtils.HexStringToByteArray(Signature!);
        }
    }
}
