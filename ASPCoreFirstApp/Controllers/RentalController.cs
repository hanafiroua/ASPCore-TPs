using ASPCoreFirstApp.Models;
using ASPCoreFirstApp.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace ASPCoreFirstApp.Controllers;

[Authorize]
[Route("Rental")]
public class RentalController(UserManager<ApplicationUser> userManager, IRentalService rentals) : Controller
{
    [HttpPost("Louer/{movieId:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Louer([FromRoute] int movieId)
    {
        var customerId = await CurrentCustomerIdAsync();
        if (customerId is null)
        {
            return Forbid();
        }

        var error = await rentals.RentAsync(movieId, customerId.Value);
        TempData[error is null ? "RentalSuccess" : "RentalError"] = error ?? "Location enregistrée.";
        return RedirectToAction(nameof(MesLocations));
    }

    [HttpGet("MesLocations")]
    public async Task<IActionResult> MesLocations()
    {
        var customerId = await CurrentCustomerIdAsync();
        return customerId is null ? Forbid() : View(await rentals.GetRentalHistoryAsync(customerId.Value));
    }

    [HttpGet("Details/{id:int}")]
    public async Task<IActionResult> Details([FromRoute] int id)
    {
        var customerId = await CurrentCustomerIdAsync();
        if (customerId is null)
        {
            return Forbid();
        }

        var rental = await rentals.GetRentalDetailsAsync(id, customerId.Value);
        return rental is null ? NotFound() : View(rental);
    }

    private async Task<int?> CurrentCustomerIdAsync()
    {
        var id = userManager.GetUserId(User);
        return id is null ? null : (await userManager.FindByIdAsync(id))?.CustomerId;
    }
}
