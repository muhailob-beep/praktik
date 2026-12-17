using System.ComponentModel;

namespace StudyHelper.Models;

public sealed class QuestionsResult
{
    [Description("Exactly 5 control questions about the note")]
    public List<string> Questions { get; set; } = new();
}
