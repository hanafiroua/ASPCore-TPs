using ASPCoreFirstApp.Data;
using ASPCoreFirstApp.Models;
using ASPCoreFirstApp.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace ASPCoreFirstApp.Controllers;

public class CustomerController : Controller
{
    private readonly RentalDbContext _db;

    public CustomerController(RentalDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? mode)
    {
        var ordered = _db.Customers.AsNoTracking().OrderBy(customer => customer.Name).ThenBy(customer => customer.Id);
        var include = ordered.Include(customer => customer.MembershipType);
        var projection = ordered.Select(customer => new CustomerListItem
        {
            Name = customer.Name,
            Email = customer.Email,
            Membership = customer.MembershipType!.Name,
            DiscountPercent = customer.MembershipType.DiscountPercent
        });

        var useProjection = mode == "projection";
        var customers = useProjection
            ? await projection.ToListAsync()
            : (await include.ToListAsync()).Select(customer => new CustomerListItem
            {
                Name = customer.Name,
                Email = customer.Email,
                Membership = customer.MembershipType?.Name,
                DiscountPercent = customer.MembershipType?.DiscountPercent
            }).ToList();

        return View(new CustomerIndexViewModel
        {
            Customers = customers,
            UseProjection = useProjection,
            IncludeSql = include.ToQueryString(),
            ProjectionSql = projection.ToQueryString()
        });
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        await LoadMembershipsAsync();
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        [Bind("Name,Email,MembershipTypeId")] Customer customer)
    {
        if (ModelState.IsValid && !await _db.MembershipTypes.AnyAsync(
                membership => membership.Id == customer.MembershipTypeId))
        {
            ModelState.AddModelError(nameof(Customer.MembershipTypeId), "Cet abonnement est introuvable.");
        }

        if (!ModelState.IsValid)
        {
            await LoadMembershipsAsync();
            ViewBag.Errors = ModelState.Values.SelectMany(value => value.Errors)
                .Select(error => error.ErrorMessage).ToList();
            return View(customer);
        }

        customer.Name = customer.Name.Trim();
        customer.Email = customer.Email?.Trim();
        _db.Customers.Add(customer);
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    private async Task LoadMembershipsAsync()
    {
        var memberships = await _db.MembershipTypes.AsNoTracking().OrderBy(membership => membership.Id)
            .ToListAsync();
        ViewBag.Memberships = new SelectList(memberships, nameof(MembershipType.Id), nameof(MembershipType.Name));
    }
}
