using AquaNepal.Web.Data;
using AquaNepal.Web.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AquaNepal.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = AppRoles.ServiceManagement)]
public class AuditController : Controller
{
    private const int PageSize = 40;

    private readonly ApplicationDbContext _db;

    public AuditController(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IActionResult> Index(string? q, int page = 1)
    {
        page = Math.Max(1, page);
        var entries = _db.AdminAuditEntries.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            entries = entries.Where(entry =>
                entry.EntityType.Contains(term) ||
                entry.Summary.Contains(term) ||
                (entry.UserName != null && entry.UserName.Contains(term)));
        }

        var total = await entries.CountAsync();

        ViewData["Query"] = q;
        ViewData["Page"] = page;
        ViewData["TotalPages"] = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));

        return View(await entries
            .OrderByDescending(entry => entry.CreatedAt)
            .Skip((page - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync());
    }
}
