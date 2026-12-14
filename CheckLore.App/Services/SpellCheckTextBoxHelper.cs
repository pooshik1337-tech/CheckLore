using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace CheckLore.App.Services;

public static class SpellCheckTextBoxHelper
{
    public static void AttachToWindow(Window window)
    {
        window.AddHandler(InputElement.ContextRequestedEvent, OnContextRequested, RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    private static void OnContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (e.Source is not TextBox tb) return;
        var text = tb.Text ?? string.Empty;
        if (text.Length == 0) return;

        var caret = Math.Clamp(tb.CaretIndex, 0, text.Length);
        if (!TryGetWordAt(text, caret, out var start, out var length, out var word)) return;
        if (word.Length < 2) return;
        if (word.Any(char.IsDigit)) return;

        var suggestions = SpellCheckService.Suggest(word);
        // If looks correct in one of supported langs, don't show noisy menu unless suggestions exist.
        // But we still show suggestions when available.
        if (suggestions.Count == 0) return;

        e.Handled = true;
        var menu = new ContextMenu();
        foreach (var s in suggestions.Take(8))
        {
            var sug = s;
            var mi = new MenuItem { Header = sug, FontWeight = Avalonia.Media.FontWeight.SemiBold };
            mi.Click += (_, _) =>
            {
                var current = tb.Text ?? string.Empty;
                if (start < 0 || start + length > current.Length) return;
                tb.Text = current.Substring(0, start) + sug + current.Substring(start + length);
                tb.CaretIndex = start + sug.Length;
            };
            menu.Items.Add(mi);
        }

        menu.Items.Add(new Separator());
        var cut = new MenuItem { Header = Loc.CurrentLanguage == "en" ? "Cut" : "Вырезать" };
        cut.Click += (_, _) => tb.Cut();
        var copy = new MenuItem { Header = Loc.CurrentLanguage == "en" ? "Copy" : "Копировать" };
        copy.Click += (_, _) => tb.Copy();
        var paste = new MenuItem { Header = Loc.CurrentLanguage == "en" ? "Paste" : "Вставить" };
        paste.Click += (_, _) => tb.Paste();
        var selectAll = new MenuItem { Header = Loc.CurrentLanguage == "en" ? "Select all" : "Выделить всё" };
        selectAll.Click += (_, _) => tb.SelectAll();
        menu.Items.Add(cut);
        menu.Items.Add(copy);
        menu.Items.Add(paste);
        menu.Items.Add(selectAll);

        menu.Open(tb);
    }

    private static bool TryGetWordAt(string text, int caret, out int start, out int length, out string word)
    {
        start = 0; length = 0; word = "";
        if (text.Length == 0) return false;
        int pos = caret;
        if (pos >= text.Length) pos = text.Length - 1;
        if (pos < 0) return false;

        // if caret is just after a word, step back
        if (pos > 0 && !IsWordChar(text[pos]) && IsWordChar(text[pos - 1]))
            pos = pos - 1;

        if (!IsWordChar(text[pos]))
        {
            // try forward
            if (pos + 1 < text.Length && IsWordChar(text[pos + 1])) pos++;
            else return false;
        }

        int s = pos;
        int e = pos;
        while (s > 0 && IsWordChar(text[s - 1])) s--;
        while (e < text.Length && IsWordChar(text[e])) e++;
        length = e - s;
        start = s;
        word = text.Substring(s, length);
        return length > 0;
    }

    private static bool IsWordChar(char c)
        => char.IsLetter(c) || c == '\'' || c == '’' || c == '-';
}
