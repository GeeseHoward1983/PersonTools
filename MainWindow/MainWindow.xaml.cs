using System.ComponentModel;
using PersonalTools.UserControls;
using System.Windows;

namespace PersonalTools
{
    #pragma warning disable CA1515 // 符合WPF框架要求，需要保持public访问修饰符
    public partial class MainWindow : Window
    {
        #pragma warning restore CA1515
        public MainWindow()
        {
            InitializeComponent();
            ConfigureAnalyzers();
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            base.OnClosing(e);
            if (e is not null) CheckEditor(e);
        }

        private void CheckEditor(CancelEventArgs args)
        {
            if (!args.Cancel) args.Cancel = !MarkdownEditor.ConfirmLeaveDocument();
        }

        private void ConfigureAnalyzers()
        {
            ConfigurePeHost();
            ConfigureElfHost();
        }

        private void ConfigurePeHost() => PEHost.AnalyzerFactory = CreatePeAnalyzer;
        private void ConfigureElfHost() => ELFHost.AnalyzerFactory = CreateElfAnalyzer;

        private static PEAnalyzerControl CreatePeAnalyzer() => new();
        private static ELFAnalyzerControl CreateElfAnalyzer() => new();
    }
}
