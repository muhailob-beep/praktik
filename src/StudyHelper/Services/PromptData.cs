namespace StudyHelper.Services;

public static class PromptData
{
    public static string Wrap(string tag, string text)
    {
        var closingTag = $"</{tag}>";
        var safeText = text.Replace(closingTag, string.Empty, StringComparison.OrdinalIgnoreCase);
        return $"<{tag}>\n{safeText}\n</{tag}>";
    }
}
