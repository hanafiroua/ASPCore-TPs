using ASPCoreFirstApp.Models;
using ASPCoreFirstApp.Data;
using ASPCoreFirstApp.Services;
using ASPCoreFirstApp.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using MongoDB.Driver;
namespace ASPCoreFirstApp.Controllers
{
    //routage conventionnel = configuration centralisée et uniforme

    //routage par attributs = contrôle précis au niveau des contrôleurs et des actions.
    [Route("Movie")]
    public class MovieController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly RentalDbContext _rentalDb;
        private readonly RentalService _rentals;
        private readonly IMongoCollection<MovieReview> _reviews;
        private readonly ILogger<MovieController> _logger;

        public MovieController(
            ApplicationDbContext db, RentalDbContext rentalDb, RentalService rentals,
            IMongoCollection<MovieReview> reviews, ILogger<MovieController> logger)
        {
            _db = db;
            _rentalDb = rentalDb;
            _rentals = rentals;
            _reviews = reviews;
            _logger = logger;
        }
        //une methode d'action , IActionResult represente un resultat HTTP: Vue , contemue texte ,redirection
        [HttpGet("")]
        [HttpGet("Index")]
        public async Task<IActionResult> Index(
            string? sortOrder, int page = 1, int pageSize = 5)
        {
            sortOrder = sortOrder is "id_desc" or "name_asc" or "name_desc" or "genre_asc" or "genre_desc"
                ? sortOrder
                : "id_asc";
            pageSize = Math.Clamp(pageSize, 1, 100);

            var query = _db.Movies.AsNoTracking();
            var movieCount = await query.CountAsync();
            var totalPages = Math.Max(1, (int)Math.Ceiling((double)movieCount / pageSize));
            page = Math.Clamp(page, 1, totalPages);

            var withGenres = query.Include(movie => movie.Genre);
            var sorted = sortOrder switch
            {
                "name_asc" => withGenres.OrderBy(movie => movie.Name).ThenBy(movie => movie.Id),
                "name_desc" => withGenres.OrderByDescending(movie => movie.Name).ThenBy(movie => movie.Id),
                "genre_asc" => withGenres.OrderBy(movie => movie.Genre!.Name).ThenBy(movie => movie.Id),
                "genre_desc" => withGenres.OrderByDescending(movie => movie.Genre!.Name).ThenBy(movie => movie.Id),
                "id_desc" => withGenres.OrderByDescending(movie => movie.Id),
                _ => withGenres.OrderBy(movie => movie.Id)
            };

            var movies = await sorted.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
            return View(new MovieIndexViewModel
            {
                Movies = movies,
                SortOrder = sortOrder,
                Page = page,
                PageSize = pageSize,
                TotalPages = totalPages
            });
        }
        [HttpGet("released/{year:int:length(4)}/{month:int:range(1,12)?}")]
        public IActionResult ByRelease(int year, int? month)
        {
            if (month == null)
            {
                return Content("Année : " + year);
            }

            return Content("Année : " + year +
                           ", Mois : " + month);
        }


        [HttpGet("Details/{id:int}")]
        public async Task<IActionResult> Details(int id)
        {
            var movie = await FindMovieWithGenreAsync(id);
            if (movie is null)
            {
                return NotFound();
            }

            return View(await LoadDetailsAsync(movie, new MovieReviewInput()));
        }

        [HttpPost("Reviews/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddReview([FromRoute] int id, [Bind(Prefix = "Input")] MovieReviewInput input)
        {
            var movie = await FindMovieWithGenreAsync(id);
            if (movie is null)
            {
                return NotFound();
            }

            var comment = string.IsNullOrWhiteSpace(input.Comment) ? null : input.Comment.Trim();
            var tags = input.Tags?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (input.Rating is null && comment is null && (tags is null || tags.Length == 0))
            {
                ModelState.AddModelError(string.Empty, "Ajoute au moins une note, un commentaire ou une étiquette.");
            }

            if (ModelState.IsValid)
            {
                var review = new MovieReview
                {
                    MovieId = id,
                    Rating = input.Rating,
                    Comment = comment,
                    Tags = tags is { Length: > 0 } ? tags : null,
                    IsSpoiler = input.IsSpoiler ? true : null,
                    Language = string.IsNullOrWhiteSpace(input.Language) ? null : input.Language.Trim()
                };

                try
                {
                    await _reviews.InsertOneAsync(review);
                    return RedirectToAction(nameof(Details), new { id });
                }
                catch (Exception exception) when (exception is MongoException or TimeoutException)
                {
                    _logger.LogWarning(exception, "Impossible d’enregistrer l’avis du film {MovieId}.", id);
                    ModelState.AddModelError(string.Empty, "Impossible d’enregistrer l’avis pour le moment.");
                }
            }

            return View(nameof(Details), await LoadDetailsAsync(movie, input));
        }

        [HttpPost("Rent/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Rent([FromRoute] int id, int customerId)
        {
            var error = await _rentals.RentAsync(id, customerId);
            if (error is null)
            {
                TempData["RentalSuccess"] = "Location enregistrée.";
            }
            else
            {
                TempData["RentalError"] = error;
            }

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
        public async Task<IActionResult> Create([Bind("Name,GenreId")] Movie movie)
        {
            if (!await IsValidMovieAsync(movie))
            {
                await SetGenreOptionsAsync(movie.GenreId);
                return View(movie);
            }

            movie.Name = movie.Name.Trim();
            movie.IsAvailable = true;
            _db.Movies.Add(movie);
            await _db.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        [HttpGet("Edit/{id:int}")]
        public async Task<IActionResult> Edit(int id)
        {
            var movie = await _db.Movies.AsNoTracking()
                .FirstOrDefaultAsync(movie => movie.Id == id);
            if (movie is null)
            {
                return NotFound();
            }

            await SetGenreOptionsAsync(movie.GenreId);
            return View(movie);
        }

        [HttpPost("Edit/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit([FromRoute] int id, [Bind("Name,GenreId")] Movie input)
        {
            var movie = await _db.Movies.FindAsync(id);
            if (movie is null)
            {
                return NotFound();
            }

            if (!await IsValidMovieAsync(input))
            {
                input.Id = id;
                await SetGenreOptionsAsync(input.GenreId);
                return View(input);
            }

            movie.Name = input.Name.Trim();
            movie.GenreId = input.GenreId;
            try
            {
                await _db.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                return NotFound();
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpGet("Delete/{id:int}")]
        public async Task<IActionResult> Delete(int id)
        {
            var movie = await FindMovieWithGenreAsync(id);
            if (movie is null)
            {
                return NotFound();
            }

            return movie.IsAvailable ? View(movie) : Conflict("Un film indisponible ne peut pas être supprimé.");
        }

        [HttpPost("Delete/{id:int}")]
        [ActionName(nameof(Delete))]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed([FromRoute] int id)
        {
            var deleted = await _db.Movies.Where(movie => movie.Id == id && movie.IsAvailable)
                .ExecuteDeleteAsync();
            if (deleted == 1)
            {
                return RedirectToAction(nameof(Index));
            }

            return await _db.Movies.AnyAsync(movie => movie.Id == id)
                ? Conflict("Un film indisponible ne peut pas être supprimé.")
                : NotFound();
        }

        private async Task<bool> IsValidMovieAsync(Movie movie)
        {
            if (ModelState.IsValid && movie.Name.Trim().Length < 2)
            {
                ModelState.AddModelError(nameof(Movie.Name), "Le nom du film doit contenir entre 2 et 100 caractères.");
            }

            if (ModelState.IsValid && !await _db.Genres.AnyAsync(genre => genre.Id == movie.GenreId))
            {
                ModelState.AddModelError(nameof(Movie.GenreId), "Ce genre est introuvable.");
            }

            return ModelState.IsValid;
        }

        private async Task SetGenreOptionsAsync(Guid? selectedGenreId)
        {
            var genres = await _db.Genres.AsNoTracking().OrderBy(genre => genre.Name)
                .ToListAsync();
            ViewData[nameof(Movie.GenreId)] = new SelectList(genres, nameof(Genre.Id), nameof(Genre.Name), selectedGenreId);
        }

        private Task<Movie?> FindMovieWithGenreAsync(int id)
        {
            return _db.Movies.AsNoTracking().Include(movie => movie.Genre)
                .FirstOrDefaultAsync(movie => movie.Id == id);
        }

        private async Task<MovieDetailsViewModel> LoadDetailsAsync(Movie movie, MovieReviewInput input)
        {
            var model = new MovieDetailsViewModel
            {
                Movie = movie,
                Input = input
            };

            if (movie.IsAvailable)
            {
                model.Customers = await LoadRentalCustomersAsync();
            }

            try
            {
                model.Reviews = await _reviews.Find(review => review.MovieId == movie.Id)
                    .SortByDescending(review => review.Id).ToListAsync();
            }
            catch (Exception exception) when (exception is MongoException or TimeoutException)
            {
                _logger.LogWarning(exception, "Impossible de lire les avis du film {MovieId}.", movie.Id);
                model.ReviewsUnavailable = true;
            }

            return model;
        }

        private async Task<List<SelectListItem>?> LoadRentalCustomersAsync()
        {
            try
            {
                return await _rentalDb.Customers.AsNoTracking().OrderBy(customer => customer.Name)
                    .ThenBy(customer => customer.Id)
                    .Select(customer => new SelectListItem(customer.Name, customer.Id.ToString()))
                    .ToListAsync();
            }
            catch (Exception exception) when (RentalService.IsDatabaseFailure(exception))
            {
                _logger.LogWarning(exception, "Impossible de charger les clients pour la location.");
                return null;
            }
        }
    }
}
