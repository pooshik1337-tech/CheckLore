using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using Markdig;
using Markdig.Extensions.Tables;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using CheckLore.App.Services;

namespace CheckLore.App.Views;

/// <summary>
/// Небольшой рендерер Markdown в нативные Avalonia-контролы.
/// Не претендует на полное соответствие CommonMark, но покрывает
/// заголовки, абзацы, списки, цитаты, код, ссылки и таблицы.
/// </summary>
public static class MarkdownPreview
{
    private static readonly MarkdownPipeline Pipeline =
        new MarkdownPipelineBuilder().UseAdvancedExtensions().Build();

    /// <summary>Заголовок Markdown-документа для оглавления.</summary>
    public sealed record MarkdownHeading(int Level, string Text, int SourceIndex);

    public static List<MarkdownHeading> ExtractHeadings(string markdown)
    {
        var result = new List<MarkdownHeading>();
        if (string.IsNullOrWhiteSpace(markdown)) return result;

        var document = Markdown.Parse(markdown, Pipeline);
        foreach (var heading in document.Descendants<HeadingBlock>())
        {
            var text = InlineToPlainText(heading.Inline).Trim();
            if (text.Length == 0) continue;
            result.Add(new MarkdownHeading(heading.Level, text, heading.Span.Start));
        }
        return result;
    }

    public static Control Render(string markdown)
    {
        var panel = new StackPanel { Spacing = 8 };

        if (string.IsNullOrWhiteSpace(markdown))
        {
            panel.Children.Add(new TextBlock
            {
                Text = Loc.T("tome_preview_empty"),
                FontSize = 13,
                Foreground = Res("AppTextFaint", "#5c5c5c"),
                TextWrapping = TextWrapping.Wrap,
            });
            return panel;
        }

        var document = Markdown.Parse(markdown, Pipeline);
        foreach (var block in document)
        {
            var control = RenderBlock(block);
            if (control != null) panel.Children.Add(control);
        }

        return panel;
    }

    private static Control? RenderBlock(Block block)
    {
        switch (block)
        {
            case HeadingBlock heading:
                {
                    var size = heading.Level switch
                    {
                        1 => 26.0,
                        2 => 21.0,
                        3 => 18.0,
                        4 => 16.0,
                        _ => 14.0,
                    };
                    var tb = new TextBlock
                    {
                        FontSize = size,
                        FontWeight = FontWeight.Bold,
                        Foreground = Res("AppText", "#d6d6d6"),
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(0, heading.Level == 1 ? 8 : 4, 0, 2),
                        Tag = heading.Span.Start,
                    };
                    if (tb.Inlines != null) AppendInlines(tb.Inlines, heading.Inline);
                    return tb;
                }

            case ParagraphBlock paragraph:
                {
                    var tb = new TextBlock
                    {
                        FontSize = 14,
                        LineHeight = 22,
                        Foreground = Res("AppText", "#d6d6d6"),
                        TextWrapping = TextWrapping.Wrap,
                    };
                    if (tb.Inlines != null) AppendInlines(tb.Inlines, paragraph.Inline);
                    return tb;
                }

            case ListBlock list:
                return RenderList(list);

            case QuoteBlock quote:
                {
                    var inner = new StackPanel { Spacing = 6 };
                    foreach (var child in quote)
                    {
                        var c = RenderBlock(child);
                        if (c != null) inner.Children.Add(c);
                    }
                    return new Border
                    {
                        BorderBrush = Res("AppAccent", "#4c8dff"),
                        BorderThickness = new Thickness(3, 0, 0, 0),
                        Padding = new Thickness(12, 2, 0, 2),
                        Child = inner,
                    };
                }

            case FencedCodeBlock fenced:
                return RenderCode(string.Join("\n", fenced.Lines.Lines.Select(l => l.ToString())));

            case CodeBlock code:
                return RenderCode(string.Join("\n", code.Lines.Lines.Select(l => l.ToString())));

            case ThematicBreakBlock:
                return new Border
                {
                    Height = 1,
                    Background = Res("AppBorderSoft", "#3a3a3a"),
                    Margin = new Thickness(0, 8),
                };

            case HtmlBlock html:
                return new TextBlock
                {
                    Text = string.Join("\n", html.Lines.Lines.Select(l => l.ToString())),
                    FontSize = 12,
                    Foreground = Res("AppTextDim", "#8a8a8a"),
                    TextWrapping = TextWrapping.Wrap,
                };

            case Table table:
                return RenderTable(table);

            case ContainerBlock container:
                {
                    var panel = new StackPanel { Spacing = 6 };
                    foreach (var child in container)
                    {
                        var c = RenderBlock(child);
                        if (c != null) panel.Children.Add(c);
                    }
                    return panel;
                }

            default:
                return null;
        }
    }

    private static Control RenderList(ListBlock list)
    {
        var panel = new StackPanel { Spacing = 3 };
        var index = 1;

        foreach (var item in list.OfType<ListItemBlock>())
        {
            var bullet = list.IsOrdered ? $"{index}." : "•";
            index++;

            var content = new StackPanel { Spacing = 4 };
            foreach (var child in item)
            {
                var c = RenderBlock(child);
                if (c != null) content.Children.Add(c);
            }

            var row = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("24,*"),
            };
            var bulletText = new TextBlock
            {
                Text = bullet,
                FontSize = 14,
                Foreground = Res("AppTextDim", "#8a8a8a"),
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 1, 0, 0),
            };
            Grid.SetColumn(bulletText, 0);
            Grid.SetColumn(content, 1);
            row.Children.Add(bulletText);
            row.Children.Add(content);
            panel.Children.Add(row);
        }

        return panel;
    }

    private static Control RenderCode(string code)
    {
        return new Border
        {
            Background = Res("AppPanel2", "#252525"),
            BorderBrush = Res("AppBorderSoft", "#3a3a3a"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(12, 10),
            Child = new TextBlock
            {
                Text = code,
                FontFamily = new FontFamily("Cascadia Code, Consolas, monospace"),
                FontSize = 12.5,
                Foreground = Res("AppText", "#d6d6d6"),
                TextWrapping = TextWrapping.Wrap,
            },
        };
    }

    private static Control RenderTable(Table table)
    {
        var panel = new StackPanel { Spacing = 2 };

        foreach (var rowObj in table)
        {
            if (rowObj is not TableRow row) continue;

            var cells = new List<string>();
            foreach (var cellObj in row)
            {
                if (cellObj is not TableCell cell) continue;
                var text = string.Join(" ", cell
                    .OfType<ParagraphBlock>()
                    .Select(p => InlineToPlainText(p.Inline)));
                cells.Add(text.Trim());
            }

            panel.Children.Add(new TextBlock
            {
                Text = string.Join("  |  ", cells),
                FontSize = 13,
                Foreground = row.IsHeader ? Res("AppText", "#d6d6d6") : Res("AppTextDim", "#8a8a8a"),
                FontWeight = row.IsHeader ? FontWeight.Bold : FontWeight.Normal,
                TextWrapping = TextWrapping.Wrap,
            });
        }

        return new Border
        {
            BorderBrush = Res("AppBorderSoft", "#3a3a3a"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(10, 8),
            Child = panel,
        };
    }

    private static string InlineToPlainText(ContainerInline? container)
    {
        if (container == null) return "";
        var parts = new List<string>();
        foreach (var inline in container.Descendants())
        {
            switch (inline)
            {
                case LiteralInline literal:
                    parts.Add(literal.Content.ToString());
                    break;
                case CodeInline code:
                    parts.Add(code.Content);
                    break;
                case LineBreakInline:
                    parts.Add(" ");
                    break;
            }
        }
        return string.Concat(parts);
    }

    private static void AppendInlines(InlineCollection target, ContainerInline? container)
    {
        if (container == null) return;

        foreach (var inline in container)
        {
            switch (inline)
            {
                case LiteralInline literal:
                    target.Add(new Run(literal.Content.ToString()));
                    break;

                case EmphasisInline emphasis:
                    {
                        var span = emphasis.DelimiterCount >= 2
                            ? (Span)new Bold()
                            : new Italic();
                        AppendInlines(span.Inlines, emphasis);
                        target.Add(span);
                        break;
                    }

                case CodeInline code:
                    {
                        var run = new Run(code.Content)
                        {
                            FontFamily = new FontFamily("Cascadia Code, Consolas, monospace"),
                            Foreground = Res("AppAccent", "#4c8dff"),
                        };
                        target.Add(run);
                        break;
                    }

                case LinkInline link:
                    {
                        var span = new Span
                        {
                            Foreground = Res("AppAccent", "#4c8dff"),
                        };
                        AppendInlines(span.Inlines, link);
                        target.Add(span);
                        if (!string.IsNullOrWhiteSpace(link.Url))
                            target.Add(new Run($" ({link.Url})")
                            {
                                Foreground = Res("AppTextFaint", "#5c5c5c"),
                                FontSize = 11,
                            });
                        break;
                    }

                case AutolinkInline autolink:
                    target.Add(new Run(autolink.Url)
                    {
                        Foreground = Res("AppAccent", "#4c8dff"),
                    });
                    break;

                case LineBreakInline:
                    target.Add(new LineBreak());
                    break;

                case HtmlInline html:
                    target.Add(new Run(html.Tag)
                    {
                        Foreground = Res("AppTextFaint", "#5c5c5c"),
                    });
                    break;

                case ContainerInline nested:
                    AppendInlines(target, nested);
                    break;
            }
        }
    }

    private static IBrush Res(string key, string fallback)
    {
        if (Application.Current?.Resources.TryGetValue(key, out var value) == true &&
            value is IBrush brush)
            return brush;
        try { return new SolidColorBrush(Color.Parse(fallback)); }
        catch { return Brushes.Gray; }
    }
}
