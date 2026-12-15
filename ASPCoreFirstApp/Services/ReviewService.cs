using ASPCoreFirstApp.Models;
using ASPCoreFirstApp.Repositories;
using ASPCoreFirstApp.ViewModels;
using MongoDB.Driver;

namespace ASPCoreFirstApp.Services;

public sealed class ReviewService(IReviewRepository reviews, ILogger<ReviewService> logger)
{
    public async Task<(List<MovieReview> Reviews, double? AverageRating, bool Unavailable)> GetForMovieAsync(int movieId)
    {
        try
        {
            var list = await reviews.GetByMovieAsync(movieId);
            return (list, list.Average(review => review.Rating), false);
        }
        catch (Exception exception) when (exception is MongoException or TimeoutException)
        {
            logger.LogWarning(exception, "Impossible de lire les avis du film {MovieId}.", movieId);
            return ([], null, true);
        }
    }

    public async Task<string?> AddAsync(int movieId, MovieReviewInput input)
    {
        var comment = string.IsNullOrWhiteSpace(input.Comment) ? null : input.Comment.Trim();
        var tags = input.Tags?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (input.Rating is null && comment is null && (tags is null || tags.Length == 0))
        {
            return "Ajoute au moins une note, un commentaire ou une étiquette.";
        }

        var review = new MovieReview
        {
            MovieId = movieId,
            Rating = input.Rating,
            Comment = comment,
            Tags = tags is { Length: > 0 } ? tags : null,
            IsSpoiler = input.IsSpoiler ? true : null,
            Language = string.IsNullOrWhiteSpace(input.Language) ? null : input.Language.Trim()
        };

        try
        {
            await reviews.AddAsync(review);
            return null;
        }
        catch (Exception exception) when (exception is MongoException or TimeoutException)
        {
            logger.LogWarning(exception, "Impossible d’enregistrer l’avis du film {MovieId}.", movieId);
            return "Impossible d’enregistrer l’avis pour le moment.";
        }
    }
}
