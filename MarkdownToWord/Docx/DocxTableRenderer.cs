using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Wordprocessing;
using Markdig.Syntax;
using PersonalTools.MarkdownToWord.Models;
using MTable = Markdig.Extensions.Tables.Table;
using MTableCell = Markdig.Extensions.Tables.TableCell;
using MTableColumnAlign = Markdig.Extensions.Tables.TableColumnAlign;
using MTableRow = Markdig.Extensions.Tables.TableRow;

namespace PersonalTools.MarkdownToWord.Docx
{
    /// <summary>
    /// 把 Markdig 表格渲染为 OOXML 表格：表前插入「表 N」题注，单元格字体随「表格」类别样式
    /// （默认正文字体、小五），表头行加粗并浅底纹（需求 9/10）。
    /// </summary>
    internal sealed class DocxTableRenderer(MTable source, DocxRenderContext ctx, int depth)
    {
        private const int MaxTableCells = 200_000;
        private readonly Merge[] columns = new Merge[ColumnCount(source)];
        private readonly DocxRunStyle style = DocxRunStyle.For(ctx.Settings.For(ContentCategory.Table));
        private readonly record struct Merge(int Width, int Rows)
        {
            internal Merge Continued => this with { Rows = Rows - 1 };
            internal static Merge Start(int width, MTableCell cell) => new(width, cell.RowSpan - 1);
        }

        internal static void Render(MTable source, OpenXmlElement parent, DocxRenderContext ctx, int depth)
        {
            new DocxTableRenderer(source, ctx, DocxLimits.VerifyDepth(depth, source)).AppendTo(parent);
        }

        private void AppendTo(OpenXmlElement parent) => parent.Append(DocxCaptionBuilder.BuildTableCaption(ctx), BuildTable(), new Paragraph());
        private Table BuildTable() => new(Rows().Prepend<OpenXmlElement>(BuildGrid()).Prepend(BuildTableProperties()));
        private TableGrid BuildGrid() => new(Enumerable.Range(0, columns.Length).Select(GridColumn));
        private GridColumn GridColumn(int _) => new() { Width = ColumnWidth };
        private string ColumnWidth => WordElements.Decimal(Math.Max(1, 9026 / columns.Length));

        private static int ColumnCount(MTable table) => DocxLimits.VerifyTable(Math.Max(1, WidestRow(table)), MaxTableCells, table);
        private static int WidestRow(MTable table) => Math.Max(table.ColumnDefinitions.Count, table.OfType<MTableRow>().Select(RowWidth).DefaultIfEmpty(1).Max());
        private static int RowWidth(MTableRow row) => (int)Math.Min(int.MaxValue, row.OfType<MTableCell>().Sum(SpanWidth));

        private static long SpanWidth(MTableCell cell) => Math.Max(1, cell.ColumnSpan);

        private IEnumerable<TableRow> Rows() => CheckedRows(source.OfType<MTableRow>()).Select(BuildRow);
        private IEnumerable<MTableRow> CheckedRows(IEnumerable<MTableRow> rows)
        {
            VerifyRows(rows.Count());
            return rows;
        }

        private void VerifyRows(int count) => DocxLimits.VerifyTable(count, MaxTableCells / columns.Length, source);
        private TableRow BuildRow(MTableRow row) => new RowCursor(this, row.IsHeader).Build(row);

        // Per-row column cursor; vertical merge state lives in the table and survives between rows.
        private sealed class RowCursor(DocxTableRenderer table, bool header)
        {
            private int col;
            private DocxRunStyle Style => header ? table.style.AsBold() : table.style;
            private Merge Current { get => table.columns[col]; set => table.columns[col] = value; }
            internal TableRow Build(MTableRow row)
            {
                using (var cells = row.OfType<MTableCell>().GetEnumerator()) return new TableRow(RemainingCells(cells));
            }

            private IEnumerable<TableCell> RemainingCells(IEnumerator<MTableCell> cells)
            {
                while (col < table.columns.Length) yield return Next(cells);
            }

            private TableCell Next(IEnumerator<MTableCell> cells) => Current.Rows > 0 ? Continue() : Start(cells.MoveNext() ? cells.Current : null);
            private TableCell Continue()
            {
                return ContinueCell((Current = Current.Continued).Width);
            }

            private TableCell ContinueCell(int width) => Advance(Empty(width, MergedCellValues.Continue), width);

            private TableCell Empty(int width, MergedCellValues? merge) => new(Properties(width, merge, header), new Paragraph());
            private TableCell Start(MTableCell? cell) => cell == null ? Advance(Empty(1, null), 1) : StartContent(cell, Width(cell));
            private int Width(MTableCell cell) => Math.Clamp(cell.ColumnSpan, 1, table.columns.Length - col);

            private TableCell StartContent(MTableCell cell, int width)
            {
                return AddContent(cell, Current = Merge.Start(width, cell));
            }

            private TableCell AddContent(MTableCell cell, Merge merge) => Advance(ContentCell(cell), merge.Width);

            private TableCell ContentCell(MTableCell source) => RenderContents(source, new TableCell(MergeProperties()));
            private TableCell RenderContents(MTableCell source, TableCell cell)
            {
                foreach (var block in source) RenderBlock(block, cell);
                return EndWithParagraph(cell);
            }
            private void RenderBlock(Block block, TableCell cell) => table.RenderBlock(block, cell, col, Style);
            private TableCellProperties MergeProperties() => Properties(Current.Width, Current.Rows > 0 ? MergedCellValues.Restart : null, header);
            private TableCell Advance(TableCell cell, int width)
            {
                col += width;
                return cell;
            }
        }

        private static TableCell EndWithParagraph(TableCell cell) => cell.LastChild is Paragraph ? cell : cell.WithChildren(new Paragraph());

        private void RenderBlock(Block block, TableCell cell, int col, DocxRunStyle format)
        {
            if (block is ParagraphBlock p) DocxInlineRenderer.RenderInlines(p.Inline, cell.AppendChild(CellParagraph(col)), format, ctx);
            else DocxBlockRenderer.RenderBlock(block, cell, ctx, depth + 1);
        }

        private Paragraph CellParagraph(int col) => new(new ParagraphProperties
        {
            SpacingBetweenLines = new() { After = "0" }, Indentation = WordElements.NoIndent(),
            Justification = ColumnAlignment(col),
        });

        private Justification? ColumnAlignment(int col) => col < source.ColumnDefinitions.Count ? Justify(source.ColumnDefinitions[col].Alignment) : null;
        private static Justification? Justify(MTableColumnAlign? align) => align switch
        {
            MTableColumnAlign.Center => WordElements.Center(),
            MTableColumnAlign.Right => new() { Val = JustificationValues.Right },
            _ => null,
        };

        private static TableCellProperties Properties(int width, MergedCellValues? merge, bool header) => new()
        {
            GridSpan = Span(width),
            VerticalMerge = VerticalMerge(merge),
            Shading = HeaderShading(header),
            TableCellVerticalAlignment = new() { Val = TableVerticalAlignmentValues.Center },
        };

        private static GridSpan? Span(int width) => width > 1 ? new() { Val = width } : null;
        private static VerticalMerge? VerticalMerge(MergedCellValues? value) => value.HasValue ? new() { Val = value.Value } : null;
        private static Shading? HeaderShading(bool header) => header ? new() { Val = ShadingPatternValues.Clear, Color = "auto", Fill = MarkdownPalette.TableHeader } : null;

        private static TableProperties BuildTableProperties() => new(new TableWidth { Width = "0", Type = TableWidthUnitValues.Auto },
            new TableBorders(Border<TopBorder>(), Border<LeftBorder>(), Border<BottomBorder>(), Border<RightBorder>(),
                Border<InsideHorizontalBorder>(), Border<InsideVerticalBorder>()), new TableLayout { Type = TableLayoutValues.Autofit });

        private static T Border<T>() where T : BorderType, new() => new() { Val = BorderValues.Single, Size = 4, Color = "999999" };
    }
}
