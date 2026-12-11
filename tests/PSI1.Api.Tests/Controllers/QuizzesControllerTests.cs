using System.Diagnostics.Metrics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;

using PSI1.Api.Data;
using PSI1.Api.DTOs;
using PSI1.Api.Models;
using PSI1.Api.Services;

namespace PSI1.Api.Tests.Controllers;

public class QuizzesControllerTests : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };
    
    // The correct option of each question in ApiFactory.CreateQuizAsync.
    private static readonly int[] CorrectOptions = [1, 1, 0];

    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    public QuizzesControllerTests(ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    // ---------- GET api/quizzes{quizId}/questions/{index} ----------

    [Fact]
    public async Task GetQuestion_OwnerCanAccessPrivateQuiz_ReturnsOk()
    {
        using var ownerClient = await _factory.CreateAuthenticatedClientAsync();

        var quizId = await _factory.CreateQuizAsync(
            ownerId: ApiFactory.GetUserId(ownerClient),
            isPublic: false);

        var response = await ownerClient.GetAsync(
            $"api/quizzes/{quizId}/questions/0");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData(0, "How do you say 'Mother' in Lithuanian?", new string[] { "Sesuo", "Mama", "Močiutė" })]
    [InlineData(1, "What does 'Brolis' mean in English?", new string[] { "Father", "Brother", "Uncle" })]
    public async Task GetQuestion_ValidIndex_ReturnsQuestionWithoutCorrectAnswer(
        int index, string expectedText, string[] expectedOptions)
    {
        var quizId = await _factory.CreateQuizAsync();
        using var client = await _factory.CreateAuthenticatedClientAsync();

        var response = await client.GetAsync(
            $"api/quizzes/{quizId}/questions/{index}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var question = await response.Content.ReadFromJsonAsync<QuestionPlayResponse>();

        Assert.NotNull(question);
        Assert.Equal(index, question.Position);
        Assert.Equal(expectedText, question.QuestionText);
        Assert.Equal(expectedOptions, question.Options);

        var json = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("isCorrect", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetQuestion_OtherUsersPrivateQuiz_ReturnsNotFound()
    {
        using var ownerClient = await _factory.CreateAuthenticatedClientAsync();
        using var otherClient = await _factory.CreateAuthenticatedClientAsync();

        var quizId = await _factory.CreateQuizAsync(
            ownerId: ApiFactory.GetUserId(ownerClient),
            isPublic: false);

        var response = await otherClient.GetAsync(
            $"api/quizzes/{quizId}/questions/0");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    [InlineData(100)]
    public async Task GetQuestion_InvalidIndex_ReturnsNotFound(int index)
    {
        var quizId = await _factory.CreateQuizAsync();
        using var client = await _factory.CreateAuthenticatedClientAsync();

        var response = await client.GetAsync(
            $"api/quizzes/{quizId}/questions/{index}"
        );

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetQuestion_WithoutToken_ReturnsUnauthorized()
    {
        var quizId = await _factory.CreateQuizAsync();

        var response = await _client.GetAsync(
            $"api/quizzes/{quizId}/questions/0"
        );

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ---------- GET api/quizzes
    private async Task SeedAsync(string title, Category category, Language language, int? ownerId = null, bool isPublic = true)
    {

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var questions = Enumerable.Range(0, 3)
            .Select(i => new Question($"Q{i}", [new AnswerOption("A", true), new AnswerOption("B", false)]))
            .ToList();

        db.Quizzes.Add(new Quiz(title, category, language, questions, ownerId: ownerId, isPublic: isPublic));
        await db.SaveChangesAsync();
    }

    private async Task<Seeded> SeedMatrixAsync()
    {
        var tag = Guid.NewGuid().ToString("N")[..6];
        var seeded = new Seeded(
            FoodItalian: $"FoodItalian-{tag}",
            FoodLithuanian: $"FoodLithuanian-{tag}",
            TravelItalian: $"TravelItalian-{tag}",
            TravelLithuanian: $"TravelLithuanian-{tag}");

        await SeedAsync(seeded.FoodItalian, Category.Food, Language.Italian);
        await SeedAsync(seeded.FoodLithuanian, Category.Food, Language.Lithuanian);
        await SeedAsync(seeded.TravelItalian, Category.Travel, Language.Italian);
        await SeedAsync(seeded.TravelLithuanian, Category.Travel, Language.Lithuanian);
        return seeded;
    }

    private record Seeded(string FoodItalian, string FoodLithuanian, string TravelItalian, string TravelLithuanian);

    private async Task<List<QuizSummaryResponse>> GetQuizzesAsync(string url, HttpClient? client = null)
    {
        var response = await (client ?? _client).GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<List<QuizSummaryResponse>>(Json))!;
    }

    [Fact]
    public async Task GetAll_WithoutToken_ReturnsOk()
    {
        var response = await _client.GetAsync("api/quizzes");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task GetAll_NoFilters_ReturnsAllPublicQuizzes()
    {
        var seeded = await SeedMatrixAsync();

        var quizzes = await GetQuizzesAsync("api/quizzes");

        var titles = quizzes.Select(q => q.Title).ToList();
        Assert.Contains(seeded.FoodItalian, titles);
        Assert.Contains(seeded.FoodLithuanian, titles);
        Assert.Contains(seeded.TravelItalian, titles);
        Assert.Contains(seeded.TravelLithuanian, titles);
    }

    [Fact]
    public async Task GetAll_FilterByCategory_ReturnsOnlyThatCategory()
    {
        var seeded = await SeedMatrixAsync();

        var quizzes = await GetQuizzesAsync("api/quizzes?category=Food");

        Assert.All(quizzes, q => Assert.Equal(Category.Food, q.Category));
        var titles = quizzes.Select(q => q.Title).ToList();
        Assert.Contains(seeded.FoodItalian, titles);
        Assert.Contains(seeded.FoodLithuanian, titles);
        Assert.DoesNotContain(seeded.TravelItalian, titles);
        Assert.DoesNotContain(seeded.TravelLithuanian, titles);
    }

    [Fact]
    public async Task GetAll_FilterByLanguage_ReturnsOnlyThatLanguage()
    {
        var seeded = await SeedMatrixAsync();

        var quizzes = await GetQuizzesAsync("api/quizzes?language=Italian");

        Assert.All(quizzes, q => Assert.Equal(Language.Italian, q.Language));
        var titles = quizzes.Select(q => q.Title).ToList();
        Assert.Contains(seeded.FoodItalian, titles);
        Assert.Contains(seeded.TravelItalian, titles);
        Assert.DoesNotContain(seeded.FoodLithuanian, titles);
        Assert.DoesNotContain(seeded.TravelLithuanian, titles);
    }

    [Fact]
    public async Task GetAll_FilterByCategoryAndLanguage_ReturnsOnlyBothMatching()
    {
        var seeded = await SeedMatrixAsync();

        var quizzes = await GetQuizzesAsync("api/quizzes?category=Food&language=Italian");

        Assert.All(quizzes, q =>
        {
            Assert.Equal(Category.Food, q.Category);
            Assert.Equal(Language.Italian, q.Language);
        });
        var titles = quizzes.Select(q => q.Title).ToList();
        Assert.Contains(seeded.FoodItalian, titles);
        Assert.DoesNotContain(seeded.FoodLithuanian, titles);
        Assert.DoesNotContain(seeded.TravelItalian, titles);
        Assert.DoesNotContain(seeded.TravelLithuanian, titles);
    }

    [Fact]
    public async Task GetAll_FilterIsCaseInsensitive()
    {
        var seeded = await SeedMatrixAsync();

        var quizzes = await GetQuizzesAsync("api/quizzes?category=food");

        Assert.Contains(quizzes, q => q.Title == seeded.FoodItalian);
        Assert.All(quizzes, q => Assert.Equal(Category.Food, q.Category));
    }

    [Theory]
    [InlineData("api/quizzes?category=Movies")]
    [InlineData("api/quizzes?language=French")]
    [InlineData("api/quizzes?category=999")]
    [InlineData("api/quizzes?language=999")]
    public async Task GetAll_UnknownFilterValue_ReturnsBadRequest(string url)
    {
        var response = await _client.GetAsync(url);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GetAll_PrivateQuiz_IsNotReturned()
    {
        using var client = await _factory.CreateAuthenticatedClientAsync();
        var title = $"Private-{Guid.NewGuid():N}";
        await SeedAsync(title, Category.Food, Language.Italian, ApiFactory.GetUserId(client), isPublic: false);

        var quizzes = await GetQuizzesAsync("api/quizzes");

        Assert.DoesNotContain(quizzes, q => q.Title == title);
    }

    [Fact]
    public async Task GetAll_PublicQuizWithOwner_IsReturned()
    {
        using var client = await _factory.CreateAuthenticatedClientAsync();
        var title = $"Public-{Guid.NewGuid():N}";
        await SeedAsync(title, Category.Food, Language.Italian, ApiFactory.GetUserId(client), isPublic: true);

        var quizzes = await GetQuizzesAsync("api/quizzes");

        Assert.Contains(quizzes, q => q.Title == title && q.IsPublic);
    }

    // ---------- GET api/quizzes/mine ----------

    [Fact]
    public async Task GetMyQuizzes_PublicAndPrivateQuizzes_ReturnsBoth()
    {
        using var client = await _factory.CreateAuthenticatedClientAsync();
        var publicTitle = $"Public-{Guid.NewGuid():N}";
        var privateTitle = $"Private-{Guid.NewGuid():N}";

        await SeedAsync(publicTitle, Category.Food, Language.Italian, ApiFactory.GetUserId(client), isPublic: true);
        await SeedAsync(privateTitle, Category.Food, Language.Italian, ApiFactory.GetUserId(client), isPublic: false);

        var quizzes = await GetQuizzesAsync("api/quizzes/mine", client);

        Assert.Equal(2, quizzes.Count);
        Assert.Contains(quizzes, q => q.Title == publicTitle && q.IsPublic);
        Assert.Contains(quizzes, q => q.Title == privateTitle && !q.IsPublic);
    }

    [Fact]
    public async Task GetMyQuizzes_OtherUsersAndSeedQuizzes_AreNotReturned()
    {
        using var client1 = await _factory.CreateAuthenticatedClientAsync();
        using var client2 = await _factory.CreateAuthenticatedClientAsync();

        var myTitle = $"Mine-{Guid.NewGuid():N}";

        await SeedAsync(myTitle, Category.Food, Language.Italian, ApiFactory.GetUserId(client1));
        await SeedAsync($"Other-{Guid.NewGuid():N}", Category.Food, Language.Italian, ApiFactory.GetUserId(client2));

        // a quiz with no owner, like the seed quizzes
        await SeedAsync($"Seed-{Guid.NewGuid():N}", Category.Food, Language.Italian);

        var quizzes = await GetQuizzesAsync("api/quizzes/mine", client1);

        var quiz = Assert.Single(quizzes);
        Assert.Equal(myTitle, quiz.Title);
    }

    [Fact]
    public async Task GetMyQuizzes_CategoryFilter_ReturnsMatchingQuizzes()
    {
        using var client = await _factory.CreateAuthenticatedClientAsync();

        var foodTitle = $"Food-{Guid.NewGuid():N}";

        await SeedAsync(foodTitle, Category.Food, Language.Italian, ApiFactory.GetUserId(client));
        await SeedAsync($"Travel-{Guid.NewGuid():N}", Category.Travel, Language.Italian, ApiFactory.GetUserId(client));

        var quizzes = await GetQuizzesAsync("api/quizzes/mine?category=Food", client);

        var quiz = Assert.Single(quizzes);
        Assert.Equal(foodTitle, quiz.Title);
    }

    [Fact]
    public async Task GetMyQuizzes_WithoutToken_ReturnsUnauthorized()
    {
        var response = await _client.GetAsync("api/quizzes/mine");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ---------- POST api/quizzes/{quizId}/questions/{index}/answer ----------

    [Theory]
    [InlineData(1, true)]
    [InlineData(0, false)]
    [InlineData(2, false)]
    public async Task AnswerQuestion_SelectedOption_ReturnsCorrectnessAndCorrectText(int selectedOptionIndex, bool expectedIsCorrect)
    {
        var quizId = await _factory.CreateQuizAsync();
        using var client = await _factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync(
            $"api/quizzes/{quizId}/questions/0/answer",
            new AnswerRequest(selectedOptionIndex));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<AnswerResultResponse>();

        Assert.NotNull(result);
        Assert.Equal(expectedIsCorrect, result.IsCorrect);
        Assert.Equal("Mama", result.CorrectOptionText);
    }

    [Fact]
    public async Task AnswerQuestion_TwoQuestions_UsesSingleQuizScore()
    {
        var quizId = await _factory.CreateQuizAsync();
        using var client = await _factory.CreateAuthenticatedClientAsync();

        await client.PostAsJsonAsync($"api/quizzes/{quizId}/questions/0/answer", new AnswerRequest(1));
        await client.PostAsJsonAsync($"api/quizzes/{quizId}/questions/1/answer", new AnswerRequest(0));

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var scores = await db.QuizScores
            .Where(s => s.QuizId == quizId)
            .ToListAsync();

        var score = Assert.Single(scores);
        Assert.Equal(2, score.Answers.Count);
        Assert.True(score.Answers[0]);
        Assert.False(score.Answers[1]);
    }

    [Fact]
    public async Task AnswerQuestion_SameQuestionTwice_ReturnsConflict()
    {
        var quizId = await _factory.CreateQuizAsync();
        using var client = await _factory.CreateAuthenticatedClientAsync();

        var response1 = await client.PostAsJsonAsync($"api/quizzes/{quizId}/questions/0/answer", new AnswerRequest(1));
        var response2 = await client.PostAsJsonAsync($"api/quizzes/{quizId}/questions/0/answer", new AnswerRequest(0));

        Assert.Equal(HttpStatusCode.OK, response1.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, response2.StatusCode);
    }

    [Fact]
    public async Task AnswerQuestion_SameQuestionTwice_KeepsFirstAnswer()
    {
        var quizId = await _factory.CreateQuizAsync();
        using var client = await _factory.CreateAuthenticatedClientAsync();

        await client.PostAsJsonAsync($"api/quizzes/{quizId}/questions/0/answer", new AnswerRequest(1));
        await client.PostAsJsonAsync($"api/quizzes/{quizId}/questions/0/answer", new AnswerRequest(0));

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var scores = await db.QuizScores
            .Where(s => s.QuizId == quizId)
            .ToListAsync();

        var score = Assert.Single(scores);
        var answer = Assert.Single(score.Answers);

        Assert.Equal(0, answer.Key);
        Assert.True(answer.Value);
    }

    [Fact]
    public async Task AnswerQuestion_WithoutToken_ReturnsUnauthorized()
    {
        var quizId = await _factory.CreateQuizAsync();

        var response = await _client.PostAsJsonAsync($"api/quizzes/{quizId}/questions/0/answer", new AnswerRequest(1));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task AnswerQuestion_NonexistentQuiz_ReturnsNotFound()
    {
        using var client = await _factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync("api/quizzes/12345678/questions/0/answer", new AnswerRequest(1));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task AnswerQuestion_OtherUsersPrivateQuiz_ReturnsNotFound()
    {
        using var ownerClient = await _factory.CreateAuthenticatedClientAsync();
        using var otherClient = await _factory.CreateAuthenticatedClientAsync();

        var quizId = await _factory.CreateQuizAsync(
            ownerId: ApiFactory.GetUserId(ownerClient),
            isPublic: false);

        var response = await otherClient.PostAsJsonAsync(
            $"api/quizzes/{quizId}/questions/0/answer",
            new AnswerRequest(1));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task AnswerQuestion_OwnerCanPlayPrivateQuiz_ReturnsOk()
    {
        using var ownerClient = await _factory.CreateAuthenticatedClientAsync();

        var quizId = await _factory.CreateQuizAsync(
            ownerId: ApiFactory.GetUserId(ownerClient),
            isPublic: false);

        var response = await ownerClient.PostAsJsonAsync(
            $"api/quizzes/{quizId}/questions/0/answer",
            new AnswerRequest(1));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<AnswerResultResponse>();

        Assert.NotNull(result);
        Assert.True(result.IsCorrect);
        Assert.Equal("Mama", result.CorrectOptionText);
    }

    [Fact]
    public async Task AnswerQuestion_OtherUsersPublicQuiz_ReturnsOk()
    {
        using var ownerClient = await _factory.CreateAuthenticatedClientAsync();
        using var otherClient = await _factory.CreateAuthenticatedClientAsync();

        var quizId = await _factory.CreateQuizAsync(
            ownerId: ApiFactory.GetUserId(ownerClient),
            isPublic: true);

        var questionResponse = await otherClient.GetAsync(
            $"api/quizzes/{quizId}/questions/0");

        Assert.Equal(HttpStatusCode.OK, questionResponse.StatusCode);

        var answerResponse = await otherClient.PostAsJsonAsync(
            $"api/quizzes/{quizId}/questions/0/answer",
            new AnswerRequest(1));

        Assert.Equal(HttpStatusCode.OK, answerResponse.StatusCode);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    public async Task AnswerQuestion_InvalidQuestionIndex_ReturnsNotFound(int index)
    {
        var quizId = await _factory.CreateQuizAsync();
        using var client = await _factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync($"api/quizzes/{quizId}/questions/{index}/answer", new AnswerRequest(1));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    public async Task AnswerQuestion_InvalidOptionIndex_ReturnsBadRequest(int optionIndex)
    {
        var quizId = await _factory.CreateQuizAsync();
        using var client = await _factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync($"api/quizzes/{quizId}/questions/0/answer", new AnswerRequest(optionIndex));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AnswerQuestion_DifferentUsers_HaveSeparateScores()
    {
        var quizId = await _factory.CreateQuizAsync();
        using var client1 = await _factory.CreateAuthenticatedClientAsync();
        using var client2 = await _factory.CreateAuthenticatedClientAsync();

        var response1 = await client1.PostAsJsonAsync($"api/quizzes/{quizId}/questions/0/answer", new AnswerRequest(0));
        var response2 = await client2.PostAsJsonAsync($"api/quizzes/{quizId}/questions/0/answer", new AnswerRequest(0));

        Assert.Equal(HttpStatusCode.OK, response1.StatusCode);
        Assert.Equal(HttpStatusCode.OK, response2.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var scores = await db.QuizScores
            .Where(s => s.QuizId == quizId)
            .ToListAsync();

        Assert.Equal(2, scores.Count);
        Assert.NotEqual(scores[0].UserId, scores[1].UserId);
    }

    [Fact]
    public async Task AnswerQuestion_LastQuestion_IncreasesQuizzesCompleted()
    {
        var quizId = await _factory.CreateQuizAsync();
        using var client = await _factory.CreateAuthenticatedClientAsync();

        var meterFactory = _factory.Services.GetRequiredService<IMeterFactory>();
        using var collector = new MetricCollector<long>(meterFactory, AppMetrics.MeterName, "quizzes.completed");

        for (var index = 0; index <= 2; index++)
        {
            var response = await client.PostAsJsonAsync($"api/quizzes/{quizId}/questions/{index}/answer", new AnswerRequest(0));
            response.EnsureSuccessStatusCode();
        }

        Assert.Equal(1, Assert.Single(collector.GetMeasurementSnapshot()).Value);
    }

    // ---------- GET api/quizzes/{quizId}/score
    [Fact]
    public async Task GetScore_ThreeAnswers_ReturnsCorrectCountAndTotal()
    {
        var quizId = await _factory.CreateQuizAsync();
        using var client = await _factory.CreateAuthenticatedClientAsync();

        var answerResponse1 = await client.PostAsJsonAsync(
            $"api/quizzes/{quizId}/questions/0/answer",
            new AnswerRequest(1));

        Assert.Equal(HttpStatusCode.OK, answerResponse1.StatusCode);

        var answerResponse2 = await client.PostAsJsonAsync(
            $"api/quizzes/{quizId}/questions/1/answer",
            new AnswerRequest(0));

        Assert.Equal(HttpStatusCode.OK, answerResponse2.StatusCode);

        var answerResponse3 = await client.PostAsJsonAsync(
            $"api/quizzes/{quizId}/questions/2/answer",
            new AnswerRequest(0));

        Assert.Equal(HttpStatusCode.OK, answerResponse3.StatusCode);

        var response = await client.GetAsync($"api/quizzes/{quizId}/score");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<QuizScoreResponse>();

        Assert.NotNull(result);
        Assert.Equal(2, result.CorrectAnswers);
        Assert.Equal(3, result.TotalAnswered);
    }

    [Fact]
    public async Task GetScore_NoAnswers_ReturnsNotFound()
    {
        var quizId = await _factory.CreateQuizAsync();
        using var client = await _factory.CreateAuthenticatedClientAsync();

        var response = await client.GetAsync(
            $"api/quizzes/{quizId}/score");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetScore_OtherUsersPrivateQuiz_ReturnsNotFound()
    {
        using var ownerClient = await _factory.CreateAuthenticatedClientAsync();
        using var otherClient = await _factory.CreateAuthenticatedClientAsync();

        var quizId = await _factory.CreateQuizAsync(
            ownerId: ApiFactory.GetUserId(ownerClient),
            isPublic: false);

        var otherUserId = ApiFactory.GetUserId(otherClient);

        // Creates an existing score for the other user
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var score = new QuizScore(otherUserId, quizId);
        score.RecordAnswer(0, true);

        db.QuizScores.Add(score);
        await db.SaveChangesAsync();

        var response = await otherClient.GetAsync(
            $"api/quizzes/{quizId}/score");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetScore_WithoutToken_ReturnsUnauthorized()
    {
        var quizId = await _factory.CreateQuizAsync();

        var response = await _client.GetAsync(
            $"api/quizzes/{quizId}/score");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetScore_DifferentUsers_ReturnsOwnScore()
    {
        var quizId = await _factory.CreateQuizAsync();

        using var client1 = await _factory.CreateAuthenticatedClientAsync();
        using var client2 = await _factory.CreateAuthenticatedClientAsync();

        var answer1 = await client1.PostAsJsonAsync(
            $"api/quizzes/{quizId}/questions/0/answer",
            new AnswerRequest(1));

        var answer2 = await client2.PostAsJsonAsync(
            $"api/quizzes/{quizId}/questions/0/answer",
            new AnswerRequest(0));

        Assert.Equal(HttpStatusCode.OK, answer1.StatusCode);
        Assert.Equal(HttpStatusCode.OK, answer2.StatusCode);

        var response1 = await client1.GetAsync($"api/quizzes/{quizId}/score");
        var response2 = await client2.GetAsync($"api/quizzes/{quizId}/score");

        Assert.Equal(HttpStatusCode.OK, response1.StatusCode);
        Assert.Equal(HttpStatusCode.OK, response2.StatusCode);

        var score1 = await response1.Content.ReadFromJsonAsync<QuizScoreResponse>();
        var score2 = await response2.Content.ReadFromJsonAsync<QuizScoreResponse>();

        Assert.NotNull(score1);
        Assert.NotNull(score2);

        Assert.Equal(1, score1.CorrectAnswers);
        Assert.Equal(1, score1.TotalAnswered);

        Assert.Equal(0, score2.CorrectAnswers);
        Assert.Equal(1, score2.TotalAnswered);
    }

    // ---------- DELETE /api/quizzes/{quizId}/score ----------

    [Fact]
    public async Task ResetScore_AnsweredQuestion_CanBeAnsweredAgain()
    {
        var quizId = await _factory.CreateQuizAsync();
        using var client = await _factory.CreateAuthenticatedClientAsync();

        var response1 = await client.PostAsJsonAsync($"api/quizzes/{quizId}/questions/0/answer", new AnswerRequest(0));
        response1.EnsureSuccessStatusCode();

        var response2 = await client.PostAsJsonAsync($"api/quizzes/{quizId}/questions/0/answer", new AnswerRequest(0));
        Assert.Equal(HttpStatusCode.Conflict, response2.StatusCode);

        var deleteResponse = await client.DeleteAsync($"api/quizzes/{quizId}/score");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        var scoreResponse = await client.GetAsync($"api/quizzes/{quizId}/score");
        Assert.Equal(HttpStatusCode.NotFound, scoreResponse.StatusCode);

        var response3 = await client.PostAsJsonAsync($"api/quizzes/{quizId}/questions/0/answer", new AnswerRequest(0));
        Assert.Equal(HttpStatusCode.OK, response3.StatusCode);
    }

    [Fact]
    public async Task ResetScore_NoScore_ReturnsNoContent()
    {
        var quizId = await _factory.CreateQuizAsync();
        using var client = await _factory.CreateAuthenticatedClientAsync();

        var deleteResponse = await client.DeleteAsync($"api/quizzes/{quizId}/score");

        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);
    }

    [Fact]
    public async Task ResetScore_OtherUsersPrivateQuiz_ReturnsNotFound()
    {
        using var ownerClient = await _factory.CreateAuthenticatedClientAsync();
        using var otherClient = await _factory.CreateAuthenticatedClientAsync();

        var quizId = await _factory.CreateQuizAsync(
            ownerId: ApiFactory.GetUserId(ownerClient),
            isPublic: false);

        var otherUserId = ApiFactory.GetUserId(otherClient);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var score = new QuizScore(otherUserId, quizId);
            score.RecordAnswer(0, true);

            db.QuizScores.Add(score);
            await db.SaveChangesAsync();
        }

        var response = await otherClient.DeleteAsync(
            $"api/quizzes/{quizId}/score");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var score = await db.QuizScores
                .FirstOrDefaultAsync(s => s.UserId == otherUserId && s.QuizId == quizId);

            Assert.NotNull(score);
        }
    }

    [Fact]
    public async Task ResetScore_WithoutToken_ReturnsUnauthorized()
    {
        var quizId = await _factory.CreateQuizAsync();
        var deleteResponse = await _client.DeleteAsync($"api/quizzes/{quizId}/score");

        Assert.Equal(HttpStatusCode.Unauthorized, deleteResponse.StatusCode);
    }

    [Fact]
    public async Task ResetScore_OtherUsersScore_IsKept()
    {
        var quizId = await _factory.CreateQuizAsync();
        using var client1 = await _factory.CreateAuthenticatedClientAsync();
        using var client2 = await _factory.CreateAuthenticatedClientAsync();

        var answer1 = await client1.PostAsJsonAsync($"api/quizzes/{quizId}/questions/0/answer", new AnswerRequest(0));
        var answer2 = await client2.PostAsJsonAsync($"api/quizzes/{quizId}/questions/0/answer", new AnswerRequest(0));
        Assert.Equal(HttpStatusCode.OK, answer1.StatusCode);
        Assert.Equal(HttpStatusCode.OK, answer2.StatusCode);

        var deleteResponse = await client1.DeleteAsync($"api/quizzes/{quizId}/score");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        var score1 = await client1.GetAsync($"api/quizzes/{quizId}/score");
        var score2 = await client2.GetAsync($"api/quizzes/{quizId}/score");

        Assert.Equal(HttpStatusCode.NotFound, score1.StatusCode);
        Assert.Equal(HttpStatusCode.OK, score2.StatusCode);
    }

    [Fact]
    public async Task ResetScore_FinishedQuiz_StartsNewScore()
    {
        var quizId = await _factory.CreateQuizAsync();
        using var client = await _factory.CreateAuthenticatedClientAsync();

        var answer1 = await client.PostAsJsonAsync($"api/quizzes/{quizId}/questions/0/answer", new AnswerRequest(0));
        var answer2 = await client.PostAsJsonAsync($"api/quizzes/{quizId}/questions/1/answer", new AnswerRequest(1));
        var answer3 = await client.PostAsJsonAsync($"api/quizzes/{quizId}/questions/2/answer", new AnswerRequest(2));

        Assert.Equal(HttpStatusCode.OK, answer1.StatusCode);
        Assert.Equal(HttpStatusCode.OK, answer2.StatusCode);
        Assert.Equal(HttpStatusCode.OK, answer3.StatusCode);

        var deleteResponse = await client.DeleteAsync($"api/quizzes/{quizId}/score");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        var replay = await client.PostAsJsonAsync($"api/quizzes/{quizId}/questions/0/answer", new AnswerRequest(0));
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);

        var scoreResponse = await client.GetAsync($"api/quizzes/{quizId}/score");
        Assert.Equal(HttpStatusCode.OK, scoreResponse.StatusCode);

        var score = await scoreResponse.Content.ReadFromJsonAsync<QuizScoreResponse>();
        Assert.NotNull(score);
        Assert.Equal(1, score.TotalAnswered);
        Assert.Equal(0, score.CorrectAnswers);
    }
    // ---------- GET api/quizzes/{quizId}/progress ----------

    private static async Task AnswerQuestionsAsync(HttpClient client, int quizId, params int[] questionIndexes)
    {
        foreach (var index in questionIndexes)
        {
            var response = await client.PostAsJsonAsync(
                $"api/quizzes/{quizId}/questions/{index}/answer",
                new AnswerRequest(0));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }

    private static async Task<QuizProgressResponse> GetProgressAsync(HttpClient client, int quizId)
    {
        var response = await client.GetAsync($"api/quizzes/{quizId}/progress");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var progress = await response.Content.ReadFromJsonAsync<QuizProgressResponse>();

        Assert.NotNull(progress);
        return progress;
    }

    [Fact]
    public async Task GetProgress_NotStarted_ReturnsFirstQuestion()
    {
        var quizId = await _factory.CreateQuizAsync();
        using var client = await _factory.CreateAuthenticatedClientAsync();

        var progress = await GetProgressAsync(client, quizId);

        Assert.Equal(0, progress.NextQuestionIndex);
        Assert.Equal(0, progress.AnsweredCount);
        Assert.Equal(3, progress.TotalQuestions);
    }

    [Fact]
    public async Task GetProgress_PartlyAnswered_ReturnsNextQuestion()
    {
        var quizId = await _factory.CreateQuizAsync();
        using var client = await _factory.CreateAuthenticatedClientAsync();
        await AnswerQuestionsAsync(client, quizId, 0, 1);

        var progress = await GetProgressAsync(client, quizId);

        Assert.Equal(2, progress.NextQuestionIndex);
        Assert.Equal(2, progress.AnsweredCount);
        Assert.Equal(3, progress.TotalQuestions);
    }

    [Fact]
    public async Task GetProgress_AnsweredOutOfOrder_ReturnsLowestUnansweredQuestion()
    {
        var quizId = await _factory.CreateQuizAsync();
        using var client = await _factory.CreateAuthenticatedClientAsync();
        //question 2 first, then question 0: question 1 is still open
        await AnswerQuestionsAsync(client, quizId, 2, 0);

        var progress = await GetProgressAsync(client, quizId);

        Assert.Equal(1, progress.NextQuestionIndex);
        Assert.Equal(2, progress.AnsweredCount);
        Assert.Equal(3, progress.TotalQuestions);
    }

    [Fact]
    public async Task GetProgress_Completed_ReturnsNullNextQuestion()
    {
        var quizId = await _factory.CreateQuizAsync();
        using var client = await _factory.CreateAuthenticatedClientAsync();
        await AnswerQuestionsAsync(client, quizId, 0, 1, 2);

        var response = await client.GetAsync($"api/quizzes/{quizId}/progress");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        //read the raw JSON, nextQuestionIndex must be present and null, not left out
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = json.RootElement;

        Assert.Equal(JsonValueKind.Null, root.GetProperty("nextQuestionIndex").ValueKind);
        Assert.Equal(3, root.GetProperty("answeredCount").GetInt32());
        Assert.Equal(3, root.GetProperty("totalQuestions").GetInt32());
    }

    [Fact]
    public async Task GetProgress_NonexistentQuiz_ReturnsNotFound()
    {
        using var client = await _factory.CreateAuthenticatedClientAsync();

        var response = await client.GetAsync("api/quizzes/2147483647/progress");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetProgress_OtherUsersPrivateQuiz_ReturnsNotFound()
    {
        using var ownerClient = await _factory.CreateAuthenticatedClientAsync();
        using var otherClient = await _factory.CreateAuthenticatedClientAsync();

        var quizId = await _factory.CreateQuizAsync(
            ownerId: ApiFactory.GetUserId(ownerClient),
            isPublic: false);

        var response = await otherClient.GetAsync(
            $"api/quizzes/{quizId}/progress");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetProgress_WithoutToken_ReturnsUnauthorized()
    {
        var quizId = await _factory.CreateQuizAsync();

        var response = await _client.GetAsync($"api/quizzes/{quizId}/progress");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetProgress_OtherUsersAnswers_AreNotCounted()
    {
        var quizId = await _factory.CreateQuizAsync();
        using var client1 = await _factory.CreateAuthenticatedClientAsync();
        using var client2 = await _factory.CreateAuthenticatedClientAsync();
        await AnswerQuestionsAsync(client1, quizId, 0, 1);

        var progress = await GetProgressAsync(client2, quizId);

        Assert.Equal(0, progress.NextQuestionIndex);
        Assert.Equal(0, progress.AnsweredCount);
    }

    [Fact]
    public async Task GetProgress_AnswersInOtherQuiz_AreNotCounted()
    {
        var answeredQuizId = await _factory.CreateQuizAsync();
        var otherQuizId = await _factory.CreateQuizAsync();
        using var client = await _factory.CreateAuthenticatedClientAsync();
        await AnswerQuestionsAsync(client, answeredQuizId, 0, 1);

        var progress = await GetProgressAsync(client, otherQuizId);

        Assert.Equal(0, progress.NextQuestionIndex);
        Assert.Equal(0, progress.AnsweredCount);
    }

    // ---------- GET api/quizzes/in-progress/latest ----------

    [Fact]
    public async Task GetLatestInProgress_NoQuizzesStarted_ReturnsNoContent()
    {
        using var client = await _factory.CreateAuthenticatedClientAsync();

        var response = await client.GetAsync("api/quizzes/in-progress/latest");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task GetLatestInProgress_OneUnfinishedQuiz_ReturnsQuizIdAndTitle()
    {
        using var client = await _factory.CreateAuthenticatedClientAsync();

        var quizId = await _factory.CreateQuizAsync();
        await AnswerQuestionsAsync(client, quizId, 0);

        var response = await client.GetAsync("api/quizzes/in-progress/latest");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var latest = await response.Content.ReadFromJsonAsync<QuizInProgressResponse>();

        Assert.NotNull(latest);
        Assert.Equal(quizId, latest.QuizId);
        Assert.Equal("Family Vocabulary", latest.Title);
    }

    [Fact]
    public async Task GetLatestInProgress_SeveralUnfinishedQuizzes_ReturnsLatest()
    {
        using var client = await _factory.CreateAuthenticatedClientAsync();

        var olderQuizId = await _factory.CreateQuizAsync();
        var newerQuizId = await _factory.CreateQuizAsync();

        await AnswerQuestionsAsync(client, olderQuizId, 0);
        await AnswerQuestionsAsync(client, newerQuizId, 0);
        await AnswerQuestionsAsync(client, olderQuizId, 1);

        var response = await client.GetAsync("api/quizzes/in-progress/latest");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var latest = await response.Content.ReadFromJsonAsync<QuizInProgressResponse>();

        Assert.NotNull(latest);
        Assert.Equal(olderQuizId, latest.QuizId);
    }

    [Fact]
    public async Task GetLatestInProgress_CompletedQuiz_IsIgnored()
    {
        using var client = await _factory.CreateAuthenticatedClientAsync();

        var quizId = await _factory.CreateQuizAsync();
        await AnswerQuestionsAsync(client, quizId, 0, 1, 2);

        var response = await client.GetAsync("api/quizzes/in-progress/latest");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task GetLatestInProgress_OtherUsersPrivateQuiz_IsIgnored()
    {
        using var ownerClient = await _factory.CreateAuthenticatedClientAsync();
        using var otherClient = await _factory.CreateAuthenticatedClientAsync();

        var quizId = await _factory.CreateQuizAsync(
            ownerId: ApiFactory.GetUserId(ownerClient),
            isPublic: false);

        var otherUserId = ApiFactory.GetUserId(otherClient);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var score = new QuizScore(otherUserId, quizId);
            score.RecordAnswer(0, true);

            db.QuizScores.Add(score);
            await db.SaveChangesAsync();
        }

        var response = await otherClient.GetAsync(
            "api/quizzes/in-progress/latest");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task GetLatestInProgress_WithoutToken_ReturnsUnauthorized()
    {
        var response = await _client.GetAsync("api/quizzes/in-progress/latest");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task CreateQuiz_PublicQuiz_ReturnsCreatedAndAppearsInLists()
    {
        var title = $"Created Quiz {Guid.NewGuid():N}";

        var request = new
        {
            quiz = new
            {
                title,
                category = "Family",
                language = "Lithuanian",
                questions = new[]
                {
                new
                {
                    text = "Question 1",
                    options = new[]
                    {
                        new { text = "Yes", isCorrect = true },
                        new { text = "No", isCorrect = false }
                    }
                },
                new
                {
                    text = "Question 2",
                    options = new[]
                    {
                        new { text = "Yes", isCorrect = true },
                        new { text = "No", isCorrect = false }
                    }
                },
                new
                {
                    text = "Question 3",
                    options = new[]
                    {
                        new { text = "Yes", isCorrect = true },
                        new { text = "No", isCorrect = false }
                    }
                }
            }
            },
            isPublic = true
        };

        using var client = await _factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync("api/quizzes", request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var created = (await response.Content.ReadFromJsonAsync<CreateQuizResponse>(Json))?.Quiz;

        Assert.NotNull(created);
        Assert.True(created.Id > 0);
        Assert.True(created.IsPublic);

        var publicQuizzes = await GetQuizzesAsync("api/quizzes");
        var myQuizzes = await GetQuizzesAsync("api/quizzes/mine", client);

        Assert.Contains(publicQuizzes, q => q.Id == created.Id);
        Assert.Contains(myQuizzes, q => q.Id == created.Id);
    }

    [Fact]
    public async Task CreateQuiz_PrivateQuiz_AppearsOnlyInMine()
    {
        using var client = await _factory.CreateAuthenticatedClientAsync();

        var title = $"Private-{Guid.NewGuid():N}";

        var request = new
        {
            quiz = new
            {
                title,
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
            isPublic = false
        };

        var response = await client.PostAsJsonAsync("api/quizzes", request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var created = (await response.Content.ReadFromJsonAsync<CreateQuizResponse>(Json))?.Quiz;

        Assert.NotNull(created);
        Assert.False(created.IsPublic);

        var publicQuizzes = await GetQuizzesAsync("api/quizzes");
        var myQuizzes = await GetQuizzesAsync("api/quizzes/mine", client);

        Assert.DoesNotContain(publicQuizzes, q => q.Id == created.Id);
        Assert.Contains(myQuizzes, q => q.Id == created.Id);
    }

    [Fact]
    public async Task CreateQuiz_QuestionWithoutText_ReturnsBadRequestWithQuestionNumber()
    {
        var request = new
        {
            quiz = new
            {
                title = $"Invalid-{Guid.NewGuid():N}",
                category = "Family",
                language = "Lithuanian",
                questions = new[]
                {
                new
                {
                    options = new[]
                    {
                        new { text = "Yes", isCorrect = true },
                        new { text = "No", isCorrect = false }
                    }
                }
            }
            },
            isPublic = true
        };

        using var client = await _factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync("api/quizzes", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"location\":1", body);
    }

    [Fact]
    public async Task CreateQuiz_DuplicateAnswerOptions_ReturnsBadRequest()
    {
        using var client = await _factory.CreateAuthenticatedClientAsync();

        var request = new
        {
            quiz = new
            {
                title = $"DuplicateOptions-{Guid.NewGuid():N}",
                category = "Family",
                language = "Lithuanian",
                questions = Enumerable.Range(1, 3).Select(i => new
                {
                    text = $"Question {i}",
                    options = new[]
                    {
                    new { text = "Yes", isCorrect = true },
                    new { text = i == 1 ? " yes " : "No", isCorrect = false }
                }
                }).ToArray()
            },
            isPublic = true
        };

        var response = await client.PostAsJsonAsync("api/quizzes", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Answer options must have unique text.", body);
        Assert.Contains("\"location\":1", body);
    }

    [Fact]
    public async Task CreateQuiz_DuplicateQuiz_ReturnsConflict()
    {
        var request = new
        {
            quiz = new
            {
                title = $"Duplicate-{Guid.NewGuid():N}",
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

        using var client = await _factory.CreateAuthenticatedClientAsync();

        var response1 = await client.PostAsJsonAsync("api/quizzes", request);
        Assert.Equal(HttpStatusCode.Created, response1.StatusCode);

        var response2 = await client.PostAsJsonAsync("api/quizzes", request);
        Assert.Equal(HttpStatusCode.Conflict, response2.StatusCode);
    }

    [Fact]
    public async Task CreateQuiz_WithoutToken_ReturnsUnauthorized()
    {
        var response = await _client.PostAsJsonAsync(
            "api/quizzes",
            new { });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ---------- POST api/quizzes – duplicates ----------
    private static object QuizRequest(
        string title,
        string category = "Family",
        string language = "Lithuanian",
        bool isPublic = true)
    {
        return new
        {
            quiz = new
            {
                title,
                category,
                language,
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
            isPublic
        };
    }

    [Fact]
    public async Task CreateQuiz_SameAsOwnPrivateQuiz_ReturnsConflict()
    {
        using var client = await _factory.CreateAuthenticatedClientAsync();
        var title = $"Own-{Guid.NewGuid():N}";

        var first = await client.PostAsJsonAsync("api/quizzes", QuizRequest(title, isPublic: false));
        var second = await client.PostAsJsonAsync("api/quizzes", QuizRequest(title, isPublic: false));

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task CreateQuiz_SameAsOtherUsersPublicQuiz_ReturnsConflict()
    {
        using var owner = await _factory.CreateAuthenticatedClientAsync();
        using var client = await _factory.CreateAuthenticatedClientAsync();
        var title = $"Public-{Guid.NewGuid():N}";

        var first = await owner.PostAsJsonAsync("api/quizzes", QuizRequest(title, isPublic: true));
        var second = await client.PostAsJsonAsync("api/quizzes", QuizRequest(title));

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task CreateQuiz_SameAsOtherUsersPrivateQuiz_ReturnsCreated()
    {
        using var owner = await _factory.CreateAuthenticatedClientAsync();
        using var client = await _factory.CreateAuthenticatedClientAsync();
        var title = $"Private-{Guid.NewGuid():N}";

        var first = await owner.PostAsJsonAsync("api/quizzes", QuizRequest(title, isPublic: false));
        var second = await client.PostAsJsonAsync("api/quizzes", QuizRequest(title));

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
    }

    [Theory]
    [InlineData("Travel", "Lithuanian")]
    [InlineData("Family", "Italian")]
    public async Task CreateQuiz_SameTitleDifferentCategoryOrLanguage_ReturnsCreated(string category, string language)
    {
        using var client = await _factory.CreateAuthenticatedClientAsync();
        var title = $"Same-{Guid.NewGuid():N}";

        var first = await client.PostAsJsonAsync("api/quizzes", QuizRequest(title));
        var second = await client.PostAsJsonAsync(
            "api/quizzes",
            QuizRequest(title, category: category, language: language));

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
    }

    [Fact]
    public async Task CreateQuiz_TitleDifferingOnlyInCaseOrSpaces_ReturnsConflict()
    {
        using var client = await _factory.CreateAuthenticatedClientAsync();
        var title = $"Case Test {Guid.NewGuid():N}";

        var first = await client.PostAsJsonAsync("api/quizzes", QuizRequest(title));
        var second = await client.PostAsJsonAsync(
            "api/quizzes",
            QuizRequest($"  {title.ToUpperInvariant()}  "));

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }
    // ---------- streak updates ----------

    private static async Task<int> GetStreakAsync(HttpClient client)
    {
        var response = await client.GetAsync("api/profile/streak");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<StreakResponse>();
        return body!.CurrentStreak;
    }

    [Fact]
    public async Task FinishQuiz_FirstQuiz_StreakIsOne()
    {
        var quizId = await _factory.CreateQuizAsync();
        using var client = await _factory.CreateAuthenticatedClientAsync();

        await AnswerAllAsync(client, quizId, [0, 0, 0]);

        Assert.Equal(1, await GetStreakAsync(client));
    }

    [Fact]
    public async Task FinishQuiz_NextDay_StreakIsTwo()
    {
        var quiz1 = await _factory.CreateQuizAsync();
        var quiz2 = await _factory.CreateQuizAsync();
        using var client = await _factory.CreateAuthenticatedClientAsync();

        await AnswerAllAsync(client, quiz1, [0, 0, 0]);
        _factory.Time.Advance(TimeSpan.FromDays(1));
        await AnswerAllAsync(client, quiz2, [0, 0, 0]);

        Assert.Equal(2, await GetStreakAsync(client));
    }

    [Fact]
    public async Task FinishTwoQuizzes_SameDay_StreakIsOne()
    {
        var quiz1 = await _factory.CreateQuizAsync();
        var quiz2 = await _factory.CreateQuizAsync();
        using var client = await _factory.CreateAuthenticatedClientAsync();

        await AnswerAllAsync(client, quiz1, [0, 0, 0]);
        await AnswerAllAsync(client, quiz2, [0, 0, 0]);

        Assert.Equal(1, await GetStreakAsync(client));
    }

    [Fact]
    public async Task FinishQuiz_AfterMissedDay_StreakResetsToOne()
    {
        var quiz1 = await _factory.CreateQuizAsync();
        var quiz2 = await _factory.CreateQuizAsync();
        using var client = await _factory.CreateAuthenticatedClientAsync();

        await AnswerAllAsync(client, quiz1, [0, 0, 0]);
        _factory.Time.Advance(TimeSpan.FromDays(2));
        await AnswerAllAsync(client, quiz2, [0, 0, 0]);

        Assert.Equal(1, await GetStreakAsync(client));
    }

    [Fact]
    public async Task AnswerPartOfQuiz_StreakDoesNotChange()
    {
        var quizId = await _factory.CreateQuizAsync();
        using var client = await _factory.CreateAuthenticatedClientAsync();

        await AnswerQuestionsAsync(client, quizId, 0, 1);

        Assert.Equal(0, await GetStreakAsync(client));
    }

    [Fact]
    public async Task FinishQuiz_StartedYesterday_CountsForToday()
    {
        var quizId = await _factory.CreateQuizAsync();
        using var client = await _factory.CreateAuthenticatedClientAsync();

        await AnswerQuestionsAsync(client, quizId, 0, 1);
        Assert.Equal(0, await GetStreakAsync(client));

        _factory.Time.Advance(TimeSpan.FromDays(1));
        await AnswerQuestionsAsync(client, quizId, 2);

        Assert.Equal(1, await GetStreakAsync(client));
    }

    [Fact]
    public async Task CreateQuiz_SameQuizAtTheSameTime_OnlyOneIsCreated()
    {
        using var client = await _factory.CreateAuthenticatedClientAsync();
        var title = $"Concurrent-{Guid.NewGuid():N}";

        var responses = await Task.WhenAll(
            Enumerable.Range(0, 10).Select(_ => client.PostAsJsonAsync("api/quizzes", QuizRequest(title))));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.All(responses.Where(r => r.StatusCode != HttpStatusCode.Created),
            r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
    }

    // ---------- achievements ----------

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

    private async Task<List<UserAchievement>> GetSavedAsync(int userId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        return await db.UserAchievements.Where(a => a.UserId == userId).ToListAsync();
    }

    [Fact]
    public async Task AnswerQuestion_NotLastQuestion_ReturnsNoAchievements()
    {
        var quizId = await _factory.CreateQuizAsync();
        using var client = await _factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync(
            $"api/quizzes/{quizId}/questions/0/answer", new AnswerRequest(1));
        var result = await response.Content.ReadFromJsonAsync<AnswerResultResponse>(Json);

        Assert.Empty(result!.NewAchievements);
    }

    [Fact]
    public async Task CompleteQuiz_First_UnlocksFirstStepsOnly()
    {
        var quizId = await _factory.CreateQuizAsync();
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
        var quizId = await _factory.CreateQuizAsync();
        using var client = await _factory.CreateAuthenticatedClientAsync();

        var result = await AnswerAllAsync(client, quizId, CorrectOptions);

        Assert.Contains(result.NewAchievements, a => a.Achievement == Achievement.Perfect);
    }

    [Fact]
    public async Task CreateQuiz_First_UnlocksCreator()
    {
        using var client = await _factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync("api/quizzes", QuizRequest($"Achievement-{Guid.NewGuid():N}"));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var created = await response.Content.ReadFromJsonAsync<CreateQuizResponse>(Json);

        Assert.True(created!.Quiz.Id > 0);
        var achievement = Assert.Single(created.NewAchievements);
        Assert.Equal(Achievement.Creator, achievement.Achievement);
    }

    [Fact]
    public async Task CompleteQuiz_SecondTime_DoesNotUnlockAgain()
    {
        var quiz1 = await _factory.CreateQuizAsync();
        var quiz2 = await _factory.CreateQuizAsync();
        using var client = await _factory.CreateAuthenticatedClientAsync();

        await AnswerAllAsync(client, quiz1, [0, 1, 0]);
        var second = await AnswerAllAsync(client, quiz2, [0, 1, 0]);

        Assert.Empty(second.NewAchievements);

        var saved = await GetSavedAsync(ApiFactory.GetUserId(client));
        var firstSteps = Assert.Single(saved);
        Assert.Equal(Achievement.FirstSteps, firstSteps.Achievement);
    }

    [Fact]
    public async Task UnlockedAchievement_IsSavedWithUnlockTime()
    {
        var quizId = await _factory.CreateQuizAsync();
        using var client = await _factory.CreateAuthenticatedClientAsync();

        await AnswerAllAsync(client, quizId, [0, 1, 0]);

        var saved = Assert.Single(await GetSavedAsync(ApiFactory.GetUserId(client)));
        Assert.Equal(Achievement.FirstSteps, saved.Achievement);
        Assert.Equal(_factory.Time.GetUtcNow(), saved.UnlockedAt, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task CompleteQuizzes_ThreeDaysInARow_UnlocksOnFire()
    {
        var quiz1 = await _factory.CreateQuizAsync();
        var quiz2 = await _factory.CreateQuizAsync();
        var quiz3 = await _factory.CreateQuizAsync();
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
        var quiz1 = await _factory.CreateQuizAsync();
        var quiz2 = await _factory.CreateQuizAsync();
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
        var saved = await GetSavedAsync(ApiFactory.GetUserId(client));
        Assert.Single(saved, a => a.Achievement == Achievement.FirstSteps);
    }
}