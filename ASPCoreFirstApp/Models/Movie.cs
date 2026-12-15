using System.ComponentModel.DataAnnotations;

namespace ASPCoreFirstApp.Models
{
    public class Movie
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Saisis le nom du film.")]
        [StringLength(100, MinimumLength = 2, ErrorMessage = "Le nom du film doit contenir entre 2 et 100 caractères.")]
        [Display(Name = "Nom")]
        public string Name { get; set; } = string.Empty;

        [Display(Name = "Genre")]
        public Guid GenreId { get; set; }

        public Genre? Genre { get; set; }

        public bool IsAvailable { get; set; } = true;

        [Timestamp]
        public byte[] RowVersion { get; set; } = [];
    }
}
