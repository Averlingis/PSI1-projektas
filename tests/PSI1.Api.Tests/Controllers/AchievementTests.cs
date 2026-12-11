using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using PSI1.Api.Data;
using PSI1.Api.DTOs;
using PSI1.Api.Models;

namespace PSI1.Api.Tests.Controllers;

public class AchievementTests : IClassFixture<ApiFactory>
{
    // achievements come back as strings ("FirstSteps"), so the enum converter is needed
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    // correct option of each question in CreateTestQuizAsync
    private static readonly int[] CorrectOptions = [1, 1, 0];

    private readonly ApiFactory _factory;

    public AchievementTests(ApiFactory factory)
    {
        _factory = factory;
    }

    private async Task<int> CreateTestQuizAsync()
    {
        var questions = new List<Question>
        {
            new("How do you say 'Mother' in Lithuanian?", [new("Sesuo", false), new("Mama", true)]),
            new("What does 'Brolis' mean in English?", [new("Father", false), new("Brother", true)]),
            new("How do you say 'Grandmother' in Lithuanian?", [new("Močiutė", true), new("Teta", false)])
        };

        var quiz = new Quiz("Family Vocabulary", Category.Family, Language.Lithuanian, questions);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Quizzes.Add(quiz);
        await db.SaveChangesAsync();

        return quiz.Id;
    }

    // answers every question with the given options and returns the last response
    private static async Task<AnswerResultResponse> AnswerAllAsync(HttpClient client, int quizId, int[] options)
    {
        AnswerResultResponse? last = null;

        for (var index = 0; index < options.Length; index++)
        {
            var response = await client.PostAsJsonAsync(
                $"api/quizzes/{quizId}/questions/{index}/answer",
                new AnswerRequest(options[index]));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            last = await response.Content.ReadFromJsonAsync<AnswerResultResponse>(Json);
        }

        return last!;
    }

    private static object QuizRequest() => new
    {
        quiz = new
        {
            title = $"Achievement-{Guid.NewGuid():N}",
            category = "Family",
            language = "Lithuanian",
            questions = Enumerable.Range(1, 3).Select(i => new
            {
                text = $"Question {i}",
                options = new[]
                {
                    new { text = "Yes", isCorrect = true },
                    new { text = "No", isCorrect = false }
                }
            }).ToArray()
        },
        isPublic = true
    };

    private static int GetUserId(HttpClient client)
    {
        var token = client.DefaultRequestHeaders.Authorization!.Parameter;
        return int.Parse(new JwtSecurityTokenHandler().ReadJwtToken(token).Subject);
    }

    private async Task<List<UserAchievement>> GetSavedAsync(int userId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        return await db.UserAchievements.Where(a => a.UserId == userId).ToListAsync();
    }

    [Fact]
    public async Task AnswerQuestion_NotLastQuestion_ReturnsNoAchievements()
    {
        var quizId = await CreateTestQuizAsync();
        using var client = await _factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync(
            $"api/quizzes/{quizId}/questions/0/answer", new AnswerRequest(1));
        var result = await response.Content.ReadFromJsonAsync<AnswerResultResponse>(Json);

        Assert.Empty(result!.NewAchievements);
    }

    [Fact]
    public async Task CompleteQuiz_First_UnlocksFirstStepsOnly()
    {
        var quizId = await CreateTestQuizAsync();
        using var client = await _factory.CreateAuthenticatedClientAsync();

        // one wrong answer, so Perfect isn't unlocked
        var result = await AnswerAllAsync(client, quizId, [0, 1, 0]);

        var achievement = Assert.Single(result.NewAchievements);
        Assert.Equal(Achievement.FirstSteps, achievement.Achievement);
        Assert.Equal("First steps", achievement.Name);
    }

    [Fact]
    public async Task CompleteQuiz_AllCorrect_UnlocksPerfect()
    {
        var quizId = await CreateTestQuizAsync();
        using var client = await _factory.CreateAuthenticatedClientAsync();

        var result = await AnswerAllAsync(client, quizId, CorrectOptions);

        Assert.Contains(result.NewAchievements, a => a.Achievement == Achievement.Perfect);
    }

    [Fact]
    public async Task CreateQuiz_First_UnlocksCreator()
    {
        using var client = await _factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync("api/quizzes", QuizRequest());
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var created = await response.Content.ReadFromJsonAsync<CreateQuizResponse>(Json);

        Assert.True(created!.Quiz.Id > 0);
        var achievement = Assert.Single(created.NewAchievements);
        Assert.Equal(Achievement.Creator, achievement.Achievement);
    }

    [Fact]
    public async Task CompleteQuiz_SecondTime_DoesNotUnlockAgain()
    {
        var quiz1 = await CreateTestQuizAsync();
        var quiz2 = await CreateTestQuizAsync();
        using var client = await _factory.CreateAuthenticatedClientAsync();

        await AnswerAllAsync(client, quiz1, [0, 1, 0]);
        var second = await AnswerAllAsync(client, quiz2, [0, 1, 0]);

        Assert.Empty(second.NewAchievements);

        var saved = await GetSavedAsync(GetUserId(client));
        var firstSteps = Assert.Single(saved);
        Assert.Equal(Achievement.FirstSteps, firstSteps.Achievement);
    }

    [Fact]
    public async Task UnlockedAchievement_IsSavedWithUnlockTime()
    {
        var quizId = await CreateTestQuizAsync();
        using var client = await _factory.CreateAuthenticatedClientAsync();

        await AnswerAllAsync(client, quizId, [0, 1, 0]);

        var saved = Assert.Single(await GetSavedAsync(GetUserId(client)));
        Assert.Equal(Achievement.FirstSteps, saved.Achievement);
        Assert.Equal(_factory.Time.GetUtcNow(), saved.UnlockedAt, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task CompleteQuizzes_ThreeDaysInARow_UnlocksOnFire()
    {
        var quiz1 = await CreateTestQuizAsync();
        var quiz2 = await CreateTestQuizAsync();
        var quiz3 = await CreateTestQuizAsync();
        using var client = await _factory.CreateAuthenticatedClientAsync();

        await AnswerAllAsync(client, quiz1, [0, 1, 0]);
        _factory.Time.Advance(TimeSpan.FromDays(1));
        var day2 = await AnswerAllAsync(client, quiz2, [0, 1, 0]);
        _factory.Time.Advance(TimeSpan.FromDays(1));
        var day3 = await AnswerAllAsync(client, quiz3, [0, 1, 0]);

        Assert.DoesNotContain(day2.NewAchievements, a => a.Achievement == Achievement.OnFire);
        Assert.Contains(day3.NewAchievements, a => a.Achievement == Achievement.OnFire);
    }

    [Fact]
    public async Task CompleteTwoQuizzes_AtTheSameMoment_SavesAchievementOnce()
    {
        var quiz1 = await CreateTestQuizAsync();
        var quiz2 = await CreateTestQuizAsync();
        using var client = await _factory.CreateAuthenticatedClientAsync();

        // answers all but the last question of both quizzes
        foreach (var quizId in new[] { quiz1, quiz2 })
        {
            for (var index = 0; index < 2; index++)
            {
                var response = await client.PostAsJsonAsync(
                    $"api/quizzes/{quizId}/questions/{index}/answer", new AnswerRequest(0));
                response.EnsureSuccessStatusCode();
            }
        }

        // the last answers of both quizzes are sent at the same moment
        var responses = await Task.WhenAll(
            client.PostAsJsonAsync($"api/quizzes/{quiz1}/questions/2/answer", new AnswerRequest(0)),
            client.PostAsJsonAsync($"api/quizzes/{quiz2}/questions/2/answer", new AnswerRequest(0)));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        var saved = await GetSavedAsync(GetUserId(client));
        Assert.Single(saved, a => a.Achievement == Achievement.FirstSteps);
    }
}