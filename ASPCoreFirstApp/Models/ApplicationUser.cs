using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace ASPCoreFirstApp.Models;

public class ApplicationUser : IdentityUser
{
    [StringLength(100)]
    public string City { get; set; } = string.Empty;

    // Le profil client se trouve dans RentalDbContext, dans une autre base.
    public int? CustomerId { get; set; }
}

public static class AppRoles
{
    public const string Admin = "Admin";
    public const string Customer = "Customer";
}
