using ASPCoreFirstApp.Models;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace ASPCoreFirstApp.ViewModels;

public class MovieDetailsViewModel
{
    public Movie Movie { get; set; } = new Movie();
    public List<SelectListItem>? Customers { get; set; }
    public List<MovieReview> Reviews { get; set; } = new List<MovieReview>();
    public MovieReviewInput Input { get; set; } = new MovieReviewInput();
    public bool ReviewsUnavailable { get; set; }
    public double? AverageRating => Reviews.Average(review => review.Rating);
}
