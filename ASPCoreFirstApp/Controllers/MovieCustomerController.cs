
using Microsoft.AspNetCore.Mvc;
using ASPCoreFirstApp.Models;
using ASPCoreFirstApp.ViewModels;
using ASPCoreFirstApp.Data;
using Microsoft.EntityFrameworkCore;

namespace ASPCoreFirstApp.Controllers;

[Route("MovieCustomer")]
public class MovieCustomerController : Controller
{
    private readonly RentalDbContext _db;

    public MovieCustomerController(RentalDbContext db)
    {
        _db = db;
    }

    [HttpGet("")]
    [HttpGet("Index")]
    public async Task<IActionResult> Index()
    {
        Movie movie = new Movie
        {
            Id = 1,
            Name = "Inception"
        };

        MovieCustomerViewModel vm = new()
        {
            Movie = movie,
            Customers = await _db.Customers.AsNoTracking().OrderBy(customer => customer.Id)
                .ToListAsync()
        };

        return View(vm);
    }
    // FirstOrDefault :C'est une méthode LINQ qui renvoie le premier élément satisfaisant une condition,
    //ou une valeur par défaut si aucun élément ne correspond.
    [HttpGet("CustomerDetails/{id:int}")]
    public async Task<IActionResult> CustomerDetails(int id)
    {
        Customer? customer = await _db.Customers.AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id);

        if (customer == null)
        {
            return Content("Client introuvable");
        }

        return Content(customer.Name ?? "");
    }

}
