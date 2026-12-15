using ASPCoreFirstApp.Models;
using ASPCoreFirstApp.Repositories;
using ASPCoreFirstApp.ViewModels;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ASPCoreFirstApp.Services;

public sealed class MovieService(IMovieRepository movies, IGenericRepository<Genre> genres) : IMovieService
{
    public async Task<MovieIndexViewModel> GetCatalogAsync(string? sortOrder, int page, int pageSize,
        string? keyword, Guid? genreId, bool onlyAvailable)
    {
        sortOrder = sortOrder is "id_desc" or "name_asc" or "name_desc" or "genre_asc" or "genre_desc"
            ? sortOrder : "id_asc";
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = FilterMovies(keyword, genreId, onlyAvailable);
        var movieCount = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling((double)movieCount / pageSize));
        page = Math.Clamp(page, 1, totalPages);
        var withGenres = query.Include(movie => movie.Genre);
        var sorted = sortOrder switch
        {
            "name_asc" => OrderByName(withGenres),
            "name_desc" => withGenres.OrderByDescending(movie => movie.Name).ThenBy(movie => movie.Id),
            "genre_asc" => withGenres.OrderBy(movie => movie.Genre!.Name).ThenBy(movie => movie.Id),
            "genre_desc" => withGenres.OrderByDescending(movie => movie.Genre!.Name).ThenBy(movie => movie.Id),
            "id_desc" => withGenres.OrderByDescending(movie => movie.Id),
            _ => withGenres.OrderBy(movie => movie.Id)
        };

        return new MovieIndexViewModel
        {
            Movies = await Page(sorted, page, pageSize).ToListAsync(),
            Genres = await genres.Query().OrderBy(genre => genre.Name).ToListAsync(),
            SortOrder = sortOrder,
            Page = page,
            PageSize = pageSize,
            TotalPages = totalPages,
            Keyword = keyword,
            GenreId = genreId,
            OnlyAvailable = onlyAvailable
        };
    }

    public Task<List<Movie>> GetMoviesOrderedAsync() =>
        OrderByName(movies.Query().Include(movie => movie.Genre)).ToListAsync();

    public Task<List<Movie>> GetByGenreAsync(Guid genreId) => movies.GetByGenreAsync(genreId);

    public Task<List<Movie>> GetAvailableMoviesByGenreAsync(Guid genreId, int page, int pageSize) =>
        AvailableGenrePageQuery(genreId, page, pageSize).ToListAsync();

    internal IOrderedQueryable<Movie> AvailableGenreQuery(Guid genreId) =>
        OrderByName(FilterMovies(null, genreId, true).Include(movie => movie.Genre));

    internal IQueryable<Movie> AvailableGenrePageQuery(Guid genreId, int page, int pageSize) =>
        Page(AvailableGenreQuery(genreId), Math.Max(1, page), Math.Clamp(pageSize, 1, 100));

    public Task<List<MovieListItemVm>> GetMovieListAsync() => movies.Query()
        .OrderBy(movie => movie.Id)
        .Select(movie => new MovieListItemVm(movie.Name, movie.Genre!.Name, movie.IsAvailable))
        .ToListAsync();

    public Task<List<GenreMovieCountVm>> GetMovieCountByGenreAsync()
    {
        var counts = movies.Query()
            .GroupBy(movie => movie.GenreId)
            .Select(group => new { GenreId = group.Key, MovieCount = (int?)group.Count() });

        return genres.Query()
            .LeftJoin(counts, genre => genre.Id, count => count.GenreId,
                (genre, count) => new { genre.Id, genre.Name, MovieCount = count!.MovieCount ?? 0 })
            .OrderByDescending(genre => genre.MovieCount)
            .ThenBy(genre => genre.Name)
            .Select(genre => new GenreMovieCountVm(genre.Id, genre.Name, genre.MovieCount))
            .ToListAsync();
    }

    public Task<List<Movie>> SearchAsync(string? keyword, Guid? genreId, bool onlyAvailable) =>
        OrderByName(FilterMovies(keyword, genreId, onlyAvailable).Include(movie => movie.Genre)).ToListAsync();

    public Task<Movie?> GetDetailsAsync(int id) => movies.Query().Include(movie => movie.Genre)
        .FirstOrDefaultAsync(movie => movie.Id == id);

    public async Task<CatalogWriteResult> SaveAsync(Movie input, int? id = null)
    {
        var name = input.Name.Trim();
        if (name.Length is < 2 or > 100)
        {
            return CatalogWriteResult.InvalidName;
        }

        if (!await genres.Query().AnyAsync(genre => genre.Id == input.GenreId))
        {
            return CatalogWriteResult.InvalidGenre;
        }

        var movie = id.HasValue ? await movies.GetByIdAsync(id.Value) : new Movie();
        if (movie is null)
        {
            return CatalogWriteResult.NotFound;
        }

        movie.Name = name;
        movie.GenreId = input.GenreId;
        if (!id.HasValue)
        {
            await movies.AddAsync(movie);
        }

        try
        {
            await movies.SaveChangesAsync();
            return CatalogWriteResult.Success;
        }
        catch (DbUpdateConcurrencyException)
        {
            return await movies.Query().AnyAsync(current => current.Id == id)
                ? CatalogWriteResult.Conflict : CatalogWriteResult.NotFound;
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 547 })
        {
            return CatalogWriteResult.InvalidGenre;
        }
    }

    public async Task<CatalogWriteResult> DeleteAsync(int id)
    {
        var deleted = await movies.Query().Where(movie => movie.Id == id && movie.IsAvailable)
            .ExecuteDeleteAsync();
        if (deleted == 1)
        {
            return CatalogWriteResult.Success;
        }

        return await movies.Query().AnyAsync(movie => movie.Id == id)
            ? CatalogWriteResult.Conflict : CatalogWriteResult.NotFound;
    }

    private IQueryable<Movie> FilterMovies(string? keyword, Guid? genreId, bool onlyAvailable)
    {
        var query = movies.Query();
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var term = keyword.Trim();
            query = query.Where(movie => EF.Functions.Collate(movie.Name, "Latin1_General_100_CI_AS").Contains(term));
        }

        if (genreId.HasValue)
        {
            query = query.Where(movie => movie.GenreId == genreId.Value);
        }

        if (onlyAvailable)
        {
            query = query.Where(movie => movie.IsAvailable);
        }

        return query;
    }

    private static IOrderedQueryable<Movie> OrderByName(IQueryable<Movie> query) => query
        .OrderBy(movie => movie.Name)
        .ThenBy(movie => movie.Genre!.Name)
        .ThenBy(movie => movie.Id);

    private static IQueryable<Movie> Page(IQueryable<Movie> query, int page, int pageSize)
    {
        var offset = (int)Math.Min((long)(page - 1) * pageSize, int.MaxValue);
        return query.Skip(offset).Take(pageSize);
    }
}
