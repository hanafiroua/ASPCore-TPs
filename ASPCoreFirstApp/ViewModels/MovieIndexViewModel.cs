using ASPCoreFirstApp.Models;

namespace ASPCoreFirstApp.ViewModels;

public class MovieIndexViewModel
{
    public List<Movie> Movies { get; set; } = new List<Movie>();
    public List<Genre> Genres { get; set; } = new List<Genre>();
    public string? Keyword { get; set; }
    public Guid? GenreId { get; set; }
    public bool OnlyAvailable { get; set; }
    public string SortOrder { get; set; } = string.Empty;
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalPages { get; set; }
}
