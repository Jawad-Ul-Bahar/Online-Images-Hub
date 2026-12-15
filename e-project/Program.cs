using e_project.Models;
using e_project.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Database: SQLite by default so the project runs anywhere with no SQL Server
// install (double-click run.bat). Set Database:Provider to "SqlServer" and
// ConnectionStrings:AppDbContext in appsettings.json / environment to use
// SQL Server with the EF Core migrations in the Migrations folder instead.
var provider = builder.Configuration["Database:Provider"] ?? "Sqlite";
builder.Services.AddDbContext<AppDbContext>(options =>
{
    if (string.Equals(provider, "SqlServer", StringComparison.OrdinalIgnoreCase))
    {
        options.UseSqlServer(builder.Configuration.GetConnectionString("AppDbContext")
            ?? throw new InvalidOperationException("Connection string 'AppDbContext' not found."));
    }
    else
    {
        options.UseSqlite(builder.Configuration.GetConnectionString("Sqlite")
            ?? "Data Source=online-images-hub.db");
    }
});

builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddScoped<IPasswordHasher<Admin>, PasswordHasher<Admin>>();
builder.Services.AddDataProtection();
builder.Services.AddScoped<PrintAssistantService>();
builder.Services.AddScoped<OrderEmailService>();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.IsEssential = true;
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
});
builder.Services.AddControllersWithViews();

var app = builder.Build();

// SQLite demo/local mode: create the schema and seed print pricing on first run.
// SQL Server mode is expected to run `dotnet ef database update` instead.
if (!string.Equals(provider, "SqlServer", StringComparison.OrdinalIgnoreCase))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();
    if (!db.PrintSizePrice.Any())
    {
        db.PrintSizePrice.AddRange(
            new PrintSizePrice { Size = "4x6", Price = 10.00m },
            new PrintSizePrice { Size = "5x7", Price = 15.00m },
            new PrintSizePrice { Size = "8x10", Price = 25.00m });
        db.SaveChanges();
    }
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseStaticFiles();
app.UseRouting();
app.UseSession();
app.UseAuthorization();
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
