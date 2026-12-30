using System.IdentityModel.Tokens.Jwt;
using Microsoft.AspNetCore.Authorization;
using SqlSugar;

namespace Felix.Api;

public sealed record PermissionRequirement(string Code) : IAuthorizationRequirement;

public sealed class PermissionHandler(ISqlSugarClient db) : AuthorizationHandler<PermissionRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        var idText = context.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (!int.TryParse(idText, out var userId)) return Task.CompletedTask;
        var allowed = db.Ado.GetInt("""
            SELECT COUNT(*) FROM Users u JOIN UserRoles ur ON ur.UserId = u.Id
            JOIN Roles r ON r.Id = ur.RoleId AND r.IsEnabled = 1
            JOIN RolePermissions rp ON rp.RoleId = r.Id
            JOIN Permissions p ON p.Id = rp.PermissionId
            WHERE u.Id = @userId AND u.IsEnabled = 1 AND p.Code = @code
            """, new { userId, code = requirement.Code });
        if (allowed > 0) context.Succeed(requirement);
        return Task.CompletedTask;
    }
}