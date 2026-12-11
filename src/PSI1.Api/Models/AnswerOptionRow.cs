namespace PSI1.Api.Models;

// The database row of an AnswerOption. It is created only from an already validated option, so it doesn't check anything itself.
public class AnswerOptionRow
{
    public int Id { get; private set; }
    public string OptionText { get; private set; }
    public bool IsCorrect { get; private set; }

    // Used by EF Core when it loads a row.
    private AnswerOptionRow()
    {
        OptionText = string.Empty;
    }

    public AnswerOptionRow(string optionText, bool isCorrect)
    {
        OptionText = optionText;
        IsCorrect = isCorrect;
    }
}
