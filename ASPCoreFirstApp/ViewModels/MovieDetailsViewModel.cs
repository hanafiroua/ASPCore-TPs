using ASPCoreFirstApp.Models;

namespace ASPCoreFirstApp.ViewModels;

public class MovieDetailsViewModel
{
    public Movie Movie { get; set; } = new Movie();
    public List<MovieReview> Reviews { get; set; } = new List<MovieReview>();
    public MovieReviewInput Input { get; set; } = new MovieReviewInput();
    public bool ReviewsUnavailable { get; set; }
    public double? AverageRating { get; set; }
}
