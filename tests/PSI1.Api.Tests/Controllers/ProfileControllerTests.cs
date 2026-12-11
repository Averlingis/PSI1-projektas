using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.Extensions.DependencyInjection;

using PSI1.Api.Data;
using PSI1.Api.DTOs;
using PSI1.Api.Models;
using PSI1.Api.Services;

namespace PSI1.Api.Tests.Controllers;

public class ProfileControllerTests : IClassFixture<ApiFactory>
{
    // only the first bytes matter, the controller recognises images by their signature
    private static readonly byte[] PngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4];
    private static readonly byte[] JpegBytes = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3, 4];
    // a zip archive starts with "PK"
    private static readonly byte[] ZipBytes = [0x50, 0x4B, 0x03, 0x04, 1, 2, 3, 4];

    private readonly ApiFactory _factory;

    public ProfileControllerTests(ApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task ChangeUsername_ValidUsername_ReturnsOkAndUpdatesProfile()
    {
        using var client = await _factory.CreateAuthenticatedClientAsync();
        var newUsername = $"User{Guid.NewGuid():N}"[..20];

        var response = await client.PutAsJsonAsync(
            "api/profile/username",
            new ChangeUsernameRequest(newUsername));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var profile = await client.GetFromJsonAsync<ProfileResponse>("api/profile");

        Assert.NotNull(profile);
        Assert.Equal(newUsername.ToLowerInvariant(), profile.Username);
    }

    [Fact]
    public async Task ChangeUsername_UppercaseUsername_IsStoredLowercase()
    {
        using var client = await _factory.CreateAuthenticatedClientAsync();

        var response = await client.PutAsJsonAsync(
            "api/profile/username",
            new ChangeUsernameRequest("NEWUSERNAME123"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var profile = await client.GetFromJsonAsync<ProfileResponse>("api/profile");

        Assert.NotNull(profile);
        Assert.Equal("newusername123", profile.Username);
    }

    [Fact]
    public async Task ChangeUsername_UsernameAlreadyTaken_ReturnsConflict()
    {
        using var firstClient = await _factory.CreateAuthenticatedClientAsync();
        using var secondClient = await _factory.CreateAuthenticatedClientAsync();

        var firstProfile = await firstClient.GetFromJsonAsync<ProfileResponse>(
            "api/profile");

        Assert.NotNull(firstProfile);

        var response = await secondClient.PutAsJsonAsync(
            "api/profile/username",
            new ChangeUsernameRequest(firstProfile.Username.ToUpperInvariant()));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("invalid name")]
    [InlineData("invalid!")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public async Task ChangeUsername_InvalidUsername_ReturnsBadRequest(
        string username)
    {
        using var client = await _factory.CreateAuthenticatedClientAsync();

        var response = await client.PutAsJsonAsync(
            "api/profile/username",
            new ChangeUsernameRequest(username));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ChangeUsername_WithoutToken_ReturnsUnauthorized()
    {
        using var client = _factory.CreateClient();

        var response = await client.PutAsJsonAsync(
            "api/profile/username",
            new ChangeUsernameRequest("NewUsername"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task LoginToken_DoesNotContainUsernameClaim()
    {
        using var client = await _factory.CreateAuthenticatedClientAsync();

        var token = client.DefaultRequestHeaders.Authorization!.Parameter!;
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);

        Assert.DoesNotContain(
            jwt.Claims,
            claim => claim.Type == JwtRegisteredClaimNames.UniqueName);
    }

    // sends the bytes as a file upload, the same way the browser does
    private static async Task<HttpResponseMessage> UploadAsync(
        HttpClient client,
        byte[] bytes,
        string fileName = "photo.png",
        string contentType = "image/png")
    {
        using var content = new MultipartFormDataContent();
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        content.Add(file, "file", fileName);

        return await client.PostAsync("api/profile/picture", content);
    }

    // files user has in the uploads folder as the folder may not exist
    private string[] GetUserFiles(HttpClient client)
    {
        if (!Directory.Exists(_factory.UploadsPath))
        {
            return [];
        }

        return Directory.GetFiles(_factory.UploadsPath, $"{ApiFactory.GetUserId(client)}.*");
    }

    [Fact]
    public async Task UploadPicture_ValidPng_CanBeLoadedBack()
    {
        using var client = await _factory.CreateAuthenticatedClientAsync();

        var upload = await UploadAsync(client, PngBytes);
        Assert.Equal(HttpStatusCode.OK, upload.StatusCode);

        var response = await client.GetAsync("api/profile/picture");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/png", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(PngBytes, await response.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task UploadPicture_ValidJpeg_ReturnsJpegContentType()
    {
        using var client = await _factory.CreateAuthenticatedClientAsync();

        var upload = await UploadAsync(client, JpegBytes, fileName: "photo.jpg", contentType: "image/jpeg");
        Assert.Equal(HttpStatusCode.OK, upload.StatusCode);

        var response = await client.GetAsync("api/profile/picture");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/jpeg", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task UploadPicture_ZipRenamedToPng_ReturnsBadRequest()
    {
        using var client = await _factory.CreateAuthenticatedClientAsync();

        // the name and content type say PNG, but the bytes are a zip archive
        var response = await UploadAsync(client, ZipBytes, fileName: "photo.png", contentType: "image/png");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        // nothing should be saved: no file on disk and no picture for the user
        Assert.Empty(GetUserFiles(client));
        var picture = await client.GetAsync("api/profile/picture");
        Assert.Equal(HttpStatusCode.NotFound, picture.StatusCode);
    }

    [Fact]
    public async Task UploadPicture_FileOver2Mb_ReturnsBadRequest()
    {
        using var client = await _factory.CreateAuthenticatedClientAsync();

        // a valid PNG header, but one byte over the 2 MB limit
        var bytes = new byte[(2 * 1024 * 1024) + 1];
        PngBytes.CopyTo(bytes, 0);

        var response = await UploadAsync(client, bytes);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        // nothing should be saved: no file on disk and no picture for the user
        Assert.Empty(GetUserFiles(client));
        var picture = await client.GetAsync("api/profile/picture");
        Assert.Equal(HttpStatusCode.NotFound, picture.StatusCode);
    }

    [Fact]
    public async Task UploadPicture_WithoutToken_ReturnsUnauthorized()
    {
        using var client = _factory.CreateClient();

        var response = await UploadAsync(client, PngBytes);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetPicture_BeforeUpload_ReturnsNotFound()
    {
        using var client = await _factory.CreateAuthenticatedClientAsync();

        var response = await client.GetAsync("api/profile/picture");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task UploadPicture_JpegThenPng_KeepsOnlyPng()
    {
        using var client = await _factory.CreateAuthenticatedClientAsync();

        await UploadAsync(client, JpegBytes, fileName: "photo.jpg", contentType: "image/jpeg");
        await UploadAsync(client, PngBytes);

        var file = Assert.Single(GetUserFiles(client));
        Assert.EndsWith(".png", file);
    }
    // ---------- GET api/profile/streak ----------


    private DateOnly Today() => DateOnly.FromDateTime(_factory.Time.GetUtcNow().UtcDateTime);

    private async Task RecordActivityAsync(HttpClient client, params DateOnly[] dates)
    {
        var userId = ApiFactory.GetUserId(client);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var user = await db.Users.FindAsync(userId);
        foreach (var date in dates)
        {
            user!.RecordActivity(date);
        }

        await db.SaveChangesAsync();
    }

    private static async Task<int> GetStreakAsync(HttpClient client)
    {
        var response = await client.GetAsync("api/profile/streak");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<StreakResponse>();
        return body!.CurrentStreak;
    }

    [Fact]
    public async Task GetStreak_NewUser_ReturnsZero()
    {
        using var client = await _factory.CreateAuthenticatedClientAsync();

        Assert.Equal(0, await GetStreakAsync(client));
    }

    [Fact]
    public async Task GetStreak_RecordedToday_ReturnsStreak()
    {
        using var client = await _factory.CreateAuthenticatedClientAsync();
        var today = Today();

        await RecordActivityAsync(client, today.AddDays(-2), today.AddDays(-1), today);

        Assert.Equal(3, await GetStreakAsync(client));
    }

    [Fact]
    public async Task GetStreak_OneDayLater_StreakIsStillAlive()
    {
        using var client = await _factory.CreateAuthenticatedClientAsync();
        await RecordActivityAsync(client, Today());

        _factory.Time.Advance(TimeSpan.FromDays(1));

        Assert.Equal(1, await GetStreakAsync(client));
    }

    [Fact]
    public async Task GetStreak_TwoDaysLater_ReturnsZero()
    {
        using var client = await _factory.CreateAuthenticatedClientAsync();
        await RecordActivityAsync(client, Today());
        Assert.Equal(1, await GetStreakAsync(client));

        _factory.Time.Advance(TimeSpan.FromDays(2));

        Assert.Equal(0, await GetStreakAsync(client));
    }

    [Fact]
    public async Task GetStreak_WithoutToken_ReturnsUnauthorized()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("api/profile/streak");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ---------- GET api/profile ----------

    [Fact]
    public async Task GetProfile_AuthenticatedUser_ReturnsOwnUsernameAndEmail()
    {
        var email = $"{Guid.NewGuid():N}@test.com";
        var username = $"user{Guid.NewGuid().ToString("N")[..12]}";
        using var client = await _factory.CreateAuthenticatedClientAsync(email: email, username: username);

        var response = await client.GetAsync("api/profile");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var profile = await response.Content.ReadFromJsonAsync<ProfileResponse>();
        Assert.NotNull(profile);
        Assert.Equal(username, profile.Username);
        Assert.Equal(email, profile.Email);
    }

    [Fact]
    public async Task GetProfile_TwoUsers_EachGetsOwnProfile()
    {
        var username1 = $"user{Guid.NewGuid().ToString("N")[..12]}";
        var username2 = $"user{Guid.NewGuid().ToString("N")[..12]}";
        using var client1 = await _factory.CreateAuthenticatedClientAsync(username: username1);
        using var client2 = await _factory.CreateAuthenticatedClientAsync(username: username2);

        var profile1 = await (await client1.GetAsync("api/profile")).Content.ReadFromJsonAsync<ProfileResponse>();
        var profile2 = await (await client2.GetAsync("api/profile")).Content.ReadFromJsonAsync<ProfileResponse>();

        // the user is taken from the token, so each client only sees its own profile
        Assert.Equal(username1, profile1!.Username);
        Assert.Equal(username2, profile2!.Username);
    }

    [Fact]
    public async Task GetProfile_WithoutToken_ReturnsUnauthorized()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("api/profile");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ---------- GET api/profile/stats ----------

    // the API sends enums as names ("Food"), so the tests read them the same way
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private async Task<int> CreateQuizAsync(Category category, Language language)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var questions = Enumerable.Range(0, 3)
            .Select(i => new Question($"Q{i}", [new AnswerOption("Right", true), new AnswerOption("Wrong", false)]))
            .ToList();
        var quiz = new Quiz($"Stats-{Guid.NewGuid():N}", category, language, questions);

        db.Quizzes.Add(quiz);
        await db.SaveChangesAsync();
        return quiz.Id;
    }

    // answers question i with optionIndexes[i]
    private static async Task AnswerAsync(HttpClient client, int quizId, params int[] optionIndexes)
    {
        for (var i = 0; i < optionIndexes.Length; i++)
        {
            var response = await client.PostAsJsonAsync(
                $"api/quizzes/{quizId}/questions/{i}/answer",
                new AnswerRequest(optionIndexes[i]));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }

    private static async Task<ProgressResponse> GetStatsAsync(HttpClient client, Language language)
    {
        var response = await client.GetAsync($"api/profile/stats?language={language}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ProgressResponse>(Json))!;
    }

    [Fact]
    public async Task GetStats_UserWithoutAnswers_ReturnsZeros()
    {
        // another user's answers must not be counted
        var quizId = await CreateQuizAsync(Category.Food, Language.Lithuanian);
        using var otherUser = await _factory.CreateAuthenticatedClientAsync();
        await AnswerAsync(otherUser, quizId, 0, 0, 0);

        using var client = await _factory.CreateAuthenticatedClientAsync();

        var progress = await GetStatsAsync(client, Language.Lithuanian);

        Assert.All(progress.Categories, c => Assert.Equal(0, c.Answered));
        Assert.Null(progress.Strongest);
        Assert.Null(progress.Weakest);
    }

    [Fact]
    public async Task GetStats_AnswersInTwoLanguages_AreCountedSeparately()
    {
        var lithuanian = await CreateQuizAsync(Category.Food, Language.Lithuanian);
        var italian = await CreateQuizAsync(Category.Food, Language.Italian);
        using var client = await _factory.CreateAuthenticatedClientAsync();

        await AnswerAsync(client, lithuanian, 0, 0, 0);
        await AnswerAsync(client, italian, 0, 1, 1);

        var lithuanianFood = (await GetStatsAsync(client, Language.Lithuanian)).Categories
            .Single(c => c.Category == Category.Food);
        var italianFood = (await GetStatsAsync(client, Language.Italian)).Categories
           .Single(c => c.Category == Category.Food);

        Assert.Equal(3, lithuanianFood.Answered);
        Assert.Equal(3, lithuanianFood.Correct);
        Assert.Equal(3, italianFood.Answered);
        Assert.Equal(1, italianFood.Correct);
    }

    [Fact]
    public async Task GetStats_ReplayedQuiz_CountsOnlyLatestAttempt()
    {
        var quizId = await CreateQuizAsync(Category.Family, Language.Lithuanian);
        using var client = await _factory.CreateAuthenticatedClientAsync();

        await AnswerAsync(client, quizId, 1, 1, 1);
        var reset = await client.DeleteAsync($"api/quizzes/{quizId}/score");
        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
        await AnswerAsync(client, quizId, 0, 0, 0);

        var family = (await GetStatsAsync(client, Language.Lithuanian)).Categories
            .Single(c => c.Category == Category.Family);

        Assert.Equal(3, family.Answered);
        Assert.Equal(3, family.Correct);
    }

    [Theory]
    [InlineData("api/profile/stats?language=99")]
    [InlineData("api/profile/stats")]
    public async Task GetStats_UnknownOrMissingLanguage_ReturnsBadRequest(string url)
    {
        using var client = await _factory.CreateAuthenticatedClientAsync();

        var response = await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GetStats_WithoutToken_ReturnsUnauthorized()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("api/profile/stats?language=Lithuanian");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
    
    // ---------- GET api/profile/achievements ----------

    // saves an unlocked achievement directly, so the test doesn't depend on the unlock rules
    private async Task UnlockAsync(int userId, Achievement achievement, DateTimeOffset unlockedAt)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        db.UserAchievements.Add(new UserAchievement(userId, achievement, unlockedAt));
        await db.SaveChangesAsync();
    }

    private static async Task<List<AchievementProgressResponse>> GetAchievementsAsync(HttpClient client)
    {
        var response = await client.GetAsync("api/profile/achievements");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<List<AchievementProgressResponse>>(Json))!;
    }

    [Fact]
    public async Task GetAchievements_NoAchievements_ReturnsAllLockedInCheckerOrder()
    {
        using var client = await _factory.CreateAuthenticatedClientAsync();

        var achievements = await GetAchievementsAsync(client);

        var expectedOrder = new AchievementChecker().Definitions.Select(d => d.Achievement);
        Assert.Equal(expectedOrder, achievements.Select(a => a.Achievement));
        Assert.All(achievements, a =>
        {
            Assert.False(string.IsNullOrWhiteSpace(a.Name));
            Assert.False(string.IsNullOrWhiteSpace(a.Requirement));
            Assert.Null(a.UnlockedAt);
        });
    }

    [Fact]
    public async Task GetAchievements_SomeUnlocked_ReturnsTheirUnlockDates()
    {
        using var client = await _factory.CreateAuthenticatedClientAsync();
        var userId = ApiFactory.GetUserId(client);
        var unlockedAt = _factory.Time.GetUtcNow();

        await UnlockAsync(userId, Achievement.FirstSteps, unlockedAt);
        await UnlockAsync(userId, Achievement.Creator, unlockedAt);

        var achievements = await GetAchievementsAsync(client);

        Assert.Equal(new AchievementChecker().Definitions.Count, achievements.Count);
        foreach (var achievement in achievements)
        {
            if (achievement.Achievement is Achievement.FirstSteps or Achievement.Creator)
            {
                Assert.NotNull(achievement.UnlockedAt);
                // the database keeps microseconds, so a tiny difference is allowed
                Assert.Equal(unlockedAt, achievement.UnlockedAt.Value, TimeSpan.FromMilliseconds(1));
            }
            else
            {
                Assert.Null(achievement.UnlockedAt);
            }
        }
    }

    [Fact]
    public async Task GetAchievements_OtherUsersAchievements_AreNotReturned()
    {
        using var owner = await _factory.CreateAuthenticatedClientAsync();
        using var other = await _factory.CreateAuthenticatedClientAsync();

        await UnlockAsync(ApiFactory.GetUserId(owner), Achievement.FirstSteps, _factory.Time.GetUtcNow());

        var achievements = await GetAchievementsAsync(other);

        Assert.All(achievements, a => Assert.Null(a.UnlockedAt));
    }

    [Fact]
    public async Task GetAchievements_WithoutToken_ReturnsUnauthorized()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("api/profile/achievements");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}