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
        Setup();
    }

    private void Setup()
    {
        InitializeOptions();
        UiOperation.WatchInputs(this, InputChanged);
    }

    private void InputChanged(object sender, RoutedEventArgs e)
    {
        InvalidateWork();
        UpdateMode();
    }

    private void UpdateMode()
    {
        SetPaddingEnabled(CurrentMode.HasValue);
        SetIvEnabled(NeedsIv(CurrentMode));
    }

    private CipherMode? CurrentMode => (AesModeComboBox.SelectedItem as ModeOption)?.Mode;
    private void SetPaddingEnabled(bool enabled) => AesPaddingComboBox.IsEnabled = enabled;
    private void SetIvEnabled(bool enabled)
    {
        AesIV.IsEnabled = enabled;
        SetIvModes(enabled);
    }

    private void SetIvModes(bool enabled) => AesIVStringRadio.IsEnabled = AesIVHexRadio.IsEnabled = enabled;

    private void InitializeOptions()
    {
        BindCipherModes();
        ConfigurePadding();
    }

    private void ConfigurePadding()
    {
        BindPaddingModes();
        UpdateMode();
    }

    private void BindCipherModes() => UiOperation.SetSelection(AesModeComboBox, CipherModes());
    private void BindPaddingModes() => UiOperation.SetSelection(AesPaddingComboBox, PaddingModes());

#pragma warning disable CA5358 // The legacy ECB mode is explicitly labelled as not recommended.
    private static ModeOption[] CipherModes() =>
        [new("GCM v1（默认，认证）", null), new("CBC（无认证）", CipherMode.CBC),
         new("ECB（无认证，不推荐）", CipherMode.ECB), new("CFB128（无认证）", CipherMode.CFB)];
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

    private void Encrypt(string text) => StartTransform(text, true);
    private void Decrypt(string text) => StartTransform(text, false);

    private void StartTransform(string text, bool encrypt) =>
        UiOperation.RunInput(() => CaptureTransform(text, encrypt), "AES 参数错误");

    private void CaptureTransform(string text, bool encrypt) =>
        UiOperation.Use(ReadSettings(), settings => Transform(settings, text, encrypt));

    private void Transform(EncryptionSettings settings, string text, bool encrypt) => RunTransform(new TransformRequest(settings, text, encrypt));

    private async void RunTransform(TransformRequest request) => await StartAsync(request).ConfigureAwait(true);

    private Task StartAsync(TransformRequest request)
    {
        drops.Invalidate();
        return ExecuteAsync(request);
    }

    private Task ExecuteAsync(TransformRequest request) => transforms.RunAsync(request.Apply, Publish, UiOperation.IsInputError, "AES 转换失败");

    private void SelectHex()
    {
        AesInputHexRadio.IsChecked = true;
    }

    private void Publish(TransformResult result)
    {
        if (result.Ciphertext) AesResult.Text = result.Text;
        else ShowPlaintext(result);
    }

    private void ShowPlaintext(TransformResult result)
    {
        SetInput(result.Text);
        SelectPlaintextMode(result.Hex);
    }

    private void SetInput(string text) => AesInput.Text = text;
    private void SelectPlaintextMode(bool hex)
    {
        if (hex) SelectHex();
    }

    private EncryptionSettings? ReadSettings() => ReadSettings(AesModeComboBox.SelectedItem as ModeOption);

    private EncryptionSettings? ReadSettings(ModeOption? option) => option is null
        ? Missing<EncryptionSettings>("请选择加密模式") : WithKey(option.Mode, ReadKey());

    private EncryptionSettings? WithKey(CipherMode? mode, byte[]? key) => key is null ? null : WithIv(mode, key, ReadIv(mode));

    private EncryptionSettings? WithIv(CipherMode? mode, byte[] key, byte[]? iv) => NeedsIv(mode) && iv is null
        ? null : CreateSettings(mode, key, iv);

    private EncryptionSettings CreateSettings(CipherMode? mode, byte[] key, byte[]? iv) => new(key, iv, mode, SelectedPadding, InputIsHex);

    private byte[]? ReadKey() => AesKey.Text.Length == 0 ? Missing<byte[]>("请输入密钥") : ValidateKey(KeyBytes());

    private byte[] KeyBytes() => ConvertUtils.InputBytes(AesKey.Text, AesKeyStringRadio.IsChecked != true);

    private static byte[]? ValidateKey(byte[] key) => key.Length is 16 or 24 or 32
        ? key : Missing<byte[]>($"密钥应为 16、24 或 32 字节，实际为 {key.Length} 字节。");

    private byte[]? ReadIv(CipherMode? mode) => NeedsIv(mode) ? ReadRequiredIv() : null;

#pragma warning disable CA5358
    private static bool NeedsIv(CipherMode? mode) => mode is CipherMode.CBC or CipherMode.CFB;
#pragma warning restore CA5358

    private byte[]? ReadRequiredIv() => AesIV.Text.Length == 0 ? Missing<byte[]>("当前模式需要IV向量") : ValidateIv(IvBytes());

    private byte[] IvBytes() => ConvertUtils.InputBytes(AesIV.Text, AesIVStringRadio.IsChecked != true);

    private static byte[]? ValidateIv(byte[] iv) => iv.Length == 16 ? iv : Missing<byte[]>($"IV 应为 16 字节，实际为 {iv.Length} 字节。");

    private static T? Missing<T>(string message) where T : class
    {
        MessageHelper.ShowInfo(message);
        return null;
    }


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
    private async void LoadFile(string path) => await LoadAsync(path).ConfigureAwait(true);
    private Task LoadAsync(string path)
    {
        transforms.Invalidate();
        return ReadHexAsync(path);
    }
    private Task ReadHexAsync(string path) => drops.LoadHexAsync(path, ShowFileHex);
    private void ShowFileHex(string hex) => UiOperation.ShowHex(AesInput, AesInputHexRadio, hex);

    private sealed record ModeOption(string Name, CipherMode? Mode);
    private sealed record PaddingOption(string Name, PaddingMode Padding);

    private sealed record EncryptionSettings(byte[] Key, byte[]? Iv, CipherMode? Mode, PaddingMode Padding, bool Hex)
    {
        public string Encrypt(string text) => Mode is { } mode
            ? AesCryptoService.Encrypt(text, Key, Iv, mode, Padding, Hex)
            : AuthenticatedAes.Encrypt(ConvertUtils.InputBytes(text, Hex), Key);

        public byte[] Decrypt(string text) => Mode is { } mode
            ? AesCryptoService.DecryptBytes(text, Key, Iv, mode, Padding)
            : AuthenticatedAes.Decrypt(text, Key);
    }

    private sealed record TransformResult(string Text, bool Ciphertext, bool Hex);

    private sealed record TransformRequest(EncryptionSettings Settings, string Text, bool Encrypt)
    {
        public TransformResult Apply() => Encrypt ? new(Settings.Encrypt(Text), true, true) : Plaintext(Settings.Decrypt(Text));
        private TransformResult Plaintext(byte[] bytes) => Display(bytes, Settings.Hex || ConvertUtils.RequiresHex(bytes));
        private static TransformResult Display(byte[] bytes, bool hex) => new(ConvertUtils.OutputString(bytes, hex), false, hex);
    }
}
