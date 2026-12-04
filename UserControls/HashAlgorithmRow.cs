using System.ComponentModel;

namespace PersonalTools.UserControls;

internal sealed class HashAlgorithmRow(FileHashAlgorithm algorithm) : INotifyPropertyChanged
{
    private string inputText = string.Empty;
    private string result = "等待计算...";

    public FileHashAlgorithm Algorithm { get; } = algorithm;
    public string Name => Algorithm.Name;
    public string Header => $"{Name}计算";
    public string InputPrompt => $"输入要计算{Name}的值：";
    public string CalcButtonText => $"计算{Name}";
    public string ResultPrompt => $"{Name}结果：";

    public string InputText
    {
        get => inputText;
        set => Set(ref inputText, value, nameof(InputText));
    }

    public bool IsHexMode { get; set; }

    public string Result
    {
        get => result;
        set => Set(ref result, value, nameof(Result));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public void Clear()
    {
        InputText = string.Empty;
        Result = "等待计算...";
    }

    private void Set(ref string current, string value, string propertyName)
    {
        if (!Equals(current, value)) Update(ref current, value, propertyName);
    }

    private void Update(ref string current, string value, string? propertyName)
    {
        current = value;
        Notify(new PropertyChangedEventArgs(propertyName));
    }

    private void Notify(PropertyChangedEventArgs change) => PropertyChanged?.Invoke(this, change);
}
