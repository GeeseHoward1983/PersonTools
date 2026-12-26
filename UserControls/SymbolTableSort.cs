using PersonalTools.ELFAnalyzer.Models;
using PersonalTools.Utils;
using System.ComponentModel;
using System.Windows.Controls;

namespace PersonalTools.UserControls;

// Published symbol lists are immutable. Sort a copy rather than the collection bound to the grid.
internal sealed class SymbolTableSort
{
    private const int BackgroundThreshold = 10_000;
    private readonly LatestOperation sorts = new();
    private readonly DataGrid grid;

    internal SymbolTableSort(DataGrid grid)
    {
        this.grid = grid;
        Subscribe();
    }

    private void Subscribe() => grid.Sorting += Sorting;

    internal void Reset(List<ELFSymbolTableInfo> rows)
    {
        sorts.Invalidate();
        grid.ItemsSource = rows;
    }

    private async void Sorting(object sender, DataGridSortingEventArgs args) => await SortAsync(args).ConfigureAwait(true);

    private Task SortAsync(DataGridSortingEventArgs args)
    {
        sorts.Invalidate();
        return SortLargeTable(args);
    }

    private Task SortLargeTable(DataGridSortingEventArgs args) => LargeTable() is { } rows ? TrySort(args, rows) : Task.CompletedTask;

    private List<ELFSymbolTableInfo>? LargeTable() => grid.ItemsSource is List<ELFSymbolTableInfo> { Count: >= BackgroundThreshold } rows ? rows : null;

    private Task TrySort(DataGridSortingEventArgs args, List<ELFSymbolTableInfo> rows) =>
        args.Column.SortMemberPath == nameof(ELFSymbolTableInfo.NumericSize) ? Start(args, rows) : Task.CompletedTask;

    private Task Start(DataGridSortingEventArgs args, List<ELFSymbolTableInfo> rows)
    {
        return Schedule(args, new SortRequest(args.Column, rows));
    }

    private Task Schedule(DataGridSortingEventArgs args, SortRequest request)
    {
        request.Accept(args);
        return Queue(request);
    }

    private Task Queue(SortRequest request) => request.Run(sorts, grid);

    private sealed record SortRequest(DataGridColumn Column, List<ELFSymbolTableInfo> Rows)
    {
        private ListSortDirection Direction { get; } = NextDirection(Column.SortDirection);
        private static ListSortDirection NextDirection(ListSortDirection? previous) => previous == ListSortDirection.Ascending
            ? ListSortDirection.Descending : ListSortDirection.Ascending;

        internal void Accept(DataGridSortingEventArgs args)
        {
            args.Handled = true;
            ShowDirection();
        }

        private void ShowDirection() => Column.SortDirection = Direction;
        internal Task Run(LatestOperation sorts, DataGrid grid) => sorts.RunReportingAsync(Sort, Publish(grid), UiOperation.IsFileError, Failed);
        private Action<List<ELFSymbolTableInfo>> Publish(DataGrid grid) => sorted => Replace(grid, sorted, grid.SelectedItem);

        private void Replace(DataGrid grid, List<ELFSymbolTableInfo> sorted, object selected)
        {
            grid.ItemsSource = sorted;
            Restore(grid, selected);
        }

        private void Restore(DataGrid grid, object selected)
        {
            grid.SelectedItem = selected;
            ShowDirection();
        }

        private List<ELFSymbolTableInfo> Sort() => Ordered().ToList();
        private IOrderedEnumerable<ELFSymbolTableInfo> Ordered() => Direction == ListSortDirection.Ascending
            ? Rows.OrderBy(Size) : Rows.OrderByDescending(Size);

        private static ulong Size(ELFSymbolTableInfo row)
        {
            BackgroundWork.CheckCancellation();
            return row.NumericSize;
        }

        private void ClearDirection() => Column.SortDirection = null;

        private void Failed(Exception error)
        {
            ClearDirection();
            UiOperation.Report("符号排序失败", error);
        }
    }
}
