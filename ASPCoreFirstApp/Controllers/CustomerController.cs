using ASPCoreFirstApp.Models;
using ASPCoreFirstApp.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace ASPCoreFirstApp.Controllers;

[Authorize(Roles = AppRoles.Admin)]
public class CustomerController(CustomerService customers) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(string? mode) =>
        View(await customers.GetIndexAsync(mode == "projection"));

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        await LoadMembershipsAsync();
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("Name,Email,MembershipTypeId")] Customer customer)
    {
        if (ModelState.IsValid)
        {
            if (await customers.CreateAsync(customer))
            {
                return RedirectToAction(nameof(Index));
            }

            ModelState.AddModelError(nameof(Customer.MembershipTypeId), "Cet abonnement est introuvable.");
        }

        await LoadMembershipsAsync();
        ViewBag.Errors = ModelState.Values.SelectMany(value => value.Errors)
            .Select(error => error.ErrorMessage).ToList();
        return View(customer);
    }

    private async Task LoadMembershipsAsync() =>
        ViewBag.Memberships = new SelectList(await customers.GetMembershipsAsync(),
            nameof(MembershipType.Id), nameof(MembershipType.Name));
}
