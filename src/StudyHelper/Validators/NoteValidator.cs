using StudyHelper.Models;

namespace StudyHelper.Validators;

public static class NoteValidator
{
    public static bool IsValid(Note note) => GetValidationErrors(note).Count == 0;

    public static Dictionary<string, string[]> GetValidationErrors(Note note)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(note.Title))
        {
            errors[nameof(note.Title)] = ["Title is required."];
            return errors;
        }

        if (note.Text.Trim().Length < 10)
        {
            errors[nameof(note.Text)] = ["Text must be at least 10 characters long after trimming whitespace."];
        }

        return errors;
    }
}
