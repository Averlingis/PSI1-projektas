using PSI1.Api.Extensions;

namespace PSI1.Api.Models;

public class Question
{
    public const int MinOptions = 2;
    public const int MaxOptions = 8;
    public const int MaxQuestionTextLength = 200;

    private readonly List<AnswerOptionRow> optionRows = [];

    public int Id { get; private set; }
    public string QuestionText { get; private set; }
    // Rows get increasing ids in the order they are saved, so ordering by id keeps the options in their original order.
    public IReadOnlyList<AnswerOption> Options => optionRows
        .OrderBy(row => row.Id)
        .Select(row => new AnswerOption(row.OptionText, row.IsCorrect))
        .ToList();
    public int Position { get; private set; }

    // Used by EF Core when it loads a row, so loading skips the checks in the public constructor.
    private Question()
    {
        QuestionText = string.Empty;
    }

    public Question(string questionText, List<AnswerOption> options)
    {
        if (string.IsNullOrWhiteSpace(questionText))
        {
            throw new ArgumentException("Question text is required.", nameof(questionText));
        }

        if (questionText.Length > MaxQuestionTextLength)
        {
            throw new ArgumentException($"Max question text length is {MaxQuestionTextLength} symbols.", nameof(questionText));
        }

        ArgumentNullException.ThrowIfNull(options);

        if (options.Count < MinOptions || options.Count > MaxOptions)
        {
            throw new ArgumentException(
                $"A question must have between {MinOptions} and {MaxOptions} options.", nameof(options));
        }

        // A struct can be created without its constructor (default or new AnswerOption()), so the text is checked again here.
        foreach (var option in options)
        {
            if (string.IsNullOrWhiteSpace(option.OptionText))
            {
                throw new ArgumentException("Every option must have text.", nameof(options));
            }
        }

        // Options are duplicates when they match ignoring case and surrounding spaces.
        // Differences in inner spaces, look-alike letters from other alphabets and invisible characters are not detected.
        if (options.Select(o => o.OptionText.ToLowerTrimmed()).Distinct().Count() != options.Count)
        {
            throw new ArgumentException("Answer options must have unique text.", nameof(options));
        }

        if (options.Count(option => option.IsCorrect) != 1)
        {
            throw new ArgumentException("Exactly one option must be marked as correct.", nameof(options));
        }

        QuestionText = questionText;
        optionRows.AddRange(options.Select(option => new AnswerOptionRow(option.OptionText, option.IsCorrect)));
    }

    // Only Quiz sets the position, from the question's place in its list.
    internal void AssignPosition(int position)
    {
        Position = position;
    }
}
