namespace KalaStock;
public record CatalogFilter(string? Q = null, int? Category = null, bool Low = false, int Page = 1)
{
    public IOrderedQueryable<Product> Apply(Inventory inventory)
    {
        var items = inventory.Search(Q);
        if (Low)
            items = items.Where(p => p.Stock <= p.Minimum);
        if (Category.HasValue)
            items = items.Where(p => p.CategoryId == Category);
        return items.OrderByDescending(p => p.Id);
    }
}

public record Summary(int Total, long Units, int Short, int Empty);
public record Dashboard(CatalogFilter Filter, int Pages, int Matches, Summary Stats, List<Product> Products, Product? Selected, List<Category> Categories, List<Movement> History, List<Account> Users);
public static class Csv
{
    public static string Cell(string value)
    {
        var trimmed = value.TrimStart();
        if (trimmed.Length > 0 && "=+-@".Contains(trimmed[0]))
            value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}
