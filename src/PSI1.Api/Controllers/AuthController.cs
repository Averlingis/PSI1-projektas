using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using PSI1.Api.Data;
using PSI1.Api.DTOs; 
using PSI1.Api.Models; 
using PSI1.Api.Services; 

namespace PSI1.Api.Controllers;

// Registration and login. Neither has [Authorize], because the user has no token yet.
[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly JwtTokenService _tokenService;
    private readonly UsernameGenerator _usernameGenerator;

    public AuthController(AppDbContext db, JwtTokenService tokenService, UsernameGenerator usernameGenerator)
    {
        _db = db;
        _tokenService = tokenService;
        _usernameGenerator = usernameGenerator;
    }

    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequest request)
    {
        // The unique index would reject a duplicate too, but this check gives a clear 409 message.
        var emailExists = await _db.Users.AnyAsync(u => u.Email.ToLower() == request.Email.ToLower());
        if (emailExists)
        {
            return Conflict(new { message = "Email already registered." });
        }

        var user = new User
        {
            // Emails are saved in lowercase, so the same address in another case is a duplicate.
            Email = request.Email.ToLower(),
            // A unique username is generated. The user can change it on the profile page.
            Username = await _usernameGenerator.GenerateAsync(),
            // BCrypt adds a random salt and stores it inside the hash.
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password)
        };

        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        return StatusCode(StatusCodes.Status201Created, new { message = "Account created." });
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == request.Email.ToLower());

        // The same message for a wrong email and a wrong password, so nobody can find out which emails are registered.
        if (user is null || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
        {
            return Unauthorized(new { message = "Invalid email or password." });
        }

        var token = _tokenService.CreateToken(user);

        return Ok(new { token });
    }
}