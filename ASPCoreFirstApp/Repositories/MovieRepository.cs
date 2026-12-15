using ASPCoreFirstApp.Data;
using ASPCoreFirstApp.Models;
using Microsoft.EntityFrameworkCore;

namespace ASPCoreFirstApp.Repositories;

public sealed class MovieRepository(ApplicationDbContext context) : GenericRepository<Movie>(context), IMovieRepository
{
    public Task<List<Movie>> GetByGenreAsync(Guid genreId) =>
        Query().Where(movie => movie.GenreId == genreId).Include(movie => movie.Genre).ToListAsync();

    public Task<List<Movie>> GetAvailableAsync() =>
        Query().Where(movie => movie.IsAvailable).Include(movie => movie.Genre).ToListAsync();
}
