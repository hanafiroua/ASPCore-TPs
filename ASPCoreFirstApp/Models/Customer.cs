
using System.ComponentModel.DataAnnotations;

namespace ASPCoreFirstApp.Models;

public class Customer
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Saisis le nom du client.")]
    [StringLength(100, ErrorMessage = "Le nom du client est limité à 100 caractères.")]
    [Display(Name = "Nom")]
    public string Name { get; set; } = string.Empty;

    [EmailAddress(ErrorMessage = "Saisis une adresse e-mail valide.")]
    [Display(Name = "E-mail")]
    public string? Email { get; set; }

    [StringLength(450)]
    public string? IdentityUserId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Choisis un type d’abonnement.")]
    [Display(Name = "Type d’abonnement")]
    public int MembershipTypeId { get; set; }

    public MembershipType? MembershipType { get; set; }
    public ICollection<Rental> Rentals { get; set; } = new List<Rental>();
}
