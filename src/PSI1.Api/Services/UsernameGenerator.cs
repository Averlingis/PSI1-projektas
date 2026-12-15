using Microsoft.EntityFrameworkCore;

using PSI1.Api.Data;

namespace PSI1.Api.Services;

// Creates a unique username for a new user.
// The user can change it later on the profile page.
public class UsernameGenerator
{
    private const string Prefix = "user-";
    private const int MaxAttempts = 10;

    private readonly AppDbContext _db;

    public UsernameGenerator(AppDbContext db)
    {
        _db = db;
    }

    public async Task<string> GenerateAsync()
    {
        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            var candidate = CreateCandidate();

            if (!await _db.Users.AnyAsync(u => u.Username == candidate))
            {
                return candidate;
            }
        }

        // Ten taken usernames in a row out of 100 million means something is wrong, so it fails loudly.
        throw new InvalidOperationException("Could not generate a unique username.");
    }

    // "user-" followed by 8 random digits, so there are 100 million possible usernames. Public for the tests.
    public static string CreateCandidate() =>
        $"{Prefix}{Random.Shared.Next(100_000_000):D8}";
}
