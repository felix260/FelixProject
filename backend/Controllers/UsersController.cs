using System.IdentityModel.Tokens.Jwt;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SqlSugar;

namespace Felix.Api.Controllers;

[ApiController, Authorize(Policy = "system.users"), Route("api/users")]
public sealed class UsersController(ISqlSugarClient db, IPasswordHasher<SystemUser> hasher) : ControllerBase
{
    [HttpGet]
    public IActionResult List() => Ok(db.Ado.GetDataTable("""
        SELECT u.Id, u.UserName, u.DisplayName, u.DepartmentId, d.Name AS DepartmentName, u.IsEnabled, u.CreatedAtUtc,
               COALESCE((SELECT group_concat(r.Name, ', ') FROM UserRoles ur JOIN Roles r ON r.Id = ur.RoleId WHERE ur.UserId = u.Id), '') AS RoleNames,
               COALESCE((SELECT group_concat(ur.RoleId, ',') FROM UserRoles ur WHERE ur.UserId = u.Id), '') AS RoleIds
        FROM Users u LEFT JOIN Departments d ON d.Id = u.DepartmentId ORDER BY u.Id
        """).Rows.Cast<System.Data.DataRow>().Select(r => new {
            id = Convert.ToInt32(r["Id"]), userName = r["UserName"].ToString(), displayName = r["DisplayName"].ToString(),
            departmentId = r["DepartmentId"] is DBNull ? (int?)null : Convert.ToInt32(r["DepartmentId"]),
            departmentName = r["DepartmentName"] is DBNull ? "" : r["DepartmentName"].ToString(),
            isEnabled = Convert.ToBoolean(r["IsEnabled"]), createdAtUtc = r["CreatedAtUtc"].ToString(), roleNames = r["RoleNames"].ToString(),
            roleIds = r["RoleIds"].ToString()!.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray()
        }));

    [HttpPost]
    public IActionResult Create(UserRequest request)
    {
        var error = Validate(request, null, requirePassword: true);
        if (error is not null) return BadRequest(new { message = error });
        var user = new SystemUser { UserName = request.UserName.Trim(), DisplayName = request.DisplayName.Trim(), DepartmentId = request.DepartmentId, IsEnabled = request.IsEnabled, CreatedAtUtc = DateTime.UtcNow };
        user.PasswordHash = hasher.HashPassword(user, request.Password!);
        db.Ado.BeginTran();
        try { user.Id = db.Insertable(user).ExecuteReturnIdentity(); SetRoles(user.Id, request.RoleIds); db.Ado.CommitTran(); }
        catch { db.Ado.RollbackTran(); throw; }
        return Ok(new { user.Id, user.UserName, user.DisplayName, user.DepartmentId, user.IsEnabled });
    }

    [HttpPut("{id:int}")]
    public IActionResult Update(int id, UserRequest request)
    {
        var user = db.Queryable<SystemUser>().InSingle(id);
        if (user is null) return NotFound();
        var error = Validate(request, id, requirePassword: false);
        if (error is not null) return BadRequest(new { message = error });
        if (id == CurrentUserId() && !request.IsEnabled) return BadRequest(new { message = "不能停用当前登录账号。" });
        if (id == CurrentUserId())
        {
            var adminRole = db.Queryable<SystemRole>().First(x => x.Code == "superadmin");
            if (adminRole is not null && !request.RoleIds.Contains(adminRole.Id)) return BadRequest(new { message = "不能移除当前账号的超级管理员角色。" });
        }
        user.UserName = request.UserName.Trim();
        user.DisplayName = request.DisplayName.Trim();
        user.DepartmentId = request.DepartmentId;
        user.IsEnabled = request.IsEnabled;
        if (!string.IsNullOrEmpty(request.Password)) user.PasswordHash = hasher.HashPassword(user, request.Password);
        db.Ado.BeginTran();
        try { db.Updateable(user).ExecuteCommand(); SetRoles(id, request.RoleIds); db.Ado.CommitTran(); }
        catch { db.Ado.RollbackTran(); throw; }
        return Ok(new { user.Id, user.UserName, user.DisplayName, user.DepartmentId, user.IsEnabled });
    }

    [HttpDelete("{id:int}")]
    public IActionResult Delete(int id)
    {
        if (id == CurrentUserId()) return BadRequest(new { message = "不能删除当前登录账号。" });
        db.Ado.ExecuteCommand("DELETE FROM UserRoles WHERE UserId = @id", new { id });
        return db.Deleteable<SystemUser>().In(id).ExecuteCommand() == 0 ? NotFound() : NoContent();
    }

    private int CurrentUserId() => int.TryParse(User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var id) ? id : 0;
    private string? Validate(UserRequest request, int? id, bool requirePassword)
    {
        if (string.IsNullOrWhiteSpace(request.UserName) || string.IsNullOrWhiteSpace(request.DisplayName)) return "用户名和显示名称不能为空。";
        if (requirePassword && (request.Password?.Length is < 6 or > 256)) return "初始密码长度须为 6–256 个字符。";
        if (!string.IsNullOrEmpty(request.Password) && request.Password.Length is < 6 or > 256) return "新密码长度须为 6–256 个字符。";
        if (db.Queryable<SystemUser>().Any(x => x.UserName == request.UserName.Trim() && x.Id != (id ?? 0))) return "用户名已存在。";
        if (request.DepartmentId.HasValue && !db.Queryable<Department>().Any(x => x.Id == request.DepartmentId && x.IsEnabled)) return "部门不存在或已停用。";
        var roleIds = request.RoleIds.Distinct().ToArray();
        if (roleIds.Length != request.RoleIds.Count || roleIds.Any(roleId => !db.Queryable<SystemRole>().Any(x => x.Id == roleId && x.IsEnabled))) return "角色无效或已停用。";
        return null;
    }
    private void SetRoles(int userId, IEnumerable<int> roleIds)
    {
        db.Ado.ExecuteCommand("DELETE FROM UserRoles WHERE UserId = @userId", new { userId });
        foreach (var roleId in roleIds.Distinct()) db.Ado.ExecuteCommand("INSERT INTO UserRoles (UserId, RoleId) VALUES (@userId, @roleId)", new { userId, roleId });
    }
}