using ASPCoreFirstApp.Models;
using ASPCoreFirstApp.Repositories;
using ASPCoreFirstApp.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace ASPCoreFirstApp.Services;

public sealed class RentalService(IMovieRepository movies, IGenericRepository<Rental> rentals,
    IGenericRepository<Customer> customers, ILogger<RentalService> logger) : IRentalService
{
    public async Task<string?> RentAsync(int movieId, int customerId)
    {
        try
        {
            if (!await customers.Query().AnyAsync(customer => customer.Id == customerId))
            {
                return "Le profil client est introuvable.";
            }

            var movie = await movies.GetByIdAsync(movieId);
            if (movie is null)
            {
                return "Ce film est introuvable.";
            }

            if (!movie.IsAvailable)
            {
                return "Ce film n’est plus disponible.";
            }

            movie.IsAvailable = false;
            await movies.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            logger.LogInformation("Conflit de concurrence lors de la réservation du film {MovieId}.", movieId);
            return "Le film a été modifié entre-temps. Vérifie sa disponibilité.";
        }
        catch (Exception exception) when (DatabaseFailure.IsDatabaseFailure(exception))
        {
            logger.LogError(exception, "Impossible de vérifier ou de réserver le film {MovieId}.", movieId);
            return "La réservation n’a pas pu être confirmée. Vérifie la disponibilité du film.";
        }

        var rental = new Rental { MovieId = movieId, CustomerId = customerId, RentedAt = DateTime.UtcNow };
        try
        {
            await rentals.AddAsync(rental);
            await rentals.SaveChangesAsync();
            return null;
        }
        catch (Exception exception) when (DatabaseFailure.IsDatabaseFailure(exception))
        {
            logger.LogWarning(exception, "L’écriture de la location du film {MovieId} a échoué.", movieId);
            try
            {
                // Une coupure peut arriver après le commit. Vérifier la ligne avant de libérer le film.
                if (await rentals.Query().AnyAsync(row => row.MovieId == rental.MovieId
                    && row.CustomerId == rental.CustomerId && row.RentedAt == rental.RentedAt))
                {
                    return null;
                }

                var released = await movies.Query().Where(movie => movie.Id == movieId && !movie.IsAvailable)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(movie => movie.IsAvailable, true));
                if (released == 1)
                {
                    return "La location n’a pas été enregistrée. Le film est de nouveau disponible.";
                }
            }
            catch (Exception compensationError) when (DatabaseFailure.IsDatabaseFailure(compensationError))
            {
                logger.LogError(compensationError, "Compensation impossible pour le film {MovieId}.", movieId);
            }

            return "Le résultat de la location est incertain. L’état du film doit être vérifié.";
        }
    }

    public async Task<List<RentalHistoryItemVm>> GetRentalHistoryAsync(int customerId) =>
        await AddMovieNamesAsync(await RentalsForCustomer(customerId).ToListAsync());

    public async Task<RentalHistoryItemVm?> GetRentalDetailsAsync(int id, int customerId)
    {
        var rental = await rentals.Query().SingleOrDefaultAsync(row => row.Id == id && row.CustomerId == customerId);
        if (rental is null)
        {
            return null;
        }

        var name = await movies.Query().Where(movie => movie.Id == rental.MovieId)
            .Select(movie => movie.Name).SingleOrDefaultAsync();
        return new RentalHistoryItemVm(rental.Id, name ?? UnknownMovie(rental.MovieId), rental.RentedAt);
    }

    public async Task<List<RentalHistoryItemVm>> GetLastRentalsAsync(int customerId, int n) =>
        n <= 0 ? [] : await AddMovieNamesAsync(await RentalsForCustomer(customerId).Take(n).ToListAsync());

    public async Task<List<MovieRentalCountVm>> GetMostRentedMoviesAsync(int top)
    {
        if (top <= 0)
        {
            return [];
        }

        var ranking = await rentals.Query()
            .GroupBy(rental => rental.MovieId)
            .Select(group => new { MovieId = group.Key, RentalCount = group.Count() })
            .OrderByDescending(movie => movie.RentalCount)
            .ThenBy(movie => movie.MovieId)
            .Take(top)
            .ToListAsync();
        var names = await FindMovieNamesAsync(ranking.Select(item => item.MovieId));

        return ranking.Select(item => new MovieRentalCountVm(item.MovieId,
            DisplayName(names, item.MovieId), item.RentalCount)).ToList();
    }

    public async Task<List<Movie>> GetNeverRentedMoviesAsync()
    {
        var rentedIds = await rentals.Query().Select(rental => rental.MovieId).Distinct().ToArrayAsync();
        var catalog = movies.Query().Include(movie => movie.Genre).OrderBy(movie => movie.Id);
        return rentedIds.Length == 0
            ? await catalog.ToListAsync()
            : await catalog.Where(movie => !EF.Parameter(rentedIds).Contains(movie.Id)).ToListAsync();
    }

    public async Task<double> GetAverageRentalsPerCustomerAsync()
    {
        var counts = rentals.Query().GroupBy(rental => rental.CustomerId)
            .Select(group => new { CustomerId = group.Key, Count = (double?)group.Count() });
        return await customers.Query()
            .LeftJoin(counts, customer => customer.Id, count => count.CustomerId,
                (customer, count) => count!.Count ?? 0)
            .AverageAsync(count => (double?)count) ?? 0;
    }

    private IOrderedQueryable<Rental> RentalsForCustomer(int customerId) => rentals.Query()
        .Where(rental => rental.CustomerId == customerId)
        .OrderByDescending(rental => rental.RentedAt)
        .ThenByDescending(rental => rental.Id);

    private async Task<List<RentalHistoryItemVm>> AddMovieNamesAsync(List<Rental> history)
    {
        var names = await FindMovieNamesAsync(history.Select(rental => rental.MovieId));
        return history.Select(rental => new RentalHistoryItemVm(rental.Id,
            DisplayName(names, rental.MovieId), rental.RentedAt)).ToList();
    }

    private Task<Dictionary<int, string>> FindMovieNamesAsync(IEnumerable<int> ids)
    {
        var movieIds = ids.Distinct().ToArray();
        if (movieIds.Length == 0)
        {
            return Task.FromResult(new Dictionary<int, string>());
        }

        return movies.Query().Where(movie => EF.Parameter(movieIds).Contains(movie.Id))
            .Select(movie => new { movie.Id, movie.Name })
            .ToDictionaryAsync(movie => movie.Id, movie => movie.Name);
    }

    private static string DisplayName(Dictionary<int, string> names, int movieId) =>
        names.GetValueOrDefault(movieId) ?? UnknownMovie(movieId);

    private static string UnknownMovie(int movieId) => $"Film #{movieId} (introuvable)";
}
