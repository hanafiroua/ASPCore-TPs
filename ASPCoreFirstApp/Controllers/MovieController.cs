using ASPCoreFirstApp.Models;
using ASPCoreFirstApp.Services;
using ASPCoreFirstApp.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace ASPCoreFirstApp.Controllers;

[Route("Movie")]
public class MovieController(IMovieService movies, GenreService genres, ReviewService reviews,
    CustomerService customers, IRentalService rentals) : Controller
{
    [HttpGet("")]
    [HttpGet("Index")]
    public async Task<IActionResult> Index(string? sortOrder, string? keyword, Guid? genreId,
        bool onlyAvailable = false, int page = 1, int pageSize = 5) =>
        View(await movies.GetCatalogAsync(sortOrder, page, pageSize, keyword, genreId, onlyAvailable));

    [HttpGet("released/{year:int:length(4)}/{month:int:range(1,12)?}")]
    public IActionResult ByRelease(int year, int? month) =>
        Content(month.HasValue ? $"Année : {year}, Mois : {month}" : $"Année : {year}");

    [HttpGet("Details/{id:int}")]
    public async Task<IActionResult> Details(int id)
    {
        var movie = await movies.GetDetailsAsync(id);
        return movie is null ? NotFound() : View(await LoadDetailsAsync(movie, new MovieReviewInput()));
    }

    [HttpPost("Reviews/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddReview([FromRoute] int id, [Bind(Prefix = "Input")] MovieReviewInput input)
    {
        var movie = await movies.GetDetailsAsync(id);
        if (movie is null)
        {
            return NotFound();
        }

        if (ModelState.IsValid)
        {
            var error = await reviews.AddAsync(id, input);
            if (error is null)
            {
                return RedirectToAction(nameof(Details), new { id });
            }

            ModelState.AddModelError(string.Empty, error);
        }

        return View(nameof(Details), await LoadDetailsAsync(movie, input));
    }

    [HttpPost("Rent/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Rent([FromRoute] int id, int customerId)
    {
        var error = await rentals.RentAsync(id, customerId);
        TempData[error is null ? "RentalSuccess" : "RentalError"] = error ?? "Location enregistrée.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet("Create")]
    public async Task<IActionResult> Create()
    {
        await SetGenreOptionsAsync(null);
        return View();
    }

    [HttpPost("Create")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Create([Bind("Name,GenreId")] Movie movie) =>
        SaveAsync(nameof(Create), movie, null);

    [HttpGet("Edit/{id:int}")]
    public async Task<IActionResult> Edit(int id)
    {
        var movie = await movies.GetDetailsAsync(id);
        if (movie is null)
        {
            return NotFound();
        }

        await SetGenreOptionsAsync(movie.GenreId);
        return View(movie);
    }

    [HttpPost("Edit/{id:int}")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Edit([FromRoute] int id, [Bind("Name,GenreId")] Movie input) =>
        SaveAsync(nameof(Edit), input, id);

    [HttpGet("Delete/{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var movie = await movies.GetDetailsAsync(id);
        if (movie is null)
        {
            return NotFound();
        }

        return movie.IsAvailable ? View(movie) : Conflict("Un film indisponible ne peut pas être supprimé.");
    }

    [HttpPost("Delete/{id:int}")]
    [ActionName(nameof(Delete))]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed([FromRoute] int id) => (await movies.DeleteAsync(id)) switch
    {
        CatalogWriteResult.Success => RedirectToAction(nameof(Index)),
        CatalogWriteResult.NotFound => NotFound(),
        _ => Conflict("Un film indisponible ne peut pas être supprimé.")
    };

    private async Task<IActionResult> SaveAsync(string view, Movie input, int? id)
    {
        if (ModelState.IsValid)
        {
            switch (await movies.SaveAsync(input, id))
            {
                case CatalogWriteResult.Success:
                    return RedirectToAction(nameof(Index));
                case CatalogWriteResult.NotFound:
                    return NotFound();
                case CatalogWriteResult.Conflict:
                    return Conflict("Le film a été modifié. Recharge la page avant de recommencer.");
                case CatalogWriteResult.InvalidName:
                    ModelState.AddModelError(nameof(Movie.Name), "Le nom du film doit contenir entre 2 et 100 caractères.");
                    break;
                case CatalogWriteResult.InvalidGenre:
                    ModelState.AddModelError(nameof(Movie.GenreId), "Ce genre est introuvable.");
                    break;
            }
        }

        input.Id = id.GetValueOrDefault();
        await SetGenreOptionsAsync(input.GenreId);
        return View(view, input);
    }

    private async Task SetGenreOptionsAsync(Guid? selectedGenreId)
    {
        ViewData[nameof(Movie.GenreId)] = new SelectList(await genres.GetGenresAsync(),
            nameof(Genre.Id), nameof(Genre.Name), selectedGenreId);
    }

    private async Task<MovieDetailsViewModel> LoadDetailsAsync(Movie movie, MovieReviewInput input)
    {
        var (list, average, unavailable) = await reviews.GetForMovieAsync(movie.Id);
        var model = new MovieDetailsViewModel
        {
            Movie = movie,
            Input = input,
            Reviews = list,
            AverageRating = average,
            ReviewsUnavailable = unavailable
        };

        if (movie.IsAvailable && await customers.GetRentalCustomersAsync() is { } rentalCustomers)
        {
            model.Customers = new SelectList(rentalCustomers, nameof(Customer.Id), nameof(Customer.Name)).ToList();
        }

        return model;
    }
}
