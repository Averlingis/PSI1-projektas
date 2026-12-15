namespace PSI1.Api.Models;

// One answered question of a QuizScore, saved as its own database row.
public class QuestionAnswer
{
    public int Id { get; private set; }
    public int QuizScoreId { get; private set; }
    public int QuestionIndex { get; private set; }
    public bool IsCorrect { get; private set; }

    // Used by EF Core when it loads a row, so loading skips the checks in the public constructor.
    private QuestionAnswer()
    {
    }

    public QuestionAnswer(int questionIndex, bool isCorrect)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(questionIndex);

        QuestionIndex = questionIndex;
        IsCorrect = isCorrect;
    }
}
