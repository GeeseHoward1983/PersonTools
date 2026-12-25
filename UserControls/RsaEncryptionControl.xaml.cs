using Microsoft.Win32;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using PersonalTools.Utils;
using PersonalTools.Utils.Crypto;

namespace PersonalTools.UserControls;

#pragma warning disable CA1515 // WPF
public partial class RsaEncryptionControl : UserControl
#pragma warning restore CA1515
{
    private readonly LatestOperation drops = new();
    private readonly LatestOperation keyGeneration = new();

    public RsaEncryptionControl()
    {
        InitializeComponent();
        Setup();
    }

    private void Setup()
    {
        BindKeySizes();
        UiOperation.WatchInputs(this, InputChanged);
    }

    private void BindKeySizes() => UiOperation.SetSelection(RsaKeySizeComboBox, KeySizes(), 2);

    private void InputChanged(object sender, RoutedEventArgs e)
    {
        InvalidateWork();
    }

    private static KeySizeOption[] KeySizes() => [Legacy512, Legacy1024, Recommended, Stronger, Largest];
    private static KeySizeOption Legacy512 => new("512 (仅签名，不支持 OAEP-SHA256 加密)", 512);
    private static KeySizeOption Legacy1024 => new("1024 (不推荐)", 1024);
    private static KeySizeOption Recommended => new("2048 (推荐)", 2048);
    private static KeySizeOption Stronger => new("3072", 3072);
    private static KeySizeOption Largest => new("4096", 4096);

    private bool TextMode => RsaInputStringRadio.IsChecked == true;

    private void Grid_PreviewDragOver(object sender, DragEventArgs e) => UiOperation.PreviewFileDrag(sender, e);

    private void RsaEncrypt_Click(object sender, RoutedEventArgs e) =>
        UiOperation.WithText(RsaInput, "请输入要加密的文本", Encrypt);

    private void Encrypt(string input) => WithPublicKey(key => Encrypt(input, key));

    private void Encrypt(string input, string key) =>
        UiOperation.RunInput(() => ShowResult(EncryptText(input, key)), "RSA加密失败");

    private string EncryptText(string input, string key) => RsaCryptoService.Encrypt(input, key, TextMode);

    private void RsaDecrypt_Click(object sender, RoutedEventArgs e) =>
        UiOperation.WithText(RsaResult, "请输入要解密的文本", Decrypt);

    private void Decrypt(string input) => WithPrivateKey(key => Decrypt(input, key));

    private void Decrypt(string input, string key) =>
        UiOperation.RunInput(() => ShowInput(RsaCryptoService.DecryptBytes(input, key)), "RSA解密失败");


    private void RsaSign_Click(object sender, RoutedEventArgs e) =>
        UiOperation.WithText(RsaInput, "请输入要签名的数据", Sign);

    private void Sign(string input) => WithPrivateKey(key => Sign(input, key));

    private void Sign(string input, string key) =>
        UiOperation.RunInput(() => ShowResult(SignText(input, key)), "RSA签名失败");

    private string SignText(string input, string key) => RsaCryptoService.Sign(input, key, TextMode);

    private void RsaVerify_Click(object sender, RoutedEventArgs e) => UiOperation.WithText(RsaInput, "请输入原始数据", Verify);

    private void Verify(string input) => UiOperation.WithText(RsaResult, "请输入签名值", signature => Verify(input, signature));

    private void Verify(string input, string signature) => WithPublicKey(key => Verify(input, signature, key));

    private void Verify(string input, string signature, string key) =>
        UiOperation.RunInput(() => VerifyText(input, signature, key), "RSA验签失败");

    private void VerifyText(string input, string signature, string key) => ShowVerification(VerifySignature(input, signature, key));
    private bool VerifySignature(string input, string signature, string key) => RsaCryptoService.Verify(input, signature, key, TextMode);

    private static void ShowVerification(bool valid)
    {
        if (valid) MessageHelper.ShowInfo("验签成功！", "结果");
        else MessageHelper.ShowWarning("验签失败！", "结果");
    }

    private void WithPublicKey(Action<string> action) => UiOperation.WithText(RsaPublicKey, "请输入公钥", action);
    private void WithPrivateKey(Action<string> action) => UiOperation.WithText(RsaPrivateKey, "请输入私钥", action);
    private void ShowResult(string value) => RsaResult.Text = value;
    private void ShowInput(byte[] bytes)
    {
        if (TextMode && !ConvertUtils.RequiresHex(bytes)) RsaInput.Text = ConvertUtils.OutputString(bytes, false);
        else ShowFileHex(Convert.ToHexString(bytes));
    }

    private void RsaGenerateKeyPair_Click(object sender, RoutedEventArgs e)
    {
        if (RsaKeySizeComboBox.SelectedItem is KeySizeOption option) Generate(option);
        else MessageHelper.ShowInfo("请选择密钥长度");
    }

    private async void Generate(KeySizeOption option) =>
        await keyGeneration.RunAsync(option.Generate, ShowKeyPair, UiOperation.IsInputError, "生成密钥对时发生错误").ConfigureAwait(true);

    private void ShowKeyPair((string PublicKey, string PrivateKey) keys)
    {
        SetKeyPair(keys);
        MessageHelper.ShowInfo("密钥对生成成功！");
    }

    private void SetKeyPair((string PublicKey, string PrivateKey) keys)
    {
        SetPublicKey(keys.PublicKey);
        SetPrivateKey(keys.PrivateKey);
    }

    private void SetPublicKey(string key) => RsaPublicKey.Text = key;
    private void SetPrivateKey(string key) => RsaPrivateKey.Text = key;

    private void RsaImportPublicKey_Click(object sender, RoutedEventArgs e) => ImportKey(new(RsaPublicKey, "公钥", false));
    private void RsaImportPrivateKey_Click(object sender, RoutedEventArgs e) => ImportKey(new(RsaPrivateKey, "私钥", true));

    private void ImportKey(KeyTarget target) => UiOperation.Run(() => SelectKeyFile(target), UiOperation.IsFileError, target.ErrorContext);

    private void SelectKeyFile(KeyTarget target) => UiOperation.Use(SelectPath(target.DialogTitle), path => ReadKey(path, target));

    private static string? SelectPath(string title) => SelectedPath(CreateKeyPicker(title));
    private static string? SelectedPath(OpenFileDialog dialog) => dialog.ShowDialog() == true ? dialog.FileName : null;

    private static OpenFileDialog CreateKeyPicker(string title) => new()
    {
        Filter = "PEM文件 (*.pem)|*.pem|文本文件 (*.txt)|*.txt|所有文件 (*.*)|*.*",
        Title = title,
    };

    private async void ReadKey(string path, KeyTarget target) => await ImportAsync(path, target).ConfigureAwait(true);
    private Task ImportAsync(string path, KeyTarget target) => keyGeneration.RunFileAsync(path, ReadPem, Importer(target), target.ErrorContext);
    private Action<string> Importer(KeyTarget target) => pem => UseKey(pem, target);

    private static string ReadPem(string path) => System.Text.Encoding.UTF8.GetString(FileDropHelper.ReadDisplayBytes(path)).TrimStart('\uFEFF');

    private void UseKey(string pem, KeyTarget target)
    {
        if (target.IsValid(pem)) AcceptKey(target, pem);
        else MessageHelper.ShowError(target.InvalidMessage);
    }

    private void AcceptKey(KeyTarget target, string pem)
    {
        keyGeneration.Invalidate();
        target.ShowImported(pem);
    }

    private void RsaClear_Click(object sender, RoutedEventArgs e)
    {
        InvalidateWork();
        ClearFields();
    }

    private void InvalidateWork()
    {
        drops.Invalidate();
        keyGeneration.Invalidate();
    }

    private void ClearFields()
    {
        ClearMessage();
        SetKeyPair((string.Empty, string.Empty));
    }

    private void ClearMessage()
    {
        RsaInput.Clear();
        RsaResult.Clear();
    }

    private void RsaTab_Drop(object sender, DragEventArgs e) => UiOperation.WithDroppedFile(e, LoadFile);
    private async void LoadFile(string path) => await drops.LoadHexAsync(path, ShowFileHex).ConfigureAwait(true);
    private void ShowFileHex(string hex) => UiOperation.ShowHex(RsaInput, RsaInputHexRadio, hex);

    private sealed record KeySizeOption(string Name, int KeySize)
    {
        public (string PublicKey, string PrivateKey) Generate() => RsaCryptoService.GenerateKeyPair(KeySize);
    }

    private sealed record KeyTarget(TextBox Field, string Kind, bool PrivateKey)
    {
        public string DialogTitle => $"选择{Kind}文件";
        public string ErrorContext => $"导入{Kind}时发生错误";
        public string InvalidMessage => $"选择的文件不是有效的{Kind}文件！";
        public bool IsValid(string pem) => RsaCryptoService.IsValidPem(pem, PrivateKey);
        public void ShowImported(string pem)
        {
            Field.Text = pem;
            NotifyImported();
        }

        private void NotifyImported() => MessageHelper.ShowInfo($"{Kind}导入成功！");
    }
}
