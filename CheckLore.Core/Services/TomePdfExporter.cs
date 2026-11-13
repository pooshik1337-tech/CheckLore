using Markdig;
using Markdig.Extensions.Tables;
using Markdig.Extensions.TaskLists;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace CheckLore.Core.Services;

/// <summary>
/// Нативный экспорт томов в PDF (QuestPDF). Markdown рендерится в PDF-блоки,
/// остальные типы томов — как простой текст с сохранением переводов строк.
/// </summary>
public static class TomePdfExporter
{
    private static readonly MarkdownPipeline Pipeline =
        new MarkdownPipelineBuilder().UseAdvancedExtensions().Build();

    private const string BaseFont = "Segoe UI";
    private const string MonoFont = "Consolas";

    static TomePdfExporter()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        // С версии 2026.9 QuestPDF не использует системные шрифты по умолчанию;
        // для Windows-приложения нужен Segoe UI (кириллица).
        QuestPDF.Settings.UseSystemFonts = true;
        QuestPDF.Settings.ThrowOnMissingFontFamilies = false;
    }

    /// <summary>Последняя ошибка экспорта (для диагностики в UI).</summary>
    public static string? LastError { get; private set; }

    public static bool Export(string markdown, string title, string destinationPath, string tomeType = "markdown")
    {
        LastError = null;
        try
        {
            QuestPDF.Settings.License = LicenseType.Community;

            var text = markdown ?? "";
            var safeTitle = string.IsNullOrWhiteSpace(title) ? "Без названия" : title.Trim();
            var isMarkdown = string.Equals((tomeType ?? "markdown").Trim(), "markdown", StringComparison.OrdinalIgnoreCase);

            var dir = Path.GetDirectoryName(Path.GetFullPath(destinationPath));
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(2, Unit.Centimetre);
                    page.DefaultTextStyle(x => x.FontFamily(BaseFont).FontSize(10.5f).LineHeight(1.35f));

                    page.Content().Column(column =>
                    {
                        column.Spacing(6);

                        column.Item().Text(safeTitle)
                            .FontSize(23).Bold().FontColor(Colors.Grey.Darken3);

                        column.Item().PaddingTop(2).LineHorizontal(1).LineColor(Colors.Grey.Lighten1);
                        column.Item().PaddingBottom(6);

                        if (isMarkdown)
                        {
                            var document = Markdown.Parse(text, Pipeline);
                            foreach (var block in document)
                                ComposeBlock(column, block);
                        }
                        else
                        {
                            ComposePlainText(column, text);
                        }
                    });

                    page.Footer()
                        .AlignCenter()
                        .DefaultTextStyle(x => x.FontSize(9).FontColor(Colors.Grey.Medium))
                        .Text(x =>
                        {
                            x.CurrentPageNumber();
                            x.Span(" / ");
                            x.TotalPages();
                        });
                });
            }).GeneratePdf(destinationPath);

            return true;
        }
        catch (Exception ex)
        {
            LastError = ex.GetType().Name + ": " + ex.Message;
            return false;
        }
    }

    private static void ComposePlainText(ColumnDescriptor column, string text)
    {
        var normalized = (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n');
        column.Item().Text(t =>
        {
            var lines = normalized.Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                if (i > 0) t.Line("");
                t.Line(lines[i]);
            }
        });
    }

    private static void ComposeBlock(ColumnDescriptor column, Block block)
    {
        switch (block)
        {
            case HeadingBlock heading:
                ComposeHeading(column, heading);
                break;

            case ParagraphBlock paragraph:
                column.Item().PaddingBottom(4).Text(t => AppendInline(t, paragraph.Inline));
                break;

            case ListBlock list:
                ComposeList(column, list, 0);
                break;

            case QuoteBlock quote:
                {
                    var inner = new List<Block>();
                    foreach (var child in quote) inner.Add(child);
                    column.Item().PaddingLeft(10).BorderLeft(3).BorderColor(Colors.Grey.Lighten1)
                        .PaddingVertical(2).Column(col =>
                        {
                            col.Spacing(4);
                            foreach (var child in inner) ComposeBlock(col, child);
                        });
                    break;
                }

            case FencedCodeBlock fenced:
                ComposeCode(column, string.Join("\n", fenced.Lines.Lines.Select(l => l.ToString())));
                break;

            case CodeBlock code:
                ComposeCode(column, string.Join("\n", code.Lines.Lines.Select(l => l.ToString())));
                break;

            case ThematicBreakBlock:
                column.Item().PaddingVertical(6).LineHorizontal(1).LineColor(Colors.Grey.Lighten2);
                break;

            case Table table:
                ComposeTable(column, table);
                break;

            case HtmlBlock html:
                column.Item().PaddingBottom(4).Text(t =>
                {
                    t.DefaultTextStyle(x => x.FontSize(9).FontColor(Colors.Grey.Medium));
                    t.Span(string.Join("\n", html.Lines.Lines.Select(l => l.ToString())));
                });
                break;

            case ContainerBlock container:
                foreach (var child in container) ComposeBlock(column, child);
                break;
        }
    }

    private static void ComposeHeading(ColumnDescriptor column, HeadingBlock heading)
    {
        var size = heading.Level switch
        {
            1 => 20f,
            2 => 16.5f,
            3 => 14f,
            4 => 12.5f,
            _ => 11.5f,
        };

        column.Item().PaddingTop(heading.Level == 1 ? 10 : 6).PaddingBottom(2)
            .Text(t =>
            {
                t.DefaultTextStyle(x => x.FontSize(size).Bold().FontColor(Colors.Grey.Darken3));
                AppendInline(t, heading.Inline);
            });
    }

    private static void ComposeList(ColumnDescriptor column, ListBlock list, int depth)
    {
        var index = 1;
        foreach (var item in list.OfType<ListItemBlock>())
        {
            var bullet = list.IsOrdered ? $"{index}." : "•";
            index++;

            column.Item().PaddingLeft(depth * 14).Row(row =>
            {
                row.ConstantItem(18).Text(t =>
                {
                    t.DefaultTextStyle(x => x.FontColor(Colors.Grey.Medium));
                    t.Span(bullet);
                });
                row.RelativeItem().Column(col =>
                {
                    col.Spacing(2);
                    foreach (var child in item)
                    {
                        if (child is ListBlock nested) ComposeList(col, nested, depth + 1);
                        else ComposeBlock(col, child);
                    }
                });
            });
        }
    }

    private static void ComposeCode(ColumnDescriptor column, string code)
    {
        column.Item().PaddingVertical(3)
            .Background(Colors.Grey.Lighten4)
            .Border(1).BorderColor(Colors.Grey.Lighten2)
            .Padding(8)
            .Text(t =>
            {
                t.DefaultTextStyle(x => x.FontFamily(MonoFont).FontSize(9).FontColor(Colors.Grey.Darken3));
                t.Span(code);
            });
    }

    private static void ComposeTable(ColumnDescriptor column, Table table)
    {
        var rows = table.OfType<TableRow>().ToList();
        if (rows.Count == 0) return;

        var columnCount = rows.Max(r => r.OfType<TableCell>().Count());
        if (columnCount == 0) return;

        column.Item().PaddingVertical(3).Table(t =>
        {
            t.ColumnsDefinition(columns =>
            {
                for (var i = 0; i < columnCount; i++) columns.RelativeColumn();
            });

            foreach (var row in rows)
            {
                foreach (var cell in row.OfType<TableCell>())
                {
                    var content = CellText(cell);
                    t.Cell()
                        .Background(row.IsHeader ? Colors.Grey.Lighten3 : Colors.White)
                        .Border(1).BorderColor(Colors.Grey.Lighten2)
                        .Padding(5)
                        .Text(txt =>
                        {
                            txt.DefaultTextStyle(x => row.IsHeader
                                ? x.FontSize(9.5f).Bold()
                                : x.FontSize(9.5f));
                            txt.Span(content);
                        });
                }
            }
        });
    }

    private static string CellText(TableCell cell)
    {
        var parts = new List<string>();
        foreach (var paragraph in cell.OfType<ParagraphBlock>())
        {
            var sb = new System.Text.StringBuilder();
            AppendPlainInline(sb, paragraph.Inline);
            parts.Add(sb.ToString().Trim());
        }
        return string.Join(" ", parts).Trim();
    }

    private static void AppendPlainInline(System.Text.StringBuilder sb, ContainerInline? container)
    {
        if (container == null) return;
        foreach (var inline in container)
        {
            switch (inline)
            {
                case LiteralInline literal:
                    sb.Append(literal.Content.ToString());
                    break;
                case CodeInline code:
                    sb.Append(code.Content);
                    break;
                case TaskList task:
                    sb.Append(task.Checked ? "☑ " : "☐ ");
                    break;
                case LineBreakInline:
                    sb.Append(' ');
                    break;
                case ContainerInline nested:
                    AppendPlainInline(sb, nested);
                    break;
            }
        }
    }

    private static void AppendInline(TextDescriptor text, ContainerInline? container)
    {
        if (container == null) return;

        foreach (var inline in container)
        {
            switch (inline)
            {
                case LiteralInline literal:
                    text.Span(literal.Content.ToString());
                    break;

                case EmphasisInline emphasis:
                    {
                        var bold = emphasis.DelimiterCount >= 2;
                        var italic = emphasis.DelimiterCount == 1;
                        AppendStyled(text, emphasis, bold, italic);
                        break;
                    }

                case CodeInline code:
                    text.Span(code.Content).FontFamily(MonoFont).FontColor(Colors.Blue.Darken2);
                    break;

                case LinkInline link:
                    {
                        if (link.IsImage)
                        {
                            text.Span(InlineText(link) is { Length: > 0 } alt ? $"[{alt}]" : "")
                                .FontColor(Colors.Grey.Medium);
                            break;
                        }

                        AppendStyled(text, link, false, false, underline: true, color: Colors.Blue.Darken1);
                        if (!string.IsNullOrWhiteSpace(link.Url))
                            text.Span($" ({link.Url})").FontSize(8.5f).FontColor(Colors.Grey.Medium);
                        break;
                    }

                case AutolinkInline autolink:
                    text.Span(autolink.Url).FontColor(Colors.Blue.Darken1).Underline();
                    break;

                case TaskList task:
                    text.Span(task.Checked ? "☑ " : "☐ ");
                    break;

                case LineBreakInline:
                    text.Span(" ");
                    break;

                case HtmlInline html:
                    text.Span(html.Tag).FontSize(9).FontColor(Colors.Grey.Medium);
                    break;

                case ContainerInline nested:
                    AppendInline(text, nested);
                    break;
            }
        }
    }

    private static void AppendStyled(TextDescriptor text, ContainerInline container,
        bool bold, bool italic, bool underline = false, string? color = null)
    {
        foreach (var inline in container)
        {
            switch (inline)
            {
                case LiteralInline literal:
                    {
                        var span = text.Span(literal.Content.ToString());
                        if (bold) span.Bold();
                        if (italic) span.Italic();
                        if (underline) span.Underline();
                        if (color != null) span.FontColor(color);
                        break;
                    }

                case EmphasisInline emphasis:
                    {
                        var nestedBold = bold || emphasis.DelimiterCount >= 2;
                        var nestedItalic = italic || emphasis.DelimiterCount == 1;
                        AppendStyled(text, emphasis, nestedBold, nestedItalic, underline, color);
                        break;
                    }

                case CodeInline code:
                    {
                        var span = text.Span(code.Content).FontFamily(MonoFont);
                        if (underline) span.Underline();
                        if (color != null) span.FontColor(color);
                        break;
                    }

                case LineBreakInline:
                    text.Span(" ");
                    break;

                case ContainerInline nested:
                    AppendStyled(text, nested, bold, italic, underline, color);
                    break;
            }
        }
    }

    private static string InlineText(ContainerInline container)
    {
        var sb = new System.Text.StringBuilder();
        AppendPlainInline(sb, container);
        return sb.ToString();
    }
}
