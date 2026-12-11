using Microsoft.AspNetCore.Mvc;

using PSI1.Api.Helpers;
using PSI1.Api.Models;

namespace PSI1.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CategoriesController : ControllerBase
{
    // The category names. It has no [Authorize], because the names aren't secret.
    [HttpGet]
    public ActionResult<List<string>> GetCategories()
    {
        return Ok(EnumValues<Category>.Names());
    }
}
