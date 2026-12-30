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
public sealed class AuthController(ISqlSugarClient db, IPasswordHasher<SystemUser> hasher, TokenSettings settings) : ControllerBase
{
    private static readonly string DummyHash = new PasswordHasher<SystemUser>().HashPassword(
        new SystemUser(), Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public IActionResult Login(LoginRequest request)
    {
        var userName = request.UserName.Trim();
        var user = db.Queryable<SystemUser>().First(x => x.UserName == userName);
        var result = hasher.VerifyHashedPassword(user ?? new SystemUser(), user?.PasswordHash ?? DummyHash, request.Password);
        if (user is null || !user.IsEnabled || result == PasswordVerificationResult.Failed)
            return Unauthorized(new { message = "用户名或密码错误。" });

        if (result == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = hasher.HashPassword(user, request.Password);
            db.Updateable(user).UpdateColumns(x => x.PasswordHash).ExecuteCommand();
        }
        var now = DateTime.UtcNow;
        var expires = now.AddMinutes(settings.TokenMinutes);
        var token = new JwtSecurityToken(settings.Issuer, settings.Audience,
            [new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()), new Claim(JwtRegisteredClaimNames.UniqueName, user.UserName)],
            now, expires, new SigningCredentials(new SymmetricSecurityKey(settings.Key), SecurityAlgorithms.HmacSha256));
        Response.Headers.CacheControl = "no-store";
        return Ok(new { accessToken = new JwtSecurityTokenHandler().WriteToken(token), tokenType = "Bearer", expiresAtUtc = expires });
    }

    [HttpGet("me")]
    [Authorize]
    public IActionResult Me()
    {
        if (!int.TryParse(User.FindFirstValue(JwtRegisteredClaimNames.Sub), out var id)) return Unauthorized();
        var user = db.Queryable<SystemUser>().InSingle(id);
        if (user is null || !user.IsEnabled) return Unauthorized();
        var permissions = db.Ado.GetDataTable("""
            SELECT DISTINCT p.Code FROM UserRoles ur
            JOIN Roles r ON r.Id = ur.RoleId AND r.IsEnabled = 1
            JOIN RolePermissions rp ON rp.RoleId = r.Id
            JOIN Permissions p ON p.Id = rp.PermissionId
            WHERE ur.UserId = @userId ORDER BY p.Code
            """, new { userId = user.Id }).Rows.Cast<System.Data.DataRow>().Select(x => (string)x[0]).ToArray();
        var menuPaths = db.Ado.GetDataTable("""
            SELECT DISTINCT m.Path FROM UserRoles ur JOIN Roles r ON r.Id=ur.RoleId AND r.IsEnabled=1
            JOIN RoleMenus rm ON rm.RoleId=r.Id JOIN Menus m ON m.Id=rm.MenuId AND m.IsEnabled=1
            WHERE ur.UserId=@userId AND m.Path <> '' ORDER BY m.SortOrder,m.Id
            """, new { userId = user.Id }).Rows.Cast<System.Data.DataRow>().Select(x => (string)x[0]).ToArray();
        return Ok(new { user.Id, user.UserName, user.DisplayName, user.DepartmentId, permissions, menuPaths });
    }

    [HttpPost("wechat")]
    [AllowAnonymous]
    public IActionResult WeChat() => StatusCode(StatusCodes.Status501NotImplemented,
        new { message = "微信登录尚未配置或实现，当前不会验证微信身份。" });
}