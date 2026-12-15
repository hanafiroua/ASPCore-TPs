using System.ComponentModel.DataAnnotations;

namespace ASPCoreFirstApp.ViewModels;

public class MovieReviewInput
{
    [Display(Name = "Note sur 5")]
    [Range(1, 5, ErrorMessage = "La note doit être comprise entre 1 et 5.")]
    public int? Rating { get; set; }

    [Display(Name = "Commentaire")]
    public string? Comment { get; set; }

    [Display(Name = "Étiquettes")]
    public string? Tags { get; set; }

    [Display(Name = "Langue")]
    public string? Language { get; set; }

    [Display(Name = "Contient un spoiler")]
    public bool IsSpoiler { get; set; }
}
