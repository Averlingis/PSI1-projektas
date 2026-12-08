using Microsoft.AspNetCore.Mvc;

using PSI1.Api.Helpers;
using PSI1.Api.Models;

namespace PSI1.Api.Controllers;

[ApiController]
[Route("api/categories")]
public class CategoriesController : ControllerBase
{
    // Returns all available categories defined in the Category enum.
    // Left open to anonymous users.
    [HttpGet]
    public IActionResult GetCategories()
    {
        return Ok(EnumValues<Category>.Names());
    }
}