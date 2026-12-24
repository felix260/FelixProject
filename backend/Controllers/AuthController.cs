using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using Felix.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using SqlSugar;

namespace Felix.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(ISqlSugarClient db, IPasswordHasher<Administrator> hasher, TokenSettings settings) : ControllerBase
{
    private static readonly string DummyHash = new PasswordHasher<Administrator>().HashPassword(
        new Administrator(), Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public IActionResult Login(LoginRequest request)
    {
        var userName = request.UserName.Trim();
        var admin = db.Queryable<Administrator>().First(x => x.UserName == userName);
        var result = hasher.VerifyHashedPassword(admin ?? new Administrator(), admin?.PasswordHash ?? DummyHash, request.Password);
        if (admin is null || result == PasswordVerificationResult.Failed)
            return Unauthorized(new { message = "用户名或密码错误。" });

        if (result == PasswordVerificationResult.SuccessRehashNeeded)
        {
            admin.PasswordHash = hasher.HashPassword(admin, request.Password);
            db.Updateable(admin).UpdateColumns(x => x.PasswordHash).ExecuteCommand();
        }
        var now = DateTime.UtcNow;
        var expires = now.AddMinutes(settings.TokenMinutes);
        var token = new JwtSecurityToken(settings.Issuer, settings.Audience,
            [new Claim(JwtRegisteredClaimNames.Sub, admin.Id.ToString()), new Claim(JwtRegisteredClaimNames.UniqueName, admin.UserName)],
            now, expires, new SigningCredentials(new SymmetricSecurityKey(settings.Key), SecurityAlgorithms.HmacSha256));
        Response.Headers.CacheControl = "no-store";
        return Ok(new { accessToken = new JwtSecurityTokenHandler().WriteToken(token), tokenType = "Bearer", expiresAtUtc = expires });
    }

    [HttpGet("me")]
    [Authorize]
    public IActionResult Me()
    {
        if (!int.TryParse(User.FindFirstValue(JwtRegisteredClaimNames.Sub), out var id)) return Unauthorized();
        var admin = db.Queryable<Administrator>().InSingle(id);
        return admin is null ? Unauthorized() : Ok(new { admin.Id, admin.UserName });
    }

    [HttpPost("wechat")]
    [AllowAnonymous]
    public IActionResult WeChat() => StatusCode(StatusCodes.Status501NotImplemented,
        new { message = "微信登录尚未配置或实现，当前不会验证微信身份。" });
}