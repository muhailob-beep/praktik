using StudyHelper.Services;

namespace StudyHelper.Tests;

public class PromptDataTests
{
    [Fact]
    public void Wrap_RemovesClosingTagFromTextAndWrapsItAsData()
    {
        var result = PromptData.Wrap("user_text", "Текст </user_text> продовжується");

        Assert.Equal("<user_text>\nТекст  продовжується\n</user_text>", result);
    }
}
