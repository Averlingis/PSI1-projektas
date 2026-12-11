using PSI1.Api.Models;

namespace PSI1.Api.Extensions;

public static class QuizAccessExtensions
{
    // The quizzes a user can see: every public quiz and their own private ones.
    // It extends IQueryable, so the filter runs in the database.
    public static IQueryable<Quiz> AccessibleBy(this IQueryable<Quiz> quizzes, int userId)
    {
        return quizzes.Where(q => q.IsPublic || q.OwnerId == userId);
    }
}
