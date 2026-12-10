using System.ComponentModel.DataAnnotations;
using Company.Shared;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Atlas.Projects.Pages;

public sealed class IndexModel(ProjectsDatabase db) : PageModel
{
    public IReadOnlyList<Project> Projects { get; private set; } = [];
    [BindProperty, Required, StringLength(120)] public string Title { get; set; } = "";
    [BindProperty, Required] public string Status { get; set; } = "Planning";
    [BindProperty, Required, DataType(DataType.Date)] public DateOnly? DueDate { get; set; }
    public async Task<IActionResult> OnGetAsync()
    {
        if (User.Identity?.IsAuthenticated != true) return RedirectToPage("/Login");
        await LoadAsync();
        return Page();
    }
    public async Task<IActionResult> OnPostAsync()
    {
        if (User.Identity?.IsAuthenticated != true) return Challenge();
        if (!new[] { "Planning", "In progress", "Complete" }.Contains(Status)) ModelState.AddModelError(nameof(Status), "Choose a valid status.");
        if (string.IsNullOrWhiteSpace(Title)) ModelState.AddModelError(nameof(Title), "Enter a project title.");
        if (DueDate is { Year: < 2020 or > 2100 }) ModelState.AddModelError(nameof(DueDate), "Choose a date between 2020 and 2100.");
        if (!ModelState.IsValid) { await LoadAsync(); return Page(); }
        db.Projects.Add(new Project { OwnerSubject = User.Subject(), Title = Title.Trim(), Status = Status, DueDate = DueDate!.Value });
        await db.SaveChangesAsync();
        TempData["Saved"] = "Project created in Atlas.";
        return RedirectToPage();
    }
    private async Task LoadAsync() => Projects = await db.Projects.AsNoTracking().Where(p => p.OwnerSubject == User.Subject()).OrderBy(p => p.DueDate).ToListAsync();
}
