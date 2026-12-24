using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System.Security.Claims;
using System.Data;
using System.Text.RegularExpressions;

namespace KalaStock;
[ApiExplorerSettings(IgnoreApi = true), AutoValidateAntiforgeryToken]
public class WebController(Store db, Inventory inventory) : Controller
{
    [HttpGet("/")]
    public async Task<IActionResult> Index([FromQuery] CatalogFilter filter, int? edit, CancellationToken ct)
    {
        var items = filter.Apply(inventory);
        var count = await items.CountAsync(ct);
        var pages = Math.Max(1, (int)Math.Ceiling(count / 12d));
        var page = Math.Clamp(filter.Page, 1, pages);
        var admin = User.IsInRole("Admin");
        var summary = await db.Products.GroupBy(p => 1).Select(g => new Summary(g.Count(), g.Sum(p => (long)p.Stock), g.Count(p => p.Stock <= p.Minimum), g.Count(p => p.Stock == 0))).SingleOrDefaultAsync(ct) ?? new Summary(0, 0, 0, 0);
        return View(new Dashboard(filter with { Page = page }, pages, count, summary, await items.Skip((page - 1) * 12).Take(12).ToListAsync(ct), admin && edit.HasValue ? await db.Products.AsNoTracking().SingleOrDefaultAsync(x => x.Id == edit, ct) : null, await db.Categories.AsNoTracking().OrderBy(c => c.Name).ToListAsync(ct), await db.Movements.AsNoTracking().OrderByDescending(x => x.Id).Take(20).ToListAsync(ct), admin ? await db.Users.AsNoTracking().OrderBy(u => u.Name).ToListAsync(ct) : []));
    }

    [HttpGet("/inventory.csv")]
    public async Task Export([FromQuery] CatalogFilter filter, CancellationToken ct)
    {
        Response.ContentType = "text/csv; charset=utf-8";
        Response.Headers.ContentDisposition = "attachment; filename=inventory.csv";
        await Response.WriteAsync("\uFEFFGTIN,Product,Category,Stock,Minimum\r\n", ct);
        await foreach (var p in filter.Apply(inventory).AsAsyncEnumerable().WithCancellation(ct))
            await Response.WriteAsync($"{Csv.Cell(p.Code)},{Csv.Cell(p.Name)},{Csv.Cell(p.Category.Name)},{p.Stock},{p.Minimum}\r\n", ct);
    }

    IActionResult Run(Action action, string anchor = "")
    {
        try
        {
            if (!ModelState.IsValid)
                throw new Rule("Invalid input.");
            action();
            TempData["Success"] = "Changes saved.";
        }
        catch (Rule e)
        {
            TempData["Error"] = e.Message;
        }

        return Redirect("/" + anchor);
    }

    [Authorize(Roles = "Admin"), HttpPost("/product")]
    public IActionResult Save(int? id, ItemInput input, int? revision) => Run(() => inventory.Save(id, input, revision));
    [Authorize(Roles = "Admin"), HttpPost("/delete")]
    public IActionResult Delete(int id) => Run(() => inventory.Delete(id));
    [Authorize(Roles = "Admin,Operator"), HttpPost("/adjust")]
    public IActionResult Adjust(int id, int delta) => Run(() => inventory.Adjust(id, delta, User.Identity!.Name!));
    [Authorize(Roles = "Admin"), HttpPost("/category")]
    public IActionResult Category(int? id, string? title, bool remove = false) => Run(() =>
    {
        var c = id.HasValue ? db.Categories.Find(id.Value) ?? throw new Rule("Category not found.") : new Category();
        if (remove)
            db.Categories.Remove(c);
        else
        {
            if (string.IsNullOrWhiteSpace(title) || title.Length > 60)
                throw new Rule("Invalid category name.");
            c.Name = title.Trim();
            if (!id.HasValue)
                db.Categories.Add(c);
        }

        inventory.Commit();
    }, "#categories");
    [Authorize(Roles = "Admin"), HttpPost("/role")]
    public IActionResult Role(int id, string role) => Run(() =>
    {
        var u = db.Users.Find(id);
        if (u == null || u.Name == User.Identity!.Name || role is not ("Operator" or "Viewer"))
            throw new Rule("Role change denied.");
        u.Role = role;
        inventory.Commit();
    }, "#users");
}
