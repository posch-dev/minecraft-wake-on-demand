using System.Text.RegularExpressions;

namespace McWod.Core.Tests.Repo;

/// <summary>
/// Guards the doc comment layout across src.
/// Single-line summary and returns tags are rejected, the tags need their own lines.
/// </summary>
public sealed class DocStyleTests
{
    private static readonly Regex OneLine = new(@"^\s*///\s*<(summary|returns)>.*</\1>", RegexOptions.Compiled);

    private static readonly Regex Tag = new(@"<(summary|returns|param|typeparam|remarks|value|exception)\b[^>]*?(?<!/)>(.*?)</\1>", RegexOptions.Compiled | RegexOptions.Singleline);

    private static readonly Regex Start = new(@"^(<(para|list[^>]*|item|description)>\s*)*[a-z]", RegexOptions.Compiled);

    private static readonly Regex End = new(@"(?<!\?)\.(\s*</(para|description|item|list)>)*$", RegexOptions.Compiled);

    private static readonly Regex Broken = new(@"\bclass(</see>)?\. [a-z]", RegexOptions.Compiled);

    [Fact]
    public void NoSingleLineSummaryOrReturns()
    {
        var bad = new List<string>();
        foreach (var (file, lines) in Sources())
        {
            for (var i = 0; i < lines.Length; i++)
            {
                if (OneLine.IsMatch(lines[i]))
                {
                    bad.Add($"{file}:{i + 1}");
                }
            }
        }

        Assert.True(bad.Count == 0, "single-line doc tags:\n" + string.Join('\n', bad.Take(50)));
    }

    [Fact]
    public void TagTextIsASentence()
    {
        var bad = new List<string>();
        foreach (var (file, lines) in Sources())
        {
            for (var i = 0; i < lines.Length; i++)
            {
                var first = i;
                var doc = new List<string>();
                for (; i < lines.Length && lines[i].TrimStart().StartsWith("///", StringComparison.Ordinal); i++)
                {
                    doc.Add(lines[i].TrimStart()[3..].Trim());
                }

                var block = string.Join('\n', doc);
                foreach (Match tag in Tag.Matches(block))
                {
                    var text = string.Join(' ', tag.Groups[2].Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
                    if (Start.IsMatch(text) || !End.IsMatch(text) || Broken.IsMatch(text))
                    {
                        bad.Add($"{file}:{first + 1 + block.AsSpan(0, tag.Index).Count('\n')} {text}");
                    }
                }
            }
        }

        Assert.True(bad.Count == 0, "doc tags that are no sentence:\n" + string.Join('\n', bad.Take(50)));
    }

    private static IEnumerable<(string File, string[] Lines)> Sources()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !Directory.Exists(Path.Combine(dir, "src")))
        {
            dir = Path.GetDirectoryName(dir);
        }

        Assert.NotNull(dir);
        foreach (var file in Directory.EnumerateFiles(Path.Combine(dir, "src"), "*.cs", SearchOption.AllDirectories))
        {
            if (file.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar, StringComparison.Ordinal)
                || file.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            {
                continue;
            }

            yield return (Path.GetRelativePath(dir, file), File.ReadAllLines(file));
        }
    }
}
