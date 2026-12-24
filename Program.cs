using Microsoft.AspNetCore.DataProtection;
using KalaStock;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(new WebApplicationOptions { ApplicationName = typeof(Store).Assembly.GetName().Name });
var demo = builder.Configuration.GetValue<bool>("SeedDemo");
builder.Logging.ClearProviders();
var services = builder.Services;
if (builder.Configuration["LocalKeys"] is string dir)
    services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(dir));
services.AddControllersWithViews();
services.AddSwaggerGen(o => o.SwaggerDoc("v1", new() { Title = "KalaStock Inventory API", Version = "v1" }));
services.AddScoped<Inventory>();
services.AddDbContext<Store>(o =>
{
#if SQLSERVER
    o.UseSqlServer(builder.Configuration.GetConnectionString("Kala") ??
        throw new InvalidOperationException("Set ConnectionStrings__Kala"));
#else
    o.UseSqlite(builder.Configuration.GetConnectionString("Kala") ?? "Data Source=kala.db");
#endif
});
services.AddAuthentication("session").AddCookie("session", o =>
{
    o.LoginPath = "/login";
    o.Cookie.Name = "Kala.Session";
    o.Cookie.SameSite = SameSiteMode.Strict;
    o.Events.OnRedirectToLogin = ctx =>
    {
        if (ctx.Request.Path.StartsWithSegments("/api"))
            ctx.Response.StatusCode = 401;
        else
            ctx.Response.Redirect("/login");
        return Task.CompletedTask;
    };
    o.Events.OnRedirectToAccessDenied = ctx =>
    {
        ctx.Response.StatusCode = 403;
        return Task.CompletedTask;
    };
    o.Events.OnValidatePrincipal = async ctx =>
    {
        var user = await ctx.HttpContext.RequestServices.GetRequiredService<Store>().Users.SingleOrDefaultAsync(x => x.Name == ctx.Principal!.Identity!.Name);
        if (user == null || !ctx.Principal!.IsInRole(user.Role))
            ctx.RejectPrincipal();
    };
});
services.AddAuthorization(o => o.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = 429;
    o.AddPolicy("login", ctx => RateLimitPartition.GetFixedWindowLimiter(ctx.Connection.RemoteIpAddress?.ToString() ?? "local", _ => new FixedWindowRateLimiterOptions { PermitLimit = 15, Window = TimeSpan.FromMinutes(1) }));
});
var app = builder.Build();
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<Store>();
    db.Database.EnsureCreated();
    if (demo && !db.Categories.Any())
    {
        var food = new Category
        {
            Name = "Groceries"
        };
        var office = new Category
        {
            Name = "Stationery"
        };
        db.Products.AddRange(new Product { Name = "Black tea", Category = food, Code = "4006381333931", Stock = 46 }, new Product { Name = "Dot grid notebook", Category = office, Code = "96385074", Stock = 4 }, new Product { Name = "Ground coffee", Category = food, Code = "036000291452", Stock = 0 });
        db.SaveChanges();
    }
}

app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers.CacheControl = "no-cache, no-store";
    await next();
});
app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseSwagger();
app.UseSwaggerUI(o => o.UseRequestInterceptor("function(r){r.headers['X-Kala']='1';return r;}"));
app.MapControllers();
app.Run();
