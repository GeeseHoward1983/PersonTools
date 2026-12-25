using Microsoft.Win32;
using System.IO;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using PersonalTools.Utils;

namespace PersonalTools.UserControls;

internal static class UiOperation
{
    public static void WatchInputs(UIElement view, RoutedEventHandler handler)
    {
        WatchText(view, handler);
        WatchSelection(view, handler);
    }

    private static void WatchText(UIElement view, RoutedEventHandler handler)
    {
        WatchRadio(view, handler);
        WatchEditor(view, handler);
    }

    private static void WatchEditor(UIElement view, RoutedEventHandler handler) => view.AddHandler(TextBox.TextChangedEvent, new TextChangedEventHandler(handler.Invoke));
    private static void WatchRadio(UIElement view, RoutedEventHandler handler) => view.AddHandler(RadioButton.CheckedEvent, handler);
    private static void WatchSelection(UIElement view, RoutedEventHandler handler) =>
        view.AddHandler(ComboBox.SelectionChangedEvent, new SelectionChangedEventHandler(handler.Invoke));

    public static void PreviewFileDrag(object sender, DragEventArgs e)
    {
        SetDragEffect(e);
        MarkHandled(e);
    }

    private static void SetDragEffect(DragEventArgs e) => e.Effects = GetFileDragEffect(e.Data);

    private static void MarkHandled(DragEventArgs e) => e.Handled = true;

    private static DragDropEffects GetFileDragEffect(IDataObject data) =>
        data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;

    public static void ForwardFileDrop(DragEventArgs e, Action<IReadOnlyList<string>>? action) =>
        Use(DroppedFiles(e.Data), new FileDropForwarder(e, action).Forward);

    private sealed record FileDropForwarder(DragEventArgs Event, Action<IReadOnlyList<string>>? Callback)
    {
        public void Forward(string[] files)
        {
            MarkHandled(Event);
            Notify(files);
        }

        private void Notify(string[] files) => Callback?.Invoke(files);
    }

    private static string[]? DroppedFiles(IDataObject data) =>
        data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } files ? files : null;

    public static void WithDroppedFile(DragEventArgs e, Action<string> action) =>
        Use(FileDropHelper.GetFirstDroppedFile(e), action);

    public static void Use<T>(T? value, Action<T> action) where T : class
    {
        if (value is not null) action(value);
    }

    public static void WhenText(string value, Action<string> action)
    {
        if (!string.IsNullOrEmpty(value)) action(value);
    }

    public static void WithText(TextBox input, string emptyMessage, Action<string> action) =>
        WithText(input.Text, emptyMessage, action);

    public static void WithText(string value, string emptyMessage, Action<string> action)
    {
        if (value.Length == 0) MessageHelper.ShowInfo(emptyMessage);
        else action(value);
    }

    public static void PickFile(FileDialog dialog, Action<string> selected)
    {
        if (dialog.ShowDialog() == true) selected(dialog.FileName);
    }

    public static void RunInput(Action action, string errorContext) => Run(action, IsInputError, errorContext);

    public static void Run(Action action, Func<Exception, bool> handles, string errorContext) =>
        OperationGuard.Run(action, new FailureHandler(handles, errorContext).Report);

    private sealed record FailureHandler(Func<Exception, bool> Handles, string Context)
    {
        public void Report(Exception error)
        {
            if (Handles(error)) UiOperation.Report(Context, error);
            else OperationGuard.Rethrow(error);
        }
    }

    public static bool IsInputError(Exception ex) => ex is FormatException or ArgumentException or CryptographicException;

    public static bool IsFileError(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or NotSupportedException;

    public static void Report(string context, Exception ex) => MessageHelper.ShowError($"{context}: {ex.Message}");

    public static void SetSelection(ComboBox comboBox, System.Collections.IEnumerable choices) =>
        SetSelection(comboBox, choices, 0);

    public static void SetSelection(ComboBox comboBox, System.Collections.IEnumerable choices, int defaultIndex) =>
        ApplyOptions(new ComboBoxOptions(comboBox, choices, defaultIndex));

    private static void ApplyOptions(ComboBoxOptions options) => options.Apply();

    private sealed record ComboBoxOptions(ComboBox Control, System.Collections.IEnumerable Items, int DefaultIndex)
    {
        public void Apply()
        {
            Bind();
            SelectDefault();
        }

        private void Bind() => Control.ItemsSource = Items;
        private void SelectDefault() => Control.SelectedIndex = DefaultIndex;
    }

    public static void ShowHex(TextBox input, RadioButton hexMode, string hex)
    {
        input.Text = hex;
        Check(hexMode);
    }

    private static void Check(RadioButton button) => button.IsChecked = true;

    public static Visibility VisibleWhen(bool condition) => condition ? Visibility.Visible : Visibility.Collapsed;
}
