using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using PersonalTools.Utils;
using PersonalTools.Utils.Crypto;

namespace PersonalTools.UserControls;

#pragma warning disable CA1515 // WPF
public partial class AesEncryptionControl : UserControl
#pragma warning restore CA1515
{
    private readonly LatestOperation drops = new();
    private readonly LatestOperation transforms = new();

    public AesEncryptionControl()
    {
        InitializeComponent();
        InitializeOptions();
    }

    private void InitializeOptions()
    {
        BindCipherModes();
        BindPaddingModes();
    }

    private void BindCipherModes() => UiOperation.SetSelection(AesModeComboBox, CipherModes());
    private void BindPaddingModes() => UiOperation.SetSelection(AesPaddingComboBox, PaddingModes());

#pragma warning disable CA5358 // The legacy ECB mode is explicitly labelled as not recommended.
    private static ModeOption[] CipherModes() =>
        [new("CBC (默认)", CipherMode.CBC), new("ECB (不推荐：无IV、相同明文块产生相同密文)", CipherMode.ECB), new("CFB", CipherMode.CFB)];
#pragma warning restore CA5358

    private static PaddingOption[] PaddingModes() => [DefaultPadding, ZeroPadding, IsoPadding, AnsiPadding];
    private static PaddingOption DefaultPadding => new("PKCS7 (默认)", PaddingMode.PKCS7);
    private static PaddingOption ZeroPadding => new("Zero Padding (解密不可靠去填充)", PaddingMode.Zeros);
    private static PaddingOption IsoPadding => new("ISO10126 Padding", PaddingMode.ISO10126);
    private static PaddingOption AnsiPadding => new("ANSI X923 Padding", PaddingMode.ANSIX923);

    private PaddingMode SelectedPadding => (AesPaddingComboBox.SelectedItem as PaddingOption)?.Padding ?? PaddingMode.PKCS7;
    private bool InputIsHex => AesInputStringRadio.IsChecked != true;

    private void Grid_PreviewDragOver(object sender, DragEventArgs e) => UiOperation.PreviewFileDrag(sender, e);

    private void AesEncrypt_Click(object sender, RoutedEventArgs e) => UiOperation.WithText(AesInput, "请输入要加密的文本", Encrypt);
    private void AesDecrypt_Click(object sender, RoutedEventArgs e) => UiOperation.WithText(AesResult, "请输入要解密的文本", Decrypt);

    private void Encrypt(string text) => StartTransform(text, AesCryptoService.Encrypt, ShowCiphertext, "AES加密时发生错误");
    private void Decrypt(string text) => StartTransform(text, AesCryptoService.Decrypt, ShowPlaintext, "AES解密时发生错误");

    private delegate string Transform(string text, byte[] key, byte[]? iv, CipherMode mode, PaddingMode padding, bool hex);

    private void StartTransform(string text, Transform transform, Action<string> publish, string error) =>
        UiOperation.RunInput(() => CaptureTransform(text, transform, publish, error), error);

    private void CaptureTransform(string text, Transform transform, Action<string> publish, string error) =>
        UiOperation.Use(ReadSettings(), new TransformRequest(this, text, transform, publish, error).Run);

    private sealed record TransformRequest(AesEncryptionControl View, string Text, Transform Transform, Action<string> Publish, string Error)
    {
        public void Run(EncryptionSettings settings) => View.RunTransform(CreateWork(settings), Publish, Error);
        private Func<string> CreateWork(EncryptionSettings settings) => () => settings.Apply(Transform, Text);
    }

    private async void RunTransform(Func<string> work, Action<string> publish, string error) =>
        await transforms.RunAsync(work, publish, UiOperation.IsInputError, error).ConfigureAwait(true);

    private EncryptionSettings? ReadSettings() => ReadSettings(AesModeComboBox.SelectedItem as ModeOption);

    private EncryptionSettings? ReadSettings(ModeOption? option) => option is null
        ? Missing<EncryptionSettings>("请选择加密模式") : WithKey(option.Mode, ReadKey());

    private EncryptionSettings? WithKey(CipherMode mode, byte[]? key) => key is null ? null : WithIv(mode, key, ReadIv(mode));

    private EncryptionSettings? WithIv(CipherMode mode, byte[] key, byte[]? iv) => NeedsIv(mode) && iv is null
        ? null : CreateSettings(mode, key, iv);

    private EncryptionSettings CreateSettings(CipherMode mode, byte[] key, byte[]? iv) => new(key, iv, mode, SelectedPadding, InputIsHex);

    private byte[]? ReadKey() => AesKey.Text.Length == 0 ? Missing<byte[]>("请输入密钥") : ValidateKey(KeyBytes());

    private byte[] KeyBytes() => ConvertUtils.InputBytes(AesKey.Text, AesKeyStringRadio.IsChecked != true);

    private static byte[]? ValidateKey(byte[] key) => key.Length is 16 or 24 or 32
        ? key : Missing<byte[]>("密钥长度不正确。支持16、24或32字节密钥。");

    private byte[]? ReadIv(CipherMode mode) => NeedsIv(mode) ? ReadRequiredIv() : null;

#pragma warning disable CA5358
    private static bool NeedsIv(CipherMode mode) => mode is CipherMode.CBC or CipherMode.CFB;
#pragma warning restore CA5358

    private byte[]? ReadRequiredIv() => AesIV.Text.Length == 0 ? Missing<byte[]>("当前模式需要IV向量") : ValidateIv(IvBytes());

    private byte[] IvBytes() => ConvertUtils.InputBytes(AesIV.Text, AesIVStringRadio.IsChecked != true);

    private static byte[]? ValidateIv(byte[] iv) => iv.Length == 16 ? iv : Missing<byte[]>("IV向量长度不正确。应为16字节");

    private static T? Missing<T>(string message) where T : class
    {
        MessageHelper.ShowInfo(message);
        return null;
    }

    private void ShowPlaintext(string text) => AesInput.Text = text;
    private void ShowCiphertext(string text) => AesResult.Text = text;

    private void AesClear_Click(object sender, RoutedEventArgs e)
    {
        InvalidateWork();
        ClearFields();
    }

    private void InvalidateWork()
    {
        drops.Invalidate();
        transforms.Invalidate();
    }

    private void ClearFields()
    {
        ClearMessage();
        ClearSecrets();
    }

    private void ClearMessage()
    {
        AesInput.Clear();
        AesResult.Clear();
    }

    private void ClearSecrets()
    {
        AesKey.Clear();
        AesIV.Clear();
    }

    private void AesTab_Drop(object sender, DragEventArgs e) => UiOperation.WithDroppedFile(e, LoadFile);
    private async void LoadFile(string path) => await drops.LoadHexAsync(path, ShowFileHex).ConfigureAwait(true);
    private void ShowFileHex(string hex) => UiOperation.ShowHex(AesInput, AesInputHexRadio, hex);

    private sealed record ModeOption(string Name, CipherMode Mode);
    private sealed record PaddingOption(string Name, PaddingMode Padding);

    private sealed record EncryptionSettings(byte[] Key, byte[]? Iv, CipherMode Mode, PaddingMode Padding, bool Hex)
    {
        public string Apply(Transform transform, string text) => transform(text, Key, Iv, Mode, Padding, Hex);
    }
}
