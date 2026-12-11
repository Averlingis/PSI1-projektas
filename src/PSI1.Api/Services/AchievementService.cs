using Microsoft.EntityFrameworkCore;

using Npgsql;

using PSI1.Api.Data;
using PSI1.Api.DTOs;
using PSI1.Api.Models;

namespace PSI1.Api.Services;

// Collects the user's numbers from the database, checks them with AchievementChecker
// and saves the achievements the user doesn't have yet.
public class AchievementService
{
    private readonly AppDbContext _db;
    private readonly AchievementChecker _checker;
    private readonly TimeProvider _timeProvider;

    public AchievementService(AppDbContext db, AchievementChecker checker, TimeProvider timeProvider)
    {
        _db = db;
        _checker = checker;
        _timeProvider = timeProvider;
    }

    // Returns only the achievements unlocked by this call.
    public async Task<List<AchievementDefinition>> UnlockNewAsync(int userId)
    {
        var stats = await CollectStatsAsync(userId);
        var met = _checker.Check(stats);

        var alreadyUnlocked = await _db.UserAchievements
            .Where(a => a.UserId == userId)
            .Select(a => a.Achievement)
            .ToListAsync();

        var newOnes = met.Except(alreadyUnlocked).ToList();
        if (newOnes.Count == 0)
        {
            return [];
        }

        var now = _timeProvider.GetUtcNow();
        foreach (var achievement in newOnes)
        {
            _db.UserAchievements.Add(new UserAchievement(userId, achievement, now));
        }

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Another request saved these achievements at the same moment. That request reports them, so this one reports nothing.
            // The unsaved rows are detached, so a later SaveChangesAsync in the same request doesn't try to save them again.
            foreach (var entry in _db.ChangeTracker.Entries<UserAchievement>().Where(e => e.State == EntityState.Added))
            {
                entry.State = EntityState.Detached;
            }

            return [];
        }

        return _checker.Definitions
            .Where(d => newOnes.Contains(d.Achievement))
            .ToList();
    }

    private async Task<AchievementStats> CollectStatsAsync(int userId)
    {
        // The user's scores with their answers.
        var scores = await _db.QuizScores
            .AsNoTracking()
            .Where(s => s.UserId == userId)
            .ToListAsync();

        var quizIds = scores.Select(s => s.QuizId).ToList();

        var questionCounts = await _db.Quizzes
            .AsNoTracking()
            .Where(q => quizIds.Contains(q.Id))
            .Select(q => new
            {
                q.Id,
                // Questions isn't mapped, so the count goes through the private questions field.
                QuestionCount = EF.Property<ICollection<Question>>(q, "questions").Count
            })
            .ToDictionaryAsync(q => q.Id, q => q.QuestionCount);

        // A quiz is completed when every question has an answer.
        var completed = scores
            .Where(s => questionCounts.TryGetValue(s.QuizId, out var count)
                && s.GetFirstUnansweredIndex(count) is null)
            .ToList();

        var user = await _db.Users.FirstAsync(u => u.Id == userId);
        var today = DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime);

        var createdQuizzes = await _db.Quizzes
            .IgnoreAutoIncludes()
            .CountAsync(q => q.OwnerId == userId);

        return new AchievementStats(
            CompletedQuizzes: completed.Count,
            HasPerfectQuiz: completed.Any(s => s.Answers.Values.All(isCorrect => isCorrect)),
            CurrentStreak: user.GetCurrentStreak(today),
            CreatedQuizzes: createdQuizzes);
    }
}
