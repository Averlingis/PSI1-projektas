using PSI1.Api.Extensions;

namespace PSI1.Api.Models;

public class Quiz : IEquatable<Quiz>
{
    public const int MaxTitleLength = 100;
    public const int MaxDescriptionLength = 500;
    public const int MinQuestions = 3;
    public const int MaxQuestions = 100;

    private readonly List<Question> questions = [];

    public int Id { get; private set; }
    public string Title { get; private set; }
    public string? Description { get; private set; }
    public Category Category { get; private set; }
    public Language Language { get; private set; }
    public int? OwnerId { get; private set; }
    public bool IsPublic { get; private set; }
    public IReadOnlyList<Question> Questions => questions.OrderBy(q => q.Position).ToList();

    // Used by EF Core when it loads a row, so loading skips the checks in the public constructor.
    private Quiz()
    {
        Title = string.Empty;
    }

    public Quiz(
        string title,
        Category category,
        Language language,
        List<Question> questions,
        string? description = null,
        int? ownerId = null,
        bool isPublic = true)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException("Quiz title is required.", nameof(title));
        }

        if (title.Length > MaxTitleLength)
        {
            throw new ArgumentException($"Max title length is {MaxTitleLength} symbols.", nameof(title));
        }

        if (description is not null && description.Length > MaxDescriptionLength)
        {
            throw new ArgumentException($"Max description length is {MaxDescriptionLength} symbols.", nameof(description));
        }

        ArgumentNullException.ThrowIfNull(questions);

        foreach (var question in questions)
        {
            if (question is null)
            {
                throw new ArgumentException("Questions cannot contain null items.", nameof(questions));
            }
        }

        if (questions.Count < MinQuestions || questions.Count > MaxQuestions)
        {
            throw new ArgumentException(
                $"A quiz must have between {MinQuestions} and {MaxQuestions} questions.", nameof(questions));
        }

        if (ownerId < 1)
        {
            throw new ArgumentException("Owner id must be positive.", nameof(ownerId));
        }
        
        if (ownerId is null && !isPublic)
        {
            throw new ArgumentException("A quiz with no owner must be public.", nameof(isPublic));
        }

        Title = title;
        Description = description;
        Category = category;
        Language = language;
        OwnerId = ownerId;
        IsPublic = isPublic;
        this.questions = [.. questions];

        // The database doesn't keep the list order, so each question stores its own position.
        for (var i = 0; i < this.questions.Count; i++)
        {
            this.questions[i].AssignPosition(i);
        }
    }

    // Quizzes with the same title (ignoring case and surrounding spaces), category and language are duplicates.
    public bool Equals(Quiz? other)
    {
        return other is not null
            && Title.ToLowerTrimmed() == other.Title.ToLowerTrimmed()
            && Category == other.Category
            && Language == other.Language;
    }

    public override bool Equals(object? obj)
    {
        return Equals(obj as Quiz);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(Title.ToLowerTrimmed(), Category, Language);
    }
}