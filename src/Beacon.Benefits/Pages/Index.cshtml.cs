using System.ComponentModel.DataAnnotations;
using Company.Shared;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Beacon.Benefits.Pages;

public sealed class IndexModel(BenefitsDatabase db) : PageModel
{
    public IReadOnlyList<BenefitClaim> Claims { get; private set; } = [];
    [BindProperty, Required, StringLength(120)] public string Description { get; set; } = "";
    [BindProperty, Required] public string Category { get; set; } = "Wellness";
    [BindProperty, Range(typeof(decimal), "0.01", "10000"), Required] public decimal? Amount { get; set; }
    public async Task<IActionResult> OnGetAsync()
    {
        if (User.Identity?.IsAuthenticated != true) return RedirectToPage("/Login");
        await LoadAsync();
        return Page();
    }
    public async Task<IActionResult> OnPostAsync()
    {
        if (User.Identity?.IsAuthenticated != true) return Challenge();
        if (!new[] { "Wellness", "Learning", "Travel" }.Contains(Category)) ModelState.AddModelError(nameof(Category), "Choose a valid category.");
        if (string.IsNullOrWhiteSpace(Description)) ModelState.AddModelError(nameof(Description), "Enter a description.");
        if (Amount.HasValue && decimal.Round(Amount.Value, 2) != Amount) ModelState.AddModelError(nameof(Amount), "Use at most two decimal places.");
        if (!ModelState.IsValid) { await LoadAsync(); return Page(); }
        db.Claims.Add(new BenefitClaim { OwnerSubject = User.Subject(), Description = Description.Trim(), Category = Category, Amount = Amount!.Value });
        await db.SaveChangesAsync();
        TempData["Saved"] = "Benefit claim submitted in Beacon.";
        return RedirectToPage();
    }
    private async Task LoadAsync() => Claims = await db.Claims.AsNoTracking().Where(c => c.OwnerSubject == User.Subject()).OrderByDescending(c => c.Id).ToListAsync();
}
