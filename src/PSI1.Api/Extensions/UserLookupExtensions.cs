using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

using Microsoft.EntityFrameworkCore;

using PSI1.Api.Data;
using PSI1.Api.Exceptions;
using PSI1.Api.Models;

namespace PSI1.Api.Extensions;

public static class UserLookupExtensions
{
    public static int GetUserId(this ClaimsPrincipal principal)
    {
        // The JWT handler renames "sub" to NameIdentifier by default, so both names are read.
        var userIdClaim = principal.FindFirstValue(JwtRegisteredClaimNames.Sub)
            ?? principal.FindFirstValue(ClaimTypes.NameIdentifier);

        if (!int.TryParse(userIdClaim, out var userId))
        {
            throw new InvalidTokenException();
        }

        return userId;
    }

    // The token can outlive the user, so a valid token of a deleted user throws UserNotFoundException.
    public static async Task<User> GetCurrentUserAsync(this AppDbContext db, ClaimsPrincipal principal)
    {
        var userId = principal.GetUserId();

        return await db.Users.FirstOrDefaultAsync(u => u.Id == userId)
            ?? throw new UserNotFoundException();
    }
}
