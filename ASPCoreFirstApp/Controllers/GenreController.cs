using ASPCoreFirstApp.Models;
using ASPCoreFirstApp.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ASPCoreFirstApp.Controllers;

public class GenreController(GenreService genres) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index() => View(await genres.GetGenresAsync());

    [Authorize(Roles = AppRoles.Admin)]
    [HttpGet]
    public IActionResult Create() => View();

    [Authorize(Roles = AppRoles.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Create([Bind("Name")] Genre genre) => SaveAsync(nameof(Create), genre, null);

    [Authorize(Roles = AppRoles.Admin)]
    [HttpGet]
    public async Task<IActionResult> Edit(Guid id)
    {
        var genre = await genres.GetByIdAsync(id);
        return genre is null ? NotFound() : View(genre);
    }

    [Authorize(Roles = AppRoles.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Edit([FromRoute] Guid id, [Bind("Name")] Genre genre) =>
        SaveAsync(nameof(Edit), genre, id);

    [Authorize(Roles = AppRoles.Admin)]
    [HttpGet]
    public async Task<IActionResult> Delete(Guid id)
    {
        var genre = await genres.GetByIdAsync(id);
        if (genre is null)
        {
            return NotFound();
        }

        return await genres.CanDeleteGenreAsync(id) ? View(genre) : Conflict("Ce genre contient des films.");
    }

    [Authorize(Roles = AppRoles.Admin)]
    [HttpPost]
    [ActionName(nameof(Delete))]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed([FromRoute] Guid id) => (await genres.DeleteAsync(id)) switch
    {
        CatalogWriteResult.Success => RedirectToAction(nameof(Index)),
        CatalogWriteResult.NotFound => NotFound(),
        _ => Conflict("Ce genre contient des films.")
    };

    private async Task<IActionResult> SaveAsync(string view, Genre input, Guid? id)
    {
        if (ModelState.IsValid)
        {
            switch (await genres.SaveAsync(input, id))
            {
                case CatalogWriteResult.Success:
                    return RedirectToAction(nameof(Index));
                case CatalogWriteResult.NotFound:
                    return NotFound();
                case CatalogWriteResult.InvalidName:
                    ModelState.AddModelError(nameof(Genre.Name), "Saisis le nom du genre.");
                    break;
            }
        }

        input.Id = id.GetValueOrDefault();
        return View(view, input);
    }
}
