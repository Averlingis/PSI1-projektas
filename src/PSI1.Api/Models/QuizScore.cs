namespace PSI1.Api.Models;

// One user's answers to one quiz. The quiz is completed when every question has an answer.
public class QuizScore
{
    private readonly List<QuestionAnswer> answerRows = [];

    public int Id { get; private set; }
    public int UserId { get; private set; }
    public int QuizId { get; private set; }

    public IReadOnlyDictionary<int, bool> Answers => answerRows.ToDictionary(a => a.QuestionIndex, a => a.IsCorrect);

    // Used by EF Core when it loads a row, so loading skips the checks in the public constructor.
    private QuizScore()
    {
    }

    public QuizScore(int userId, int quizId)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(userId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quizId);

        UserId = userId;
        QuizId = quizId;
    }

    public void RecordAnswer(int questionIndex, bool isCorrect)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(questionIndex);

        if (answerRows.Any(a => a.QuestionIndex == questionIndex))
        {
            throw new InvalidOperationException($"Question {questionIndex} has already been answered.");
        }

        answerRows.Add(new QuestionAnswer(questionIndex, isCorrect));
    }

    // The first question without an answer, or null when every question is answered.
    public int? GetFirstUnansweredIndex(int questionCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(questionCount);

        var answeredIndexes = answerRows.Select(a => a.QuestionIndex).ToHashSet();

        for (var index = 0; index < questionCount; index++)
        {
            if (!answeredIndexes.Contains(index))
            {
                return index;
            }
        }

        return null;
    }

    // Answer ids grow over time, so the highest id is the latest answer.
    // Converting the ids to int? makes Max return null instead of throwing when nothing is answered yet.
    public int? GetLatestAnswerId()
    {
        return answerRows.Select(a => (int?)a.Id).Max();
    }
}
