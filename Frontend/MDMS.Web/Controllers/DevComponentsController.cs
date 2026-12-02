using MDMS.Web.ViewModels.Shared;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.Web.Controllers;

/// <summary>Serves the illustrative reusable-component gallery in Development only.</summary>
[Route("dev/components")]
public sealed class DevComponentsController(IWebHostEnvironment environment) : Controller
{
    [HttpGet("")]
    public IActionResult Index()
    {
        if (!environment.IsDevelopment())
        {
            return NotFound();
        }

        return View("~/Views/Dev/Components.cshtml", DevComponentsGalleryViewModel.CreateSample());
    }
}
