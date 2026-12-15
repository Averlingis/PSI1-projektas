using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;

using PSI1.Api.Data;
using PSI1.Api.DTOs;
using PSI1.Api.Models;

using Testcontainers.PostgreSql;

namespace PSI1.Api.Tests;

public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:15-alpine")
        .Build();

    // every factory gets its own temporary folder for uploaded pictures,
    // so tests never touch the real Uploads folder
    public string UploadsPath { get; } = Path.Combine(Path.GetTempPath(), "psi1-tests", Guid.NewGuid().ToString("N"));

    public Task InitializeAsync() => _db.StartAsync();

    public new async Task DisposeAsync()
    {
        await _db.DisposeAsync();

        if (Directory.Exists(UploadsPath))
        {
            Directory.Delete(UploadsPath, recursive: true);
        }
    }
    public FakeTimeProvider Time { get; } = new(DateTimeOffset.UtcNow);
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureAppConfiguration((_, config) =>
             {
                 config.AddInMemoryCollection(new Dictionary<string, string?>
                 {
                     ["ConnectionStrings:Default"] = _db.GetConnectionString(),
                     ["Jwt:Issuer"] = "test-issuer",
                     ["Jwt:Audience"] = "test-audience",
                     ["Jwt:Key"] = "test-key-at-least-32-characters-long!!",
                     ["Uploads:Path"] = UploadsPath
                 });
             });
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Time);
        });
    }

    public async Task<HttpClient> CreateAuthenticatedClientAsync(string? email = null, string? username = null)
    {
        var client = CreateClient();
        email ??= $"{Guid.NewGuid():N}@test.com";
        var password = "password123";

        await client.PostAsJsonAsync("api/auth/register", new RegisterRequest(email, password));
        var response = await client.PostAsJsonAsync("api/auth/login", new LoginRequest(email, password));
        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadFromJsonAsync<LoginResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body!.Token);

        // a username is generated at sign up, so a test that needs a specific one changes it afterwards
        if (username is not null)
        {
            var change = await client.PutAsJsonAsync("api/profile/username", new ChangeUsernameRequest(username));
            change.EnsureSuccessStatusCode();
        }

        return client;
    }

    public async Task<string> CreateTokenAsync()
    {
        using var client = await CreateAuthenticatedClientAsync();

        return client.DefaultRequestHeaders.Authorization!.Parameter!;
    }

    // saves a quiz with 3 questions straight to the database and returns its id
    public async Task<int> CreateQuizAsync(int? ownerId = null, bool isPublic = true)
    {
        var questions = new List<Question>
        {
            new("How do you say 'Mother' in Lithuanian?", new List<AnswerOption>
            {
                new("Sesuo", false),
                new("Mama", true),
                new("Močiutė", false)
            }),
            new("What does 'Brolis' mean in English?", new List<AnswerOption>
            {
                new("Father", false),
                new("Brother", true),
                new("Uncle", false)
            }),
            new("How do you say 'Grandmother' in Lithuanian?", new List<AnswerOption>
            {
                new("Močiutė", true),
                new("Teta", false),
                new("Dukra", false)
            })
        };

        var quiz = new Quiz(
            "Family Vocabulary",
            Category.Family,
            Language.Lithuanian,
            questions,
            ownerId: ownerId,
            isPublic: isPublic
        );

        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        db.Quizzes.Add(quiz);
        await db.SaveChangesAsync();

        return quiz.Id;
    }

    // the user id is the "sub" claim of the client's token
    public static int GetUserId(HttpClient client)
    {
        var token = client.DefaultRequestHeaders.Authorization!.Parameter;
        return int.Parse(new JwtSecurityTokenHandler().ReadJwtToken(token).Subject);
    }

    // a SignalR connection to the test server. The token goes in the URL, like the browser sends it.
    public HubConnection CreateHubConnection(string? token)
    {
        var path = token is null ? "hubs/game" : $"hubs/game?access_token={token}";

        return new HubConnectionBuilder()
            .WithUrl(new Uri(Server.BaseAddress, path), options =>
            {
                // the test server runs in memory, so requests go to it directly
                options.HttpMessageHandlerFactory = _ => Server.CreateHandler();

                // the test server doesn't support WebSockets
                options.Transports = HttpTransportType.LongPolling;
            })
            .Build();
    }
}
