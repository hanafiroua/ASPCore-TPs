using ASPCoreFirstApp.Models;

namespace ASPCoreFirstApp.ViewModels;

public class MovieIndexViewModel
{
    public List<Movie> Movies { get; set; } = new List<Movie>();
    public string SortOrder { get; set; } = string.Empty;
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalPages { get; set; }
}
