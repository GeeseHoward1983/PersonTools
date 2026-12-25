namespace PersonalTools.ELFAnalyzer.Core
{
    internal static class ELFSequence
    {
        internal static IEnumerable<T> Select<T>(int count, Func<int, T> read) => Enumerable.Range(0, Utils.AnalysisBudget.Rows(count)).Select(new Reader<T>(read).Read);
        private sealed record Reader<T>(Func<int, T> ReadValue)
        {
            public T Read(int index)
            {
                Utils.BackgroundWork.CheckCancellation();
                return ReadValue(index);
            }
        }
        internal static List<T> Read<T>(int count, Func<int, T> read) => Select(count, read).ToList();
        internal static void Visit(int count, Action<int> visit)
        {
            for (int i = 0; i < count; i++) visit(i);
        }

        internal static string Join<T>(IEnumerable<T> items, Func<T, string> format) => string.Concat(items.Select(format));
        internal static string? FindName<T>(IEnumerable<T> items, Func<T, string?> format) => items.Select(format).FirstOrDefault(IsPresent);
        private static bool IsPresent(string? name) => name != null;

        internal static IEnumerable<T> Filter<T>(IEnumerable<T> items, Func<T, bool> predicate) => items.Where(predicate);
        internal static string JoinLabels<T>(IEnumerable<T> items, Func<T, bool> predicate, Func<T, string> label) => Join(Filter(items, predicate), label);
    }
}
