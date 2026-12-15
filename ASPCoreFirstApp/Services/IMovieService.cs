using ASPCoreFirstApp.Models;
using ASPCoreFirstApp.ViewModels;

namespace ASPCoreFirstApp.Services;

public interface IMovieService
{
    Task<MovieIndexViewModel> GetCatalogAsync(string? sortOrder, int page, int pageSize,
        string? keyword, Guid? genreId, bool onlyAvailable);
    Task<List<Movie>> GetMoviesOrderedAsync();
    Task<List<Movie>> GetByGenreAsync(Guid genreId);
    Task<List<Movie>> GetAvailableMoviesByGenreAsync(Guid genreId, int page, int pageSize);
    Task<List<MovieListItemVm>> GetMovieListAsync();
    Task<List<GenreMovieCountVm>> GetMovieCountByGenreAsync();
    Task<List<Movie>> SearchAsync(string? keyword, Guid? genreId, bool onlyAvailable);
    Task<Movie?> GetDetailsAsync(int id);
    Task<CatalogWriteResult> SaveAsync(Movie input, int? id = null);
    Task<CatalogWriteResult> DeleteAsync(int id);
}

public enum CatalogWriteResult
{
    Success,
    NotFound,
    Conflict,
    InvalidName,
    InvalidGenre
}
