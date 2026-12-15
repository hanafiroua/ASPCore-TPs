using ASPCoreFirstApp.Models;
using ASPCoreFirstApp.Services;
using Microsoft.AspNetCore.Mvc;

namespace ASPCoreFirstApp.Controllers;

public class GenreController(GenreService genres) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index() => View(await genres.GetGenresAsync());

    [HttpGet]
    public IActionResult Create() => View();

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("Name")] Genre genre)
    {
        if (ModelState.IsValid)
        {
            if (await genres.SaveAsync(genre) == CatalogWriteResult.Success)
            {
                return RedirectToAction(nameof(Index));
            }

            ModelState.AddModelError(nameof(Genre.Name), "Saisis le nom du genre.");
        }

        return View(genre);
    }
}
