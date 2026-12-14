using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace CheckLore.App.Services;

public static class SpellCheckService
{
    public static IReadOnlyList<string> Suggest(string word)
    {
        if (string.IsNullOrWhiteSpace(word) || !OperatingSystem.IsWindows()) return Array.Empty<string>();
        var text = word.Trim();
        if (text.Length < 2) return Array.Empty<string>();

        var langs = Loc.CurrentLanguage == "en"
            ? new[] { "en-US", "ru-RU" }
            : new[] { "ru-RU", "en-US" };

        var result = new List<string>();
        foreach (var lang in langs)
        {
            try
            {
                foreach (var s in WindowsSpellChecker.Suggest(text, lang))
                {
                    if (!result.Contains(s, StringComparer.OrdinalIgnoreCase))
                        result.Add(s);
                    if (result.Count >= 8) return result;
                }
            }
            catch { }
        }
        return result;
    }

    public static bool IsMisspelled(string word)
    {
        if (string.IsNullOrWhiteSpace(word) || !OperatingSystem.IsWindows()) return false;
        var text = word.Trim();
        if (text.Length < 2) return false;
        if (text.Any(char.IsDigit)) return false;

        var langs = new[] { "ru-RU", "en-US" };
        var anySupported = false;
        foreach (var lang in langs)
        {
            try
            {
                var r = WindowsSpellChecker.Check(text, lang);
                if (r == SpellCheckResult.NotSupported) continue;
                anySupported = true;
                if (r == SpellCheckResult.Correct) return false;
            }
            catch { }
        }
        return anySupported; // supported but not correct in either
    }

    internal enum SpellCheckResult { Correct, Misspelled, NotSupported }
}

[System.Runtime.Versioning.SupportedOSPlatform("windows")]
internal static class WindowsSpellChecker
{
    public static IReadOnlyList<string> Suggest(string word, string language)
    {
        var (checker, factory) = CreateChecker(language);
        if (checker == null) { Release(factory); return Array.Empty<string>(); }
        try
        {
            checker.Suggest(word, out var suggestions);
            if (suggestions == null) return Array.Empty<string>();
            try
            {
                var list = new List<string>();
                for (int i = 0; i < 10; i++)
                {
                    var hr = suggestions.Next(1, out var s, out var fetched);
                    if (hr != 0 || fetched == 0 || string.IsNullOrWhiteSpace(s)) break;
                    list.Add(s);
                }
                return list;
            }
            finally { Marshal.ReleaseComObject(suggestions); }
        }
        catch { return Array.Empty<string>(); }
        finally
        {
            Marshal.ReleaseComObject(checker);
            Release(factory);
        }
    }

    public static SpellCheckService.SpellCheckResult Check(string word, string language)
    {
        var (checker, factory) = CreateChecker(language);
        if (checker == null) { Release(factory); return SpellCheckService.SpellCheckResult.NotSupported; }
        try
        {
            checker.Check(word, out var errors);
            if (errors == null) return SpellCheckService.SpellCheckResult.Correct;
            try
            {
                errors.Next(out var err);
                if (err == null) return SpellCheckService.SpellCheckResult.Correct;
                Marshal.ReleaseComObject(err);
                return SpellCheckService.SpellCheckResult.Misspelled;
            }
            finally { Marshal.ReleaseComObject(errors); }
        }
        catch { return SpellCheckService.SpellCheckResult.NotSupported; }
        finally
        {
            Marshal.ReleaseComObject(checker);
            Release(factory);
        }
    }

    private static (ISpellChecker? checker, ISpellCheckerFactory? factory) CreateChecker(string language)
    {
        ISpellCheckerFactory? factory = null;
        try
        {
            factory = (ISpellCheckerFactory)new SpellCheckerFactoryCoClass();
            factory.IsSupported(language, out var supported);
            if (supported == 0) { Marshal.ReleaseComObject(factory); return (null, null); }
            factory.CreateSpellChecker(language, out var checker);
            if (checker == null) { Marshal.ReleaseComObject(factory); return (null, null); }
            return (checker, factory);
        }
        catch
        {
            Release(factory);
            return (null, null);
        }
    }

    private static void Release(object? o)
    {
        if (o != null) try { Marshal.ReleaseComObject(o); } catch { }
    }

    [ComImport, Guid("7AB36653-1796-484F-BDFA-E74F1DB7C1DC")]
    private class SpellCheckerFactoryCoClass { }

    [ComImport, Guid("8E018A9D-2415-4677-BF08-794EA61F94BB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISpellCheckerFactory
    {
        [PreserveSig] int IsSupported([MarshalAs(UnmanagedType.LPWStr)] string languageTag, out int value);
        [PreserveSig] int CreateSpellChecker([MarshalAs(UnmanagedType.LPWStr)] string languageTag, out ISpellChecker checker);
    }

    [ComImport, Guid("B6FD0B71-E2BC-4653-8D05-F197E412770B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISpellChecker
    {
        [PreserveSig] int get_LanguageTag([MarshalAs(UnmanagedType.LPWStr)] out string value);
        [PreserveSig] int Check([MarshalAs(UnmanagedType.LPWStr)] string text, out IEnumSpellingError value);
        [PreserveSig] int Suggest([MarshalAs(UnmanagedType.LPWStr)] string word, out IEnumString value);
        [PreserveSig] int Add([MarshalAs(UnmanagedType.LPWStr)] string word);
        [PreserveSig] int Ignore([MarshalAs(UnmanagedType.LPWStr)] string word);
        [PreserveSig] int AutoCorrect([MarshalAs(UnmanagedType.LPWStr)] string from, [MarshalAs(UnmanagedType.LPWStr)] string to);
        [PreserveSig] int GetOptionValue([MarshalAs(UnmanagedType.LPWStr)] string optionId, out byte value);
        [PreserveSig] int get_OptionIds(out IEnumString value);
        [PreserveSig] int get_Id([MarshalAs(UnmanagedType.LPWStr)] out string value);
        [PreserveSig] int get_LocalizedName([MarshalAs(UnmanagedType.LPWStr)] out string value);
        [PreserveSig] int add_SpellCheckerChanged(IntPtr handler, out uint token);
        [PreserveSig] int remove_SpellCheckerChanged(uint token);
        [PreserveSig] int GetOptionDescription([MarshalAs(UnmanagedType.LPWStr)] string optionId, out IntPtr value);
        [PreserveSig] int ComprehensiveCheck([MarshalAs(UnmanagedType.LPWStr)] string text, out IEnumSpellingError value);
    }

    [ComImport, Guid("B7C82D61-FBE8-4B47-9B27-6C0D2E0DE0A3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IEnumSpellingError
    {
        [PreserveSig] int Next(out ISpellingError value);
    }

    [ComImport, Guid("B65E5C83-FD72-4A6B-ADE0-F7D93FCFBFCB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISpellingError
    {
        [PreserveSig] int get_StartIndex(out uint value);
        [PreserveSig] int get_Length(out uint value);
        [PreserveSig] int get_CorrectiveAction(out int value);
        [PreserveSig] int get_Replacement([MarshalAs(UnmanagedType.LPWStr)] out string value);
    }

    [ComImport, Guid("00000101-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IEnumString
    {
        [PreserveSig] int Next(uint celt, [MarshalAs(UnmanagedType.LPWStr)] out string rgelt, out uint pceltFetched);
        [PreserveSig] int Skip(uint celt);
        [PreserveSig] int Reset();
        [PreserveSig] int Clone(out IEnumString ppenum);
    }
}

