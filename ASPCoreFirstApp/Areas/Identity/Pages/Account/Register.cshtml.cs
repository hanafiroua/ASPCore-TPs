// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel.DataAnnotations;
using ASPCoreFirstApp.Models;
using ASPCoreFirstApp.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ASPCoreFirstApp.Areas.Identity.Pages.Account;

[AllowAnonymous]
public class RegisterModel(SignInManager<ApplicationUser> signInManager, RegistrationService registration) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    public string ReturnUrl { get; private set; } = "/";

    public class InputModel
    {
        [Required(ErrorMessage = "Saisis une adresse e-mail.")]
        [EmailAddress(ErrorMessage = "Saisis une adresse e-mail valide.")]
        [StringLength(256)]
        [Display(Name = "E-mail")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Saisis ta ville.")]
        [StringLength(100, ErrorMessage = "La ville est limitée à 100 caractères.")]
        [Display(Name = "Ville")]
        public string City { get; set; } = string.Empty;

        [Required(ErrorMessage = "Saisis un mot de passe.")]
        [StringLength(100)]
        [DataType(DataType.Password)]
        [Display(Name = "Mot de passe")]
        public string Password { get; set; } = string.Empty;

        [DataType(DataType.Password)]
        [Display(Name = "Confirmation du mot de passe")]
        [Compare(nameof(Password), ErrorMessage = "Les deux mots de passe doivent être identiques.")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }

    public void OnGet(string? returnUrl) =>
        ReturnUrl = Url.IsLocalUrl(returnUrl) ? returnUrl : Url.Content("~/");

    public async Task<IActionResult> OnPostAsync(string? returnUrl)
    {
        OnGet(returnUrl);
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var email = Input.Email.Trim();
        var user = new ApplicationUser { UserName = email, Email = email, City = Input.City.Trim() };
        var result = await registration.RegisterAsync(user, Input.Password);
        if (result.Succeeded)
        {
            await signInManager.SignInAsync(user, isPersistent: false);
            return LocalRedirect(ReturnUrl);
        }

        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(string.Empty, error.Description);
        }

        return Page();
    }
}
