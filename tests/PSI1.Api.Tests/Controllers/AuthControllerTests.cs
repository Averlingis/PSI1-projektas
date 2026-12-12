using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.RegularExpressions;

using PSI1.Api.DTOs;

namespace PSI1.Api.Tests.Controllers;

public class AuthControllerTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    public AuthControllerTests(ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    // registers a user, logs in and returns the username the server generated
    private async Task<string> RegisterAndGetUsernameAsync(string email)
    {
        using var client = _factory.CreateClient();

        var register = await client.PostAsJsonAsync("api/auth/register", new RegisterRequest(email, "password123"));
        Assert.Equal(HttpStatusCode.Created, register.StatusCode);

        var login = await client.PostAsJsonAsync("api/auth/login", new LoginRequest(email, "password123"));
        var token = (await login.Content.ReadFromJsonAsync<LoginResponse>())!.Token;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var profile = await client.GetFromJsonAsync<ProfileResponse>("api/profile");
        return profile!.Username;
    }


    // ---------- Register ----------

    [Fact]
    public async Task Register_ValidRequest_ReturnsCreated()
    {
        var request = new RegisterRequest($"{Guid.NewGuid():N}@test.com", "password123");

        var response = await _client.PostAsJsonAsync("api/auth/register", request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Register_DuplicateEmail_ReturnsConflict()
    {
        var email = $"{Guid.NewGuid():N}@test.com";
        await _client.PostAsJsonAsync("api/auth/register", new RegisterRequest(email, "password123"));

        var response = await _client.PostAsJsonAsync("api/auth/register", new RegisterRequest(email, "password123"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Register_DuplicateEmailDifferentCase_ReturnsConflict()
    {
        var email = $"{Guid.NewGuid():N}@test.com";
        await _client.PostAsJsonAsync("api/auth/register", new RegisterRequest(email, "password123"));

        var response = await _client.PostAsJsonAsync("api/auth/register", new RegisterRequest(email.ToUpper(), "password123"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Register_InvalidEmail_ReturnsBadRequest()
    {
        var request = new RegisterRequest(Guid.NewGuid().ToString("N")[..20], "password123");

        var response = await _client.PostAsJsonAsync("api/auth/register", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Register_ShortPassword_ReturnsBadRequest()
    {
        var request = new RegisterRequest($"{Guid.NewGuid():N}@test.com", "123");

        var response = await _client.PostAsJsonAsync("api/auth/register", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Register_GeneratesUsernameFollowingTheRules()
    {
        var username = await RegisterAndGetUsernameAsync($"{Guid.NewGuid():N}@test.com");

        Assert.InRange(username.Length, UsernameRules.MinLength, UsernameRules.MaxLength);
        Assert.Matches(new Regex(UsernameRules.AllowedCharacters), username);
    }

    [Fact]
    public async Task Register_UsernameStartsWithUser()
    {
        var username = await RegisterAndGetUsernameAsync($"{Guid.NewGuid():N}@test.com");

        Assert.StartsWith("user-", username);
    }

    [Fact]
    public async Task Register_TwoUsers_GetDifferentUsernames()
    {
        var first = await RegisterAndGetUsernameAsync($"{Guid.NewGuid():N}@test.com");
        var second = await RegisterAndGetUsernameAsync($"{Guid.NewGuid():N}@test.com");

        Assert.NotEqual(first, second);
    }

    // ---------- Login ----------

    [Fact]
    public async Task Login_ValidCredentials_ReturnsOkWithToken()
    {
        var email = $"{Guid.NewGuid():N}@test.com";
        await _client.PostAsJsonAsync("api/auth/register", new RegisterRequest(email, "password123"));

        var response = await _client.PostAsJsonAsync("api/auth/login", new LoginRequest(email, "password123"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.False(string.IsNullOrEmpty(body?.Token));
    }

    [Fact]
    public async Task Login_EmailDifferentCase_ReturnsOkWithToken()
    {
        var email = $"{Guid.NewGuid():N}@test.com";
        await _client.PostAsJsonAsync("api/auth/register", new RegisterRequest(email, "password123"));

        var response = await _client.PostAsJsonAsync("api/auth/login", new LoginRequest(email.ToUpper(), "password123"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.False(string.IsNullOrEmpty(body?.Token));
    }

    [Fact]
    public async Task Login_WrongPassword_ReturnsUnauthorized()
    {
        var email = $"{Guid.NewGuid():N}@test.com";
        await _client.PostAsJsonAsync("api/auth/register", new RegisterRequest(email, "password123"));

        var response = await _client.PostAsJsonAsync("api/auth/login", new LoginRequest(email, "password345"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_UnknownEmail_ReturnsUnauthorized()
    {
        var response = await _client.PostAsJsonAsync("api/auth/login", new LoginRequest($"{Guid.NewGuid():N}@test.com", "password123"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
