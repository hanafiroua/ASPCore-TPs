using ASPCoreFirstApp.Models;
using MongoDB.Driver;

namespace ASPCoreFirstApp.Repositories;

public sealed class ReviewRepository(IMongoCollection<MovieReview> reviews) : IReviewRepository
{
    public Task<List<MovieReview>> GetByMovieAsync(int movieId) => reviews
        .Find(review => review.MovieId == movieId)
        .SortByDescending(review => review.Id)
        .ToListAsync();

    public Task AddAsync(MovieReview review) => reviews.InsertOneAsync(review);
}
