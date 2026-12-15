using ASPCoreFirstApp.Models;
using ASPCoreFirstApp.Repositories;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ASPCoreFirstApp.Services;

public sealed class GenreService(IGenericRepository<Genre> genres, IMovieRepository movies)
{
    public Task<List<Genre>> GetGenresAsync() => genres.Query().OrderBy(genre => genre.Name).ToListAsync();

    public Task<Genre?> GetByIdAsync(Guid id) => genres.GetByIdAsync(id);

    public Task<bool> CanDeleteGenreAsync(Guid genreId)
    {
        var catalog = movies.Query();
        return genres.Query().AnyAsync(genre => genre.Id == genreId &&
            catalog.All(movie => movie.GenreId != genre.Id));
    }

    public async Task<CatalogWriteResult> SaveAsync(Genre input, Guid? id = null)
    {
        var name = input.Name.Trim();
        if (name.Length == 0)
        {
            return CatalogWriteResult.InvalidName;
        }

        var genre = id.HasValue ? await genres.GetByIdAsync(id.Value) : new Genre();
        if (genre is null)
        {
            return CatalogWriteResult.NotFound;
        }

        genre.Name = name;
        if (!id.HasValue)
        {
            await genres.AddAsync(genre);
        }

        try
        {
            await genres.SaveChangesAsync();
            return CatalogWriteResult.Success;
        }
        catch (DbUpdateConcurrencyException)
        {
            return CatalogWriteResult.NotFound;
        }
    }

    public async Task<CatalogWriteResult> DeleteAsync(Guid id)
    {
        var genre = await genres.GetByIdAsync(id);
        if (genre is null)
        {
            return CatalogWriteResult.NotFound;
        }

        if (!await CanDeleteGenreAsync(id))
        {
            return CatalogWriteResult.Conflict;
        }

        genres.Remove(genre);
        try
        {
            await genres.SaveChangesAsync();
            return CatalogWriteResult.Success;
        }
        catch (DbUpdateConcurrencyException)
        {
            return CatalogWriteResult.NotFound;
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 547 })
        {
            return CatalogWriteResult.Conflict;
        }
    }
}
