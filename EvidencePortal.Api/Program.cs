using System.Security.Claims;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using EvidencePortal.Api;
using EvidencePortal.Api.Controllers;
using EvidencePortal.Api.Data;
using EvidencePortal.Api.Models;
using EvidencePortal.Api.Services;
using EvidencePortal.Api.Services.Ai;
using EvidencePortal.Api.Services.Auth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

var portalSection = builder.Configuration.GetSection("Portal");
builder.Services.Configure<PortalOptions>(portalSection);
var portal = portalSection.Get<PortalOptions>() ?? new PortalOptions();

builder.Configuration.AddJsonFile("openai.json", optional: true, reloadOnChange: true);
builder.Configuration.AddEnvironmentVariables();
builder.Services.Configure<OpenAiOptions>(builder.Configuration.GetSection(OpenAiOptions.Section));
builder.Services.AddHttpClient<OpenAiClient>(c => c.Timeout = Timeout.InfiniteTimeSpan);
builder.Services.AddScoped<ContentReader>();
builder.Services.AddScoped<AiAnalysisService>();

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<CurrentCompany>();
builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseSqlite(builder.Configuration.GetConnectionString("Default") ?? "Data Source=evidenceportal.db"));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<StatusService>();
builder.Services.AddScoped<FileStorage>();
builder.Services.AddScoped<ExportService>();

builder.Services.AddSingleton<IPasswordHasher<Company>, PasswordHasher<Company>>();

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.Cookie.Name = "EvidencePortal.Auth";
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = SameSiteMode.Strict;
        o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        o.ExpireTimeSpan = TimeSpan.FromHours(portal.SessionHours);
        o.SlidingExpiration = true;

        o.Events.OnRedirectToLogin = ctx =>
        {
            ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        };
        o.Events.OnRedirectToAccessDenied = ctx =>
        {
            ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        };

        o.Events.OnValidatePrincipal = async ctx =>
        {
            var idText = ctx.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
            var db = ctx.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
            if (!int.TryParse(idText, out var id) || !await db.Companies.AnyAsync(c => c.Id == id))
            {
                ctx.RejectPrincipal();
                await ctx.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            }
        };
    });

builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy(AuthController.RateLimitPolicy, ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));
    o.OnRejected = async (ctx, ct) =>
        await ctx.HttpContext.Response.WriteAsJsonAsync(
            new { message = "Previše pokušaja. Pričekajte minutu i pokušajte ponovno." }, ct);
});

builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.Configure<FormOptions>(o => o.MultipartBodyLengthLimit = 100 * 1024 * 1024);

builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
{
    p.SetIsOriginAllowed(origin =>
            portal.CorsOrigins.Contains(origin, StringComparer.OrdinalIgnoreCase)
            || (builder.Environment.IsDevelopment()
                && Uri.TryCreate(origin, UriKind.Absolute, out var uri)
                && uri.IsLoopback))
        .AllowCredentials()
        .AllowAnyHeader()
        .AllowAnyMethod()
        .WithExposedHeaders("Content-Disposition");
}));

builder.Services.AddOpenApi();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    await DbSeeder.SeedAsync(scope.ServiceProvider);
}

app.UseCors();

var frontendFolder = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, portal.FrontendFolder));
var hasFrontend = Directory.Exists(frontendFolder);
if (hasFrontend)
{
    var files = new PhysicalFileProvider(frontendFolder);
    app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = files });
    app.UseStaticFiles(new StaticFileOptions { FileProvider = files });
}

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapOpenApi().AllowAnonymous();
app.MapScalarApiReference().AllowAnonymous();

if (!hasFrontend)
{
    app.MapGet("/", () => Results.Redirect("/scalar")).AllowAnonymous().ExcludeFromDescription();
}

app.MapControllers();

app.Run();
