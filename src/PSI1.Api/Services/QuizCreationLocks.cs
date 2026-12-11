using System.Collections.Concurrent;

using PSI1.Api.Models;

namespace PSI1.Api.Services;

// Keeps one lock per category and language, so the duplicate check and the save
// in CreateQuiz run one at a time only for quizzes that could be duplicates.
// SemaphoreSlim is used because the code inside awaits the database, and lock doesn't allow await.
// See Docs/adr/0002-duplicate-quiz-lock.md.
public class QuizCreationLocks
{
    private readonly ConcurrentDictionary<(Category, Language), SemaphoreSlim> _locks = new();

    public SemaphoreSlim Get(Category category, Language language) =>
        _locks.GetOrAdd((category, language), _ => new SemaphoreSlim(1, 1));
}
