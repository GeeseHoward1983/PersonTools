using PersonalTools.ELFAnalyzer.Models;
using System.Collections.Generic;
using System.Windows.Controls;

namespace PersonalTools.UserControls
{
#pragma warning disable CA1515 // 符合WPF框架要求，需要保持public访问修饰符
    public partial class ELFGotControl : UserControl
    {
#pragma warning restore CA1515
        public ELFGotControl()
        {
            InitializeComponent();
        }

        internal void SetGotData(List<ELFGotInfo> gotTable)
        {
            ELFGotDataGrid.ItemsSource = gotTable;
        }

        public string TableTitle
        {
            get => (string)GotGroupBox.Header;
            set => GotGroupBox.Header = value;
        }
    }
}
