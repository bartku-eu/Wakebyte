using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Text;

namespace Wakebyte.Localization;

public sealed record LogTranslation(string Key, string[] Arguments)
{
    public string Render(string original) => Localizer.Current[Key] == Key ? original : L.F(Key, Arguments.Cast<object?>().ToArray());
}

internal sealed class LogTranslationCatalog
{
    private readonly Dictionary<string, string> exact = new(StringComparer.Ordinal);
    private readonly List<(string Key, string Template, Regex Pattern, int Count)> formats = [];
    public void Add(Dictionary<string, string> strings)
    {
        foreach (var (key, text) in strings)
        {
            var fields = Regex.Matches(text, @"\{(\d+)\}");
            if (fields.Count == 0) { exact.TryAdd(text, key); continue; }
            var indices = fields.Select(x => int.TryParse(x.Groups[1].Value, out var index) && index < 16 ? index : -1).ToArray();
            if (indices.Any(x => x < 0)) continue;
            var count = indices.Max() + 1;
            var pattern = new StringBuilder(@"\A");
            var cursor = 0;
            foreach (Match field in fields)
            {
                pattern.Append(Regex.Escape(text[cursor..field.Index])).Append($"(?<a{field.Groups[1].Value}>.*?)");
                cursor = field.Index + field.Length;
            }
            pattern.Append(Regex.Escape(text[cursor..])).Append(@"\z");
            formats.Add((key, text, new Regex(pattern.ToString(), RegexOptions.Singleline | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking, TimeSpan.FromMilliseconds(50)), count));
        }
    }
    public LogTranslation? Capture(string text)
    {
        if (exact.TryGetValue(text, out var key)) return new(key, []);
        if (text.Length > 8192) return null;
        foreach (var format in formats)
        {
            Match match;
            try { match = format.Pattern.Match(text); } catch (RegexMatchTimeoutException) { continue; }
            if (!match.Success) continue;
            var arguments = Enumerable.Range(0, format.Count).Select(x => match.Groups[$"a{x}"].Value).ToArray();
            try { if (string.Format(CultureInfo.InvariantCulture, format.Template, arguments.Cast<object>().ToArray()) == text) return new(format.Key, arguments); }
            catch (FormatException) { }
        }
        return null;
    }
}
