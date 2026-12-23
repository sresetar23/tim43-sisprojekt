using System.Security.Claims;
using EvidencePortal.Api.Data;
using EvidencePortal.Api.Dtos;
using EvidencePortal.Api.Models;
using EvidencePortal.Api.Services.Auth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace EvidencePortal.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(AppDbContext db, IPasswordHasher<Company> hasher, CurrentCompany currentCompany) : ControllerBase
{
    public const string RateLimitPolicy = "auth";

    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicy)]
    [ProducesResponseType<CompanyDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<CompanyDto>> Register(RegisterRequest request, CancellationToken ct)
    {
        var name = request.CompanyName.Trim();
        var oib = NormalizeOib(request.Oib);

        if (name.Length == 0)
            ModelState.AddModelError(nameof(request.CompanyName), "Naziv tvrtke je obavezan.");
        if (!OibValidator.IsValid(oib))
            ModelState.AddModelError(nameof(request.Oib), "OIB mora imati 11 znamenki i ispravnu kontrolnu znamenku.");
        else if (await db.Companies.AnyAsync(c => c.Oib == oib, ct))
            ModelState.AddModelError(nameof(request.Oib), "Tvrtka s ovim OIB-om je već registrirana.");

        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var company = new Company { Name = name, Oib = oib, CreatedUtc = DateTime.UtcNow };
        company.PasswordHash = hasher.HashPassword(company, request.Password);
        db.Companies.Add(company);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            db.Entry(company).State = EntityState.Detached;
            if (!await db.Companies.AnyAsync(c => c.Oib == oib, ct)) throw;
            ModelState.AddModelError(nameof(request.Oib), "Tvrtka s ovim OIB-om je već registrirana.");
            return ValidationProblem(ModelState);
        }

        await SignInAsync(company);
        return CreatedAtAction(nameof(Me), company.ToDto());
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicy)]
    [ProducesResponseType<CompanyDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<CompanyDto>> Login(LoginRequest request, CancellationToken ct)
    {
        var oib = NormalizeOib(request.Oib);
        var company = await db.Companies.FirstOrDefaultAsync(c => c.Oib == oib, ct);

        var result = hasher.VerifyHashedPassword(company ?? DummyCompany, company?.PasswordHash ?? DummyHash, request.Password);
        if (company is null || result == PasswordVerificationResult.Failed)
            return Unauthorized(new { message = "Neispravan OIB ili lozinka." });

        if (result == PasswordVerificationResult.SuccessRehashNeeded)
        {
            company.PasswordHash = hasher.HashPassword(company, request.Password);
            await db.SaveChangesAsync(ct);
        }

        await SignInAsync(company);
        return company.ToDto();
    }

    [HttpPost("logout")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return NoContent();
    }

    [HttpGet("me")]
    [ProducesResponseType<CompanyDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<CompanyDto>> Me(CancellationToken ct)
    {
        var company = await db.Companies.AsNoTracking().FirstOrDefaultAsync(c => c.Id == currentCompany.RequiredId, ct);
        return company is null ? Unauthorized() : company.ToDto();
    }

    private Task SignInAsync(Company company)
    {
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, company.Id.ToString()),
            new Claim(ClaimTypes.Name, company.Name),
            new Claim(CurrentCompany.OibClaim, company.Oib),
        ], CookieAuthenticationDefaults.AuthenticationScheme);

        return HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = false });
    }

    private static string NormalizeOib(string? oib)
    {
        var s = new string((oib ?? "").Where(c => !char.IsWhiteSpace(c)).ToArray());
        return s.StartsWith("HR", StringComparison.OrdinalIgnoreCase) ? s[2..] : s;
    }

    private static readonly Company DummyCompany = new();
    private static readonly string DummyHash = new PasswordHasher<Company>().HashPassword(DummyCompany, Guid.NewGuid().ToString());
}
