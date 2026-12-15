using ASPCoreFirstApp.Models;

namespace ASPCoreFirstApp.Repositories;

public interface IReviewRepository
{
    Task<List<MovieReview>> GetByMovieAsync(int movieId);
    Task AddAsync(MovieReview review);
}
