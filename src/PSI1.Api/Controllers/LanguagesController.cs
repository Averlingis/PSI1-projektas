using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using PSI1.Api.Data;
using PSI1.Api.DTOs;
using PSI1.Api.Extensions;
using PSI1.Api.Helpers;
using PSI1.Api.Models;

namespace PSI1.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class LanguagesController : ControllerBase
{
    private readonly AppDbContext _db;

    public LanguagesController(AppDbContext db)
    {
        _db = db;
    }

    // The language names. It has no [Authorize], so the sign-up screen can list them before login.
    [HttpGet]
    public ActionResult<List<string>> GetLanguages()
    {
        return Ok(EnumValues<Language>.Names());
    }

    // Saves the user's learning language and returns it.
    [Authorize]
    [HttpPut("select")]
    public async Task<IActionResult> SelectLanguage(LanguageSelectionRequest request)
    {
        var user = await _db.GetCurrentUserAsync(User);

        user.LearningLanguage = request.Language;

        await _db.SaveChangesAsync();

        return Ok(new
        {
            message = $"Learning language changed to: {request.Language}.",
            language = request.Language.ToString()
        });
    }

    // The user's learning language. The user comes from the token, so nobody can ask for someone else's.
    [Authorize]
    [HttpGet("selected")]
    public async Task<IActionResult> GetSelectedLanguage()
    {
        var user = await _db.GetCurrentUserAsync(User);

        return Ok(new
        {
            language = user.LearningLanguage?.ToString()
        });
    }
}
