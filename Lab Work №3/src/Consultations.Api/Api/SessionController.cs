using System.Security.Claims;
using Consultations.Application;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Consultations.Api;

[ApiController]
[Route("api/session")]
public sealed class SessionController(IAccountReader accounts) : ControllerBase
{
    public sealed record LoginRequest(string Login, string Password);

    [HttpPost]
    public async Task<IActionResult> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Login) || string.IsNullOrWhiteSpace(request.Password))
            return BadRequest();
        var account = await accounts.FindByLoginAsync(request.Login, ct);
        if (account is null || new PasswordHasher<LoginAccount>().VerifyHashedPassword(
            account, account.PasswordHash, request.Password) == PasswordVerificationResult.Failed)
            return Unauthorized();
        var identity = new ClaimsIdentity(
        [
            new(ClaimTypes.NameIdentifier, account.Id.ToString()),
            new(ClaimTypes.Name, account.Login),
            new(ClaimTypes.Role, account.Role)
        ], CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));
        return Ok(new { account.Id, account.Login, account.Role });
    }
}
