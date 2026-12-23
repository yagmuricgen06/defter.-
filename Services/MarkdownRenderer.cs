using Markdig;

namespace DefterMvc.Services;

public static class MarkdownRenderer
{
    // DisableHtml: yazıya elle eklenen ham HTML/script çalışmasın.
    private static readonly MarkdownPipeline Pipeline =
        new MarkdownPipelineBuilder().UseAdvancedExtensions().DisableHtml().Build();

    public static string ToHtml(string? markdown) => Markdown.ToHtml(markdown ?? "", Pipeline);

    public static string Excerpt(string? markdown, int max)
    {
        var text = Markdown.ToPlainText(markdown ?? "", Pipeline)
            .Replace("\r", " ").Replace("\n", " ").Trim();
        return text.Length > max ? text[..max].TrimEnd() + "…" : text;
    }
}
