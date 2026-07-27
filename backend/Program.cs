using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    // Locate the site's index.html from the running application directory.
    WebRootPath = FindWebsiteRoot()
});

// Avoid the Windows Event Log provider: it prevents the API from starting
// when the account running the site does not have permission to write there.
builder.Logging.ClearProviders();
builder.Logging.AddConsole();

builder.Services.AddDbContext<ContactDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

var app = builder.Build();

app.UseCors("AllowFrontend");
app.UseStaticFiles();

// Create the contact table on a fresh configured SQL Server database.
// This removes the need to run the destructive setup script manually.
try
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<ContactDbContext>();
    await db.Database.EnsureCreatedAsync();
}
catch (Exception exception)
{
    app.Logger.LogWarning(exception, "The contact database could not be initialized. The API will remain available.");
}

app.MapPost("/api/contact", async (ContactRequest request, ContactDbContext db) =>
{
    if (string.IsNullOrWhiteSpace(request.FullName) ||
        string.IsNullOrWhiteSpace(request.Email) ||
        string.IsNullOrWhiteSpace(request.Message) ||
        request.CaptchaAnswer != 8)
    {
        return Results.BadRequest(new { message = "Données ou captcha invalides." });
    }

    var message = new ContactMessage
    {
        FullName = request.FullName.Trim(),
        Email = request.Email.Trim(),
        Phone = request.Phone?.Trim(),
        Message = request.Message.Trim(),
        CreatedAt = DateTime.UtcNow
    };

    try
    {
        db.ContactMessages.Add(message);
        await db.SaveChangesAsync();
    }
    catch (Exception exception) when (exception is DbUpdateException or Microsoft.Data.SqlClient.SqlException)
    {
        app.Logger.LogError(exception, "Unable to save a contact message.");
        return Results.Problem(
            statusCode: StatusCodes.Status503ServiceUnavailable,
            title: "Le service de messagerie est temporairement indisponible.");
    }

    return Results.Ok(new { message = "Votre message a bien été envoyé." });
});

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapFallbackToFile("index.html");

app.Run("http://localhost:5050");

static string FindWebsiteRoot()
{
    for (var directory = new DirectoryInfo(AppContext.BaseDirectory);
         directory is not null;
         directory = directory.Parent)
    {
        if (File.Exists(Path.Combine(directory.FullName, "index.html")))
        {
            return directory.FullName;
        }
    }

    return Path.Combine(AppContext.BaseDirectory, "wwwroot");
}

public class ContactMessage
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string Message { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

public class ContactRequest
{
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string Message { get; set; } = string.Empty;
    public int CaptchaAnswer { get; set; }
}

public class ContactDbContext : DbContext
{
    public ContactDbContext(DbContextOptions<ContactDbContext> options) : base(options) { }

    public DbSet<ContactMessage> ContactMessages => Set<ContactMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ContactMessage>(entity =>
        {
            entity.ToTable("ContactMessages");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.FullName).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Email).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Phone).HasMaxLength(50);
            entity.Property(x => x.Message).IsRequired();
            entity.Property(x => x.CreatedAt).HasDefaultValueSql("GETDATE()");
        });
    }
}
