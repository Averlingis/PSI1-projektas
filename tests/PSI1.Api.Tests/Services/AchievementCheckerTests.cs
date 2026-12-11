using PSI1.Api.Models;
using PSI1.Api.Services;

namespace PSI1.Api.Tests.Services;

public class AchievementCheckerTests
{
    private static readonly AchievementStats Empty = new(
        CompletedQuizzes: 0,
        HasPerfectQuiz: false,
        CurrentStreak: 0,
        CreatedQuizzes: 0);

    private readonly AchievementChecker _checker = new();

    private void AssertMeets(Achievement achievement, AchievementStats stats, bool expected)
    {
        Assert.Equal(expected, _checker.Check(stats).Contains(achievement));
    }

    [Fact]
    public void Check_EmptyStats_ReturnsNoAchievements()
    {
        Assert.Empty(_checker.Check(Empty));
    }

    [Fact]
    public void Check_EverythingMet_ReturnsEveryAchievement()
    {
        var stats = new AchievementStats(
            CompletedQuizzes: AchievementChecker.GettingStartedQuizzes,
            HasPerfectQuiz: true,
            CurrentStreak: AchievementChecker.WeekWarriorStreak,
            CreatedQuizzes: 1);

        Assert.Equal(Enum.GetValues<Achievement>().Order(), _checker.Check(stats).Order());
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void Check_FirstSteps_NeedsOneCompletedQuiz(int completed, bool expected)
    {
        AssertMeets(Achievement.FirstSteps, Empty with { CompletedQuizzes = completed }, expected);
    }

    [Theory]
    [InlineData(9, false)]
    [InlineData(10, true)]
    public void Check_GettingStarted_NeedsTenCompletedQuizzes(int completed, bool expected)
    {
        AssertMeets(Achievement.GettingStarted, Empty with { CompletedQuizzes = completed }, expected);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void Check_Perfect_NeedsPerfectQuiz(bool hasPerfectQuiz, bool expected)
    {
        AssertMeets(Achievement.Perfect, Empty with { HasPerfectQuiz = hasPerfectQuiz }, expected);
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void Check_OnFire_NeedsThreeDayStreak(int streak, bool expected)
    {
        AssertMeets(Achievement.OnFire, Empty with { CurrentStreak = streak }, expected);
    }

    [Theory]
    [InlineData(6, false)]
    [InlineData(7, true)]
    public void Check_WeekWarrior_NeedsSevenDayStreak(int streak, bool expected)
    {
        AssertMeets(Achievement.WeekWarrior, Empty with { CurrentStreak = streak }, expected);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void Check_Creator_NeedsOneCreatedQuiz(int created, bool expected)
    {
        AssertMeets(Achievement.Creator, Empty with { CreatedQuizzes = created }, expected);
    }

    [Fact]
    public void Definitions_HaveEveryAchievementOnce()
    {
        var defined = _checker.Definitions.Select(d => d.Achievement).Order();

        Assert.Equal(Enum.GetValues<Achievement>().Order(), defined);
    }

    [Fact]
    public void Definitions_HaveNameAndRequirement()
    {
        Assert.All(_checker.Definitions, d =>
        {
            Assert.False(string.IsNullOrWhiteSpace(d.Name));
            Assert.False(string.IsNullOrWhiteSpace(d.Requirement));
        });
    }
}
