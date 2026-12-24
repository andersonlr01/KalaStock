using Microsoft.EntityFrameworkCore;

namespace KalaStock;
public record ItemInput(string Name, string Code, int CategoryId, int Minimum = 5);
public record Adjustment(int Delta);
public class Rule(string message, int status = 400) : Exception(message)
{
    public int Status => status;
}

public static class Gtin
{
    public static string Clean(string? value) =>
        string.Concat((value ?? "").Trim().Select(c =>
            char.IsDigit(c) ? (char)('0' + (int)char.GetNumericValue(c)) : c));

    public static bool Valid(string code)
    {
        if (code.Length is not (8 or 12 or 13 or 14) || !code.All(char.IsAsciiDigit) || code.All(c => c == '0'))
            return false;
        int sum = 0;
        for (int i = 0; i < code.Length; i++)
            sum += (code[^(i + 1)] - '0') * (i % 2 == 0 ? 1 : 3);
        return sum % 10 == 0;
    }
}

public class Inventory(Store db)
{
    public IQueryable<Product> Search(string? q)
    {
        var items = db.Products.Include(p => p.Category).AsNoTracking().AsQueryable();
        if (string.IsNullOrWhiteSpace(q))
            return items;
        string term = q.Trim(), code = Gtin.Clean(q), key = code.PadLeft(14, '0');
        return items.Where(p => p.Name.Contains(term) || p.Code.Contains(code) || p.Key == key);
    }

    Product Get(int id) => db.Products.Find(id) ?? throw new Rule("Product not found.", 404);
    public Product Save(int? id, ItemInput input, int? revision = null)
    {
        var code = Gtin.Clean(input.Code);
        if (!Gtin.Valid(code))
            throw new Rule("Invalid GTIN.");
        if (string.IsNullOrWhiteSpace(input.Name) || input.Name.Length > 100 || input.Minimum < 0)
            throw new Rule("Invalid product name or threshold.");
        if (!db.Categories.Any(c => c.Id == input.CategoryId))
            throw new Rule("Category required.");
        var p = id.HasValue ? Get(id.Value) : new Product();
        if (revision.HasValue && p.Revision != revision)
            throw new Rule("Product has changed.", 409);
        if (!id.HasValue)
            db.Products.Add(p);
        p.Name = input.Name.Trim();
        p.CategoryId = input.CategoryId;
        p.Code = code;
        p.Minimum = input.Minimum;
        p.Revision++;
        Commit();
        return p;
    }

    public void Delete(int id)
    {
        var p = Get(id);
        if (p.Stock != 0)
            throw new Rule("Stock must be zero before deletion.", 409);
        db.Products.Remove(p);
        Commit();
    }

    public int Adjust(int id, int delta, string actor)
    {
        var p = Get(id);
        if (delta == 0 || (long)p.Stock + delta is < 0 or > int.MaxValue)
            throw new Rule("Invalid quantity or insufficient stock.");
        p.Stock += delta;
        p.Revision++;
        db.Movements.Add(new Movement { ProductId = id, ProductName = p.Name, Delta = delta, Balance = p.Stock, Actor = actor });
        Commit();
        return p.Stock;
    }

    public void Commit()
    {
        try
        {
            db.SaveChanges();
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new Rule("Record has changed.", 409);
        }
        catch (DbUpdateException)
        {
            throw new Rule("Duplicate or linked record.", 409);
        }
    }
}
