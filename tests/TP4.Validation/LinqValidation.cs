using System.Globalization;
using ASPCoreFirstApp.Data;
using ASPCoreFirstApp.Models;
using ASPCoreFirstApp.Repositories;
using ASPCoreFirstApp.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

internal static class LinqValidation
{
    public static async Task RunAsync(ValidationDatabases databases, string output)
    {
        using var trace = new StreamWriter(Path.Combine(output, "09-requetes-linq.txt"));
        await using var catalog = databases.Catalog();
        await using var rentalDb = databases.Rental();
        await catalog.Database.MigrateAsync();
        await rentalDb.Database.MigrateAsync();
        var actionMovies = await catalog.Movies.CountAsync();
        var customerCount = await rentalDb.Customers.CountAsync();
        Check(actionMovies == 5 && customerCount == 5, "TP1 à TP3", $"{actionMovies} films et {customerCount} clients initiaux");

        var adventure = new Genre { Name = "TP4 Aventure" };
        var comedy = new Genre { Name = "TP4 Comédie" };
        var empty = new Genre { Name = "TP4 Vide" };
        catalog.Genres.AddRange(adventure, comedy, empty);
        var atlas = new Movie { Name = "TP4 Atlas", Genre = adventure };
        var otherAtlas = new Movie { Name = "TP4 Atlas", Genre = comedy };
        var boreal = new Movie { Name = "TP4 Boréal", Genre = adventure };
        var cite = new Movie { Name = "TP4 Cité", Genre = adventure, IsAvailable = false };
        catalog.Movies.AddRange(atlas, otherAtlas, boreal, cite);
        await catalog.SaveChangesAsync();

        var start = new DateTime(2026, 11, 30, 10, 0, 0, DateTimeKind.Utc);
        const int deletedMovieId = int.MaxValue;
        rentalDb.Rentals.AddRange(
            new Rental { MovieId = cite.Id, CustomerId = 1, RentedAt = start },
            new Rental { MovieId = cite.Id, CustomerId = 2, RentedAt = start.AddDays(1) },
            new Rental { MovieId = deletedMovieId, CustomerId = 1, RentedAt = start.AddDays(2) });
        await rentalDb.SaveChangesAsync();

        var counter = new SqlReaderCounter();
        await using var readCatalog = databases.Catalog(counter);
        await using var readRental = databases.Rental(counter);
        var movieRepository = new MovieRepository(readCatalog);
        var genreRepository = new GenericRepository<Genre>(readCatalog);
        var movies = new MovieService(movieRepository, genreRepository);
        var genres = new GenreService(genreRepository, movieRepository);
        var rentals = new RentalService(movieRepository, new RentalRepository<Rental>(readRental),
            new RentalRepository<Customer>(readRental), NullLogger<RentalService>.Instance);

        var selected = await movies.GetCatalogAsync("name_asc", 1, 10, null, adventure.Id, false);
        Check(selected.Movies.Select(movie => movie.Id).SequenceEqual([atlas.Id, boreal.Id, cite.Id]) &&
            (await movies.GetCatalogAsync(null, 8, 5, null, empty.Id, false)).Movies.Count == 0,
            "01", $"{adventure.Name} → {string.Join(", ", selected.Movies.Select(movie => movie.Name))} ; genre vide → 0");

        var ordered = await movies.GetMoviesOrderedAsync();
        var ties = ordered.Where(movie => movie.Name == atlas.Name).Select(movie => movie.Genre!.Name).ToArray();
        Check(ties.SequenceEqual([adventure.Name, comedy.Name]) &&
            ordered.FindIndex(movie => movie.Id == atlas.Id) < ordered.FindIndex(movie => movie.Id == boreal.Id),
            "02", $"{atlas.Name} → {string.Join(" puis ", ties)} ; Atlas précède Boréal");

        var byGenre = await movies.GetByGenreAsync(comedy.Id);
        Check(byGenre is [{ Genre.Name: "TP4 Comédie" }] && byGenre[0].Id == otherAtlas.Id &&
            (await movies.GetByGenreAsync(Guid.Empty)).Count == 0,
            "03", $"{comedy.Name} → {byGenre.Count} film, genre chargé ; Guid vide → 0");

        var pagedQuery = movies.AvailableGenrePageQuery(adventure.Id, 2, 1);
        var unpagedQuery = movies.AvailableGenreQuery(adventure.Id);
        var sqlPaged = pagedQuery.ToQueryString();
        var sqlUnpaged = unpagedQuery.ToQueryString();
        var materializedTooSoon = unpagedQuery.ToList();
        var inMemoryPage = materializedTooSoon.Skip(1).Take(1).ToList();
        var serverPage = await movies.GetAvailableMoviesByGenreAsync(adventure.Id, 2, 1);
        var available = await movieRepository.GetAvailableAsync();
        Check(serverPage.Count == 1 && serverPage[0].Id == boreal.Id && inMemoryPage.Single().Id == boreal.Id &&
            sqlPaged.Contains("OFFSET") && sqlPaged.Contains("FETCH NEXT") && !sqlUnpaged.Contains("OFFSET") &&
            (await movies.GetAvailableMoviesByGenreAsync(adventure.Id, 3, 1)).Count == 0 &&
            available.All(movie => movie.IsAvailable && movie.Genre is not null),
            "04", $"Page 2/1 → {serverPage[0].Name} ; page 3 → 0 ; ToList précoce → {materializedTooSoon.Count} lignes");
        File.WriteAllText(Path.Combine(output, "10-pagination-sql.txt"),
            $"Pagination côté SQL Server (ToQueryString)\n{sqlPaged}\n\n" +
            $"ToList() avant Skip/Take (ToQueryString avant matérialisation)\n{sqlUnpaged}\n\n" +
            $"Lignes ramenées : {serverPage.Count} paginée côté SQL, {materializedTooSoon.Count} avant pagination mémoire.\n");

        var projected = await movies.GetMovieListAsync();
        var projection = projected.Single(movie => movie.Name == cite.Name);
        Check(projection.GenreName == adventure.Name && !projection.IsAvailable,
            "05", $"{projected.Count} DTO ; {projection.Name} / {projection.GenreName} / indisponible");

        var counts = await movies.GetMovieCountByGenreAsync();
        Check(counts.First().MovieCount == 3 && counts.Single(genre => genre.GenreId == empty.Id).MovieCount == 0 &&
            counts.Select(genre => genre.MovieCount).SequenceEqual(counts.Select(genre => genre.MovieCount).OrderDescending()),
            "06", $"{counts[0].GenreName} = {counts[0].MovieCount} ; {empty.Name} = 0");

        var matched = await movies.SearchAsync(" aTLaS ", comedy.Id, true);
        Check(matched.Count == 1 && matched[0].Id == otherAtlas.Id &&
            (await movies.SearchAsync("cITÉ", adventure.Id, true)).Count == 0 &&
            (await movies.SearchAsync("cITÉ", null, false)).Single().Id == cite.Id &&
            (await movies.SearchAsync(" ", null, false)).Count == projected.Count &&
            (await movies.SearchAsync("%", null, false)).Count == 0,
            "07", $"« aTLaS » + {comedy.Name} + disponible → {matched[0].Name} ; Cité disponible → 0");

        Check(await genres.CanDeleteGenreAsync(empty.Id) && !await genres.CanDeleteGenreAsync(adventure.Id) &&
            !await genres.CanDeleteGenreAsync(Guid.Empty),
            "08", $"{empty.Name} → vrai ; {adventure.Name} et genre inconnu → faux");

        var last = await rentals.GetLastRentalsAsync(1, 1);
        Check(last.Count == 1 && last[0].RentedAt == start.AddDays(2) && last[0].MovieName.Contains("introuvable") &&
            (await rentals.GetLastRentalsAsync(1, 0)).Count == 0 && (await rentals.GetLastRentalsAsync(3, 1)).Count == 0,
            "09", $"Client 1, n=1 → {last[0].RentedAt:yyyy-MM-dd HH:mm} UTC, {last[0].MovieName} ; n=0 → 0");

        var ranking = await rentals.GetMostRentedMoviesAsync(1);
        Check(ranking is [{ RentalCount: 2 }] && ranking[0].MovieId == cite.Id &&
            (await rentals.GetMostRentedMoviesAsync(0)).Count == 0,
            "10", $"Top 1 → {ranking[0].MovieName} ({ranking[0].RentalCount}) ; top 0 → 0");

        var never = await rentals.GetNeverRentedMoviesAsync();
        Check(never.All(movie => movie.Id != cite.Id) && never.Any(movie => movie.Id == atlas.Id) &&
            never.Count == projected.Count - 1,
            "11", $"{never.Count} films jamais loués, dont {atlas.Name} ; {cite.Name} absent");

        var average = await rentals.GetAverageRentalsPerCustomerAsync();
        Check(Math.Abs(average - 3.0 / customerCount) < 1e-9, "12",
            $"3 locations / {customerCount} clients, zéros compris → {average.ToString("0.0", CultureInfo.GetCultureInfo("fr-FR"))}");

        var beforeHistory = counter.Count;
        var history = await rentals.GetRentalHistoryAsync(1);
        var historyQueries = counter.Count - beforeHistory;
        var beforeEmpty = counter.Count;
        var noHistory = await rentals.GetRentalHistoryAsync(3);
        Check(history.Count == 2 && history[1].MovieName == cite.Name && historyQueries == 2 &&
            noHistory.Count == 0 && counter.Count - beforeEmpty == 1,
            "Q4", $"Client 1 → {history.Count} locations, {historyQueries} commandes SQL ; client 3 → 1 commande, 0 ligne");

        var dependencyErrors = ValidateLifetimes(databases);
        File.WriteAllLines(Path.Combine(output, "11-injection-dependances.txt"), dependencyErrors);
        return;

        void Check(bool success, string name, string details)
        {
            var line = $"{name} {(success ? "réussi" : "échoué")} | {details}";
            trace.WriteLine(line);
            Console.WriteLine(line);
            if (!success)
            {
                throw new InvalidOperationException($"Vérification en échec : {name}.");
            }
        }
    }

    private static string[] ValidateLifetimes(ValidationDatabases databases)
    {
        var services = new ServiceCollection();
        services.AddDbContext<ApplicationDbContext>(options => options.UseSqlServer(databases.Connection("Catalog")));
        services.AddDbContext<RentalDbContext>(options => options.UseSqlServer(databases.Connection("Rental")));
        services.AddScoped<DbContextProbe>();
        services.AddScoped(typeof(IGenericRepository<>), typeof(GenericRepository<>));
        services.AddScoped<IMovieRepository, MovieRepository>();
        services.AddSingleton<IMovieService, MovieService>();
        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();
        var unresolved = ExpectError(() => scope.ServiceProvider.GetRequiredService<DbContextProbe>(), "Unable to resolve");
        var captive = ExpectError(() => scope.ServiceProvider.GetRequiredService<IMovieService>(), "Cannot consume scoped");

        services.AddScoped<IMovieService, MovieService>();
        using var corrected = services.BuildServiceProvider(validateScopes: true);
        using var first = corrected.CreateScope();
        using var second = corrected.CreateScope();
        var sameScope = ReferenceEquals(first.ServiceProvider.GetRequiredService<IMovieService>(),
            first.ServiceProvider.GetRequiredService<IMovieService>());
        var differentScopes = !ReferenceEquals(first.ServiceProvider.GetRequiredService<IMovieService>(),
            second.ServiceProvider.GetRequiredService<IMovieService>());
        if (!sameScope || !differentScopes)
        {
            throw new InvalidOperationException("Durée de vie Scoped non confirmée.");
        }

        return [$"Q1 {unresolved}", $"Q5 {captive}", $"Après correction : même portée = {sameScope}, portées distinctes = {differentScopes}."];
    }

    private static string ExpectError(Action resolve, string message)
    {
        try
        {
            resolve();
        }
        catch (InvalidOperationException exception) when (exception.Message.Contains(message))
        {
            return $"{exception.GetType().Name}: {exception.Message}";
        }

        throw new InvalidOperationException($"Erreur attendue : {message}.");
    }

    private sealed record DbContextProbe(DbContext Context);
}
