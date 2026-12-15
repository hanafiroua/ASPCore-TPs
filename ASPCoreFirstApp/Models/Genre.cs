using System.ComponentModel.DataAnnotations;

namespace ASPCoreFirstApp.Models;

public class Genre
{
    public Guid Id { get; set; }

    [Required(ErrorMessage = "Saisis le nom du genre.")]
    [Display(Name = "Nom")]
    public string Name { get; set; } = string.Empty;

    public ICollection<Movie> Movies { get; set; } = new List<Movie>();
}
