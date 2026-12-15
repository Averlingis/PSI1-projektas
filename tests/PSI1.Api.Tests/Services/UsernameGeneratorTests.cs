using System.Text.RegularExpressions;

using PSI1.Api.DTOs;
using PSI1.Api.Services;

namespace PSI1.Api.Tests.Services;

public class UsernameGeneratorTests
{
    [Fact]
    public void CreateCandidate_IsUserFollowedByEightDigits()
    {
        var candidate = UsernameGenerator.CreateCandidate();

        Assert.Matches(new Regex(@"^user-\d{8}$"), candidate);
    }

    [Fact]
    public void CreateCandidate_FollowsUsernameRules()
    {
        var candidate = UsernameGenerator.CreateCandidate();

        Assert.InRange(candidate.Length, UsernameRules.MinLength, UsernameRules.MaxLength);
        Assert.Matches(new Regex(UsernameRules.AllowedCharacters), candidate);
    }
}
