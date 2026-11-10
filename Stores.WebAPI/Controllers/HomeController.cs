using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Stores.WebAPI.Controllers;

public class HomeController : ControllerBase
{
    [HttpGet]
    [Route("api/home")]
    public IActionResult Index()
    {
        return Ok(new { message = "Welcome to Stores.MVC API!" });
    }
}