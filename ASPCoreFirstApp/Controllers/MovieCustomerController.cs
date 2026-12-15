using ASPCoreFirstApp.Models;
using ASPCoreFirstApp.Services;
using ASPCoreFirstApp.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ASPCoreFirstApp.Controllers;

[Route("MovieCustomer")]
[Authorize(Roles = AppRoles.Admin)]
public class MovieCustomerController(CustomerService customers) : Controller
{
    [HttpGet("")]
    [HttpGet("Index")]
    public async Task<IActionResult> Index() => View(new MovieCustomerViewModel
    {
        Movie = new Movie { Id = 1, Name = "Inception" },
        Customers = await customers.GetCustomersAsync()
    });

    [HttpGet("CustomerDetails/{id:int}")]
    public async Task<IActionResult> CustomerDetails(int id)
    {
        var customer = await customers.GetByIdAsync(id);
        return Content(customer?.Name ?? "Client introuvable");
    }
}
