using System.Data.Common;
using ASPCoreFirstApp.Data;
using ASPCoreFirstApp.Models;
using Microsoft.EntityFrameworkCore;

namespace ASPCoreFirstApp.Services;

public class RentalService
{
    private readonly ApplicationDbContext _catalog;
    private readonly RentalDbContext _rentals;
    private readonly ILogger<RentalService> _logger;

    public RentalService(ApplicationDbContext catalog, RentalDbContext rentals, ILogger<RentalService> logger)
    {
        _catalog = catalog;
        _rentals = rentals;
        _logger = logger;
    }

    public async Task<string?> RentAsync(int movieId, int customerId)
    {
        int reserved;
        try
        {
            if (!await _rentals.Customers.AnyAsync(customer => customer.Id == customerId))
            {
                return "Choisis un client existant pour la location.";
            }

            reserved = await _catalog.Movies.Where(movie => movie.Id == movieId && movie.IsAvailable)
                .ExecuteUpdateAsync(setters => setters.SetProperty(movie => movie.IsAvailable, false));
        }
        catch (Exception exception) when (IsDatabaseFailure(exception))
        {
            _logger.LogError(exception, "Impossible de vérifier ou de réserver le film {MovieId}.", movieId);
            return "La réservation n’a pas pu être confirmée. Vérifie la disponibilité du film.";
        }

        if (reserved == 0)
        {
            return "Ce film n’est plus disponible.";
        }

        var rental = new Rental
        {
            MovieId = movieId,
            CustomerId = customerId,
            RentedAt = DateTime.UtcNow
        };

        _rentals.Rentals.Add(rental);
        try
        {
            await _rentals.SaveChangesAsync();
            return null;
        }
        catch (Exception exception) when (IsDatabaseFailure(exception))
        {
            _logger.LogWarning(exception, "L’écriture de la location du film {MovieId} a échoué.", movieId);
            try
            {
                // Une coupure peut arriver après le commit. Vérifier la ligne avant de libérer le film.
                if (await _rentals.Rentals.AnyAsync(row => row.MovieId == rental.MovieId
                    && row.CustomerId == rental.CustomerId && row.RentedAt == rental.RentedAt))
                {
                    return null;
                }

                var released = await _catalog.Movies.Where(movie => movie.Id == movieId && !movie.IsAvailable)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(movie => movie.IsAvailable, true));
                if (released == 1)
                {
                    return "La location n’a pas été enregistrée. Le film est de nouveau disponible.";
                }
            }
            catch (Exception compensationError) when (IsDatabaseFailure(compensationError))
            {
                _logger.LogError(compensationError, "Compensation impossible pour le film {MovieId}.", movieId);
            }

            return "Le résultat de la location est incertain. L’état du film doit être vérifié.";
        }
    }

    internal static bool IsDatabaseFailure(Exception exception) =>
        exception is DbException or DbUpdateException or TimeoutException
            or InvalidOperationException { InnerException: DbException or TimeoutException };
}
