using Dawab.Application;
using Dawab.Infrastructure;
using Dawab.Infrastructure.Data;
using Dawab.Infrastructure.Services;
using Dawab.Web.Pipelines;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add<ValidationActionFilter>();
});

builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromHours(2);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});
builder.Services.AddHttpContextAccessor();

var googleClientId = builder.Configuration["Authentication:Google:ClientId"];
var googleClientSecret = builder.Configuration["Authentication:Google:ClientSecret"];
if (!string.IsNullOrWhiteSpace(googleClientId)
    && !string.IsNullOrWhiteSpace(googleClientSecret)
    && !googleClientId.StartsWith("YOUR_", StringComparison.OrdinalIgnoreCase))
{
    builder.Services
        .AddAuthentication()
        .AddCookie("GoogleCookie")
        .AddGoogle("Google", options =>
        {
            options.SignInScheme = "GoogleCookie";
            options.ClientId = googleClientId;
            options.ClientSecret = googleClientSecret;
        });
}

// Register Clean Architecture Application & Infrastructure
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

// Custom Middlewares Pipeline
app.UseMiddleware<GlobalExceptionHandlingMiddleware>();
app.UseMiddleware<RequestLoggingMiddleware>();

// Seed initial database
using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await DbInitializer.SeedAsync(dbContext);
    var legacyDocumentMigration = scope.ServiceProvider.GetRequiredService<LegacyKycDocumentMigrationService>();
    await legacyDocumentMigration.MigrateAsync();
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.Use(async (context, next) =>
{
    var uploadSegments = context.Request.Path.Value?.Split('/', StringSplitOptions.RemoveEmptyEntries);
    if (uploadSegments is { Length: > 0 }
        && string.Equals(uploadSegments[0], "uploads", StringComparison.OrdinalIgnoreCase))
    {
        var isPublicUploadArea = uploadSegments.Length >= 2
            && (string.Equals(uploadSegments[1], "animals", StringComparison.OrdinalIgnoreCase)
                || string.Equals(uploadSegments[1], "receipts", StringComparison.OrdinalIgnoreCase)
                || string.Equals(uploadSegments[1], "profile-pictures", StringComparison.OrdinalIgnoreCase));
        var hasTraversalSegment = uploadSegments.Skip(2).Any(segment =>
        {
            var decodedSegment = Uri.UnescapeDataString(segment);
            return decodedSegment is "." or ".."
                || decodedSegment.Contains('/')
                || decodedSegment.Contains('\\');
        });

        if (!isPublicUploadArea || hasTraversalSegment)
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }
    }

    await next();
});
app.UseStaticFiles();

app.UseRouting();
app.UseSession();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
