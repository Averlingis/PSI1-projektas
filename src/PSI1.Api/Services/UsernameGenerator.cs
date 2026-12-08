using Microsoft.EntityFrameworkCore;

using PSI1.Api.Data;
using PSI1.Api.DTOs;

namespace PSI1.Api.Services;

// Creates a unique username for a new user
// and the user can change it later on the profile page.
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

        // practically never reached: a random value that is unique for sure
        return $"{Prefix}{Guid.NewGuid():N}"[..UsernameRules.MaxLength];
    }

    // "user-" followed by 8 random digits, 100 million possible usernames
    public static string CreateCandidate() =>
        $"{Prefix}{Random.Shared.Next(100_000_000):D8}";
}