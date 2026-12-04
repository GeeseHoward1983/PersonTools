using PersonalTools.ConstString;
using System.Windows.Controls;

namespace PersonalTools.UserControls
{
    /// <summary>
    /// ErrorCodeQueryControl.xaml 的交互逻辑
    /// </summary>
    #pragma warning disable CA1515 // 符合WPF框架要求，需要保持public访问修饰符
    public partial class ErrorCodeQueryControl : UserControl
    {
        #pragma warning restore CA1515
        public ErrorCodeQueryControl()
        {
            InitializeComponent();

            // 初始化各个ErrorCodeQueryItem的错误码字典
            InitializeErrorCodeItems();
        }

        private void InitializeErrorCodeItems()
        {
            ConfigureSystemCodes();
            ConfigureApplicationCodes();
        }

        private void ConfigureSystemCodes()
        {
            ConfigureErrno();
            ConfigureWindowsSystemErrors();
        }

        private void ConfigureErrno()
        {
            WindowsErrnoQueryItem.ErrorCodeMap = WindowsStandardErrno.WindowsStandardErrnoMap;
            ConfigureUnixErrno();
        }

        private void ConfigureUnixErrno()
        {
            LinuxErrnoQueryItem.ErrorCodeMap = LinuxErrno.LinuxErrnoMap;
            ConfigureMacErrno();
        }

        private void ConfigureMacErrno() => MacErrnoQueryItem.ErrorCodeMap = MacErrno.MacErrnoMap;

        private void ConfigureWindowsSystemErrors()
        {
            WindowsSystemErrorQueryItem.ErrorCodeMap = WindowsSystemErrors.WindowsSystemErrorsMap;
            ConfigureWindowsAliases();
        }

        private void ConfigureWindowsAliases() => WindowsSystemErrorQueryItem.NormalizeNumericCode = WindowsSystemErrors.NormalizeSystemCode;

        private void ConfigureApplicationCodes()
        {
            HttpStatusCodeQueryItem.ErrorCodeMap = HttpStatus.HttpStatusMap;
            ConfigureDatabases();
        }

        private void ConfigureDatabases()
        {
            ConfigureCommonDatabases();
            ConfigureOracle();
        }

        private void ConfigureCommonDatabases()
        {
            ConfigureSqlDatabases();
            OdbcQueryItem.ErrorCodeMapString = OdbcErrors.OdbcErrorsMap;
        }

        private void ConfigureSqlDatabases()
        {
            SqlServerQueryItem.ErrorCodeMap = SqlServerErrors.SqlServerErrorsMap;
            ConfigureMySql();
        }

        private void ConfigureMySql() => MySqlQueryItem.ErrorCodeMap = MySqlErrors.MySqlErrorsMap;

        private void ConfigureOracle()
        {
            OracleQueryItem.ErrorCodeMap = OracleSqlCode.OracleSqlCodeMap;
            ConfigureOracleAliases();
        }

        private void ConfigureOracleAliases()
        {
            OracleQueryItem.NormalizeNumericCode = OracleSqlCode.NormalizeSqlCode;
            SetOracleAliasParser();
        }

        private void SetOracleAliasParser() => OracleQueryItem.ParseNumericAlias = OracleSqlCode.ParseOraNumber;
    }
}
