using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace KalaStock;
[ApiController, Route("api"), Authorize, Produces("application/json")]
public class CatalogController(Store db, Inventory inventory) : Controller
{
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        if (!HttpMethods.IsGet(Request.Method) && Request.Headers["X-Kala"] != "1")
            context.Result = BadRequest(new { error = "X-Kala: 1 required" });
    }

    IActionResult Run(Func<IActionResult> f)
    {
        try
        {
            return f();
        }
        catch (Rule e)
        {
            return StatusCode(e.Status, new { error = e.Message });
        }
    }

    [HttpGet("categories")]
    public IActionResult Categories() => Ok(db.Categories.ToList());
    [HttpGet("products")]
    public IActionResult List(string? q = null) => Ok(inventory.Search(q).ToList());
    [HttpGet("products/{id:int}")]
    public IActionResult One(int id) => inventory.Search(null).SingleOrDefault(p => p.Id == id)is Product p ? Ok(p) : NotFound();
    [HttpGet("gtin/{code}")]
    public IActionResult Check(string code)
    {
        var digits = Gtin.Clean(code);
        var valid = Gtin.Valid(digits);
        return Ok(new { valid, product = valid ? inventory.Search(null).SingleOrDefault(p => p.Key == digits.PadLeft(14, '0')) : null });
    }

    [HttpPost("products"), Authorize(Roles = "Admin")]
    public IActionResult Add(ItemInput input) => Run(() =>
    {
        var p = inventory.Save(null, input);
        return Created("/api/products/" + p.Id, new { p.Id });
    });
    [HttpPut("products/{id:int}"), Authorize(Roles = "Admin")]
    public IActionResult Update(int id, ItemInput input) => Run(() =>
    {
        inventory.Save(id, input);
        return NoContent();
    });
    [HttpDelete("products/{id:int}"), Authorize(Roles = "Admin")]
    public IActionResult Remove(int id) => Run(() =>
    {
        inventory.Delete(id);
        return NoContent();
    });
    [HttpPost("products/{id:int}/stock"), Authorize(Roles = "Admin,Operator")]
    public IActionResult Stock(int id, Adjustment input) => Run(() => Ok(new { stock = inventory.Adjust(id, input.Delta, User.Identity!.Name!) }));
}
