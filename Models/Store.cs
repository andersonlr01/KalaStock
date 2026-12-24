using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace KalaStock;
public class Account
{
    public int Id { get; set; }

    [MaxLength(40)]
    public string Name { get; set; } = "";

    [JsonIgnore]
    public string Hash { get; set; } = "";
    public string Role { get; set; } = "Viewer";
}

public class Category
{
    public int Id { get; set; }

    [MaxLength(60)]
    public string Name { get; set; } = "";
}

public class Product
{
    public int Id { get; set; }

    [MaxLength(100)]
    public string Name { get; set; } = "";

    [MaxLength(14)]
    public string Code { get; set; } = "";

    [MaxLength(14)]
    public string Key { get; private set; } = "";
    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;
    public int Stock { get; set; }
    public int Minimum { get; set; } = 5;

    [ConcurrencyCheck]
    public int Revision { get; set; }

    public void Normalize() => Key = Code.PadLeft(14, '0');
}

public class Movement
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public string ProductName { get; set; } = "";
    public string Actor { get; set; } = "";
    public int Delta { get; set; }
    public int Balance { get; set; }
    public DateTime At { get; set; } = DateTime.UtcNow;
}

public class Store(DbContextOptions<Store> options) : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Account> Users => Set<Account>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Movement> Movements => Set<Movement>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Account>().HasIndex(x => x.Name).IsUnique();
        b.Entity<Category>().HasIndex(x => x.Name).IsUnique();
        b.Entity<Product>().HasIndex(x => x.Key).IsUnique();
        b.Entity<Product>().HasOne(x => x.Category).WithMany().OnDelete(DeleteBehavior.Restrict);
    }

    public override int SaveChanges()
    {
        foreach (var entry in ChangeTracker.Entries<Product>().Where(e => e.State is EntityState.Added or EntityState.Modified))
            entry.Entity.Normalize();
        return base.SaveChanges();
    }
}
