using System.Net;
using System.Net.Http.Json;


namespace PSI1.Api.Tests.Controllers;

public class CategoriesControllerTests : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client;

    public CategoriesControllerTests(ApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    // ---------- GET /api/categories ----------
    [Fact]
    public async Task GetCategories_WithoutToken_ReturnsAllCategories()
    {
        var response = await _client.GetAsync("api/categories");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var categories = await response.Content.ReadFromJsonAsync<string[]>();
        Assert.Equal(
        new[]
        {
            "Nature", "Culture", "Food", "Travel", "Work", "Health",
            "Home", "Shopping", "Education", "Technology", "Sports", "Family"
        },
        categories);
    }
}
