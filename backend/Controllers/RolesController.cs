using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SqlSugar;

namespace Felix.Api.Controllers;

[ApiController, Authorize, Route("api/roles")]
public sealed class RolesController(ISqlSugarClient db) : ControllerBase
{
    [HttpGet, Authorize(Policy = "system.roles")]
    public IActionResult List()
    {
        var roles = db.Queryable<SystemRole>().OrderBy(x => x.Id).ToList();
        return Ok(roles.Select(role => new {
            role.Id, role.Name, role.Code, role.Description, role.IsEnabled,
            permissionIds = db.Ado.GetDataTable("SELECT PermissionId FROM RolePermissions WHERE RoleId=@id", new { id = role.Id }).Rows.Cast<System.Data.DataRow>().Select(x => Convert.ToInt32(x[0])).ToArray(),
            menuIds = db.Ado.GetDataTable("SELECT MenuId FROM RoleMenus WHERE RoleId=@id", new { id = role.Id }).Rows.Cast<System.Data.DataRow>().Select(x => Convert.ToInt32(x[0])).ToArray()
        }));
    }

    [HttpGet("permissions"), Authorize(Policy = "system.roles")]
    public IActionResult Permissions() => Ok(db.Queryable<SystemPermission>().OrderBy(x => x.Id).ToList());

    [HttpGet("assignable"), Authorize(Policy = "system.users")]
    public IActionResult Assignable() => Ok(db.Queryable<SystemRole>().Where(x => x.IsEnabled).OrderBy(x => x.Name).ToList());

    [HttpPost, Authorize(Policy = "system.roles")]
    public IActionResult Create(RoleRequest request)
    {
        var error = Validate(request, null);
        if (error is not null) return BadRequest(new { message = error });
        var role = new SystemRole { Name = request.Name.Trim(), Code = request.Code.Trim(), Description = request.Description?.Trim() ?? "", IsEnabled = request.IsEnabled };
        db.Ado.BeginTran();
        try { role.Id = db.Insertable(role).ExecuteReturnIdentity(); SetAssignments(role.Id, request); db.Ado.CommitTran(); }
        catch { db.Ado.RollbackTran(); throw; }
        return Ok(role);
    }

    [HttpPut("{id:int}"), Authorize(Policy = "system.roles")]
    public IActionResult Update(int id, RoleRequest request)
    {
        var role = db.Queryable<SystemRole>().InSingle(id);
        if (role is null) return NotFound();
        if (role.Code == "superadmin") return BadRequest(new { message = "内置超级管理员角色不可修改。" });
        var error = Validate(request, id);
        if (error is not null) return BadRequest(new { message = error });
        role.Name = request.Name.Trim(); role.Code = request.Code.Trim(); role.Description = request.Description?.Trim() ?? ""; role.IsEnabled = request.IsEnabled;
        db.Ado.BeginTran();
        try { db.Updateable(role).ExecuteCommand(); SetAssignments(id, request); db.Ado.CommitTran(); }
        catch { db.Ado.RollbackTran(); throw; }
        return Ok(role);
    }

    [HttpDelete("{id:int}"), Authorize(Policy = "system.roles")]
    public IActionResult Delete(int id)
    {
        var role = db.Queryable<SystemRole>().InSingle(id);
        if (role is null) return NotFound();
        if (role.Code == "superadmin") return BadRequest(new { message = "内置超级管理员角色不可删除。" });
        if (db.Ado.GetInt("SELECT COUNT(*) FROM UserRoles WHERE RoleId=@id", new { id }) > 0) return Conflict(new { message = "该角色仍分配给用户，不能删除。" });
        db.Ado.BeginTran();
        try { db.Ado.ExecuteCommand("DELETE FROM RolePermissions WHERE RoleId=@id", new { id }); db.Ado.ExecuteCommand("DELETE FROM RoleMenus WHERE RoleId=@id", new { id }); db.Deleteable<SystemRole>().In(id).ExecuteCommand(); db.Ado.CommitTran(); }
        catch { db.Ado.RollbackTran(); throw; }
        return NoContent();
    }

    private string? Validate(RoleRequest request, int? id)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Code)) return "角色名称和编码不能为空。";
        if (db.Queryable<SystemRole>().Any(x => (x.Name == request.Name.Trim() || x.Code == request.Code.Trim()) && x.Id != (id ?? 0))) return "角色名称或编码已存在。";
        if (request.PermissionIds.Distinct().Count() != request.PermissionIds.Count || request.PermissionIds.Any(x => !db.Queryable<SystemPermission>().Any(p => p.Id == x))) return "包含无效权限。";
        if (request.MenuIds.Distinct().Count() != request.MenuIds.Count || request.MenuIds.Any(x => !db.Queryable<SystemMenu>().Any(m => m.Id == x))) return "包含无效菜单。";
        return null;
    }
    private void SetAssignments(int roleId, RoleRequest request)
    {
        db.Ado.ExecuteCommand("DELETE FROM RolePermissions WHERE RoleId=@roleId", new { roleId });
        db.Ado.ExecuteCommand("DELETE FROM RoleMenus WHERE RoleId=@roleId", new { roleId });
        foreach (var permissionId in request.PermissionIds.Distinct()) db.Ado.ExecuteCommand("INSERT INTO RolePermissions(RoleId,PermissionId) VALUES(@roleId,@permissionId)", new { roleId, permissionId });
        foreach (var menuId in request.MenuIds.Distinct()) db.Ado.ExecuteCommand("INSERT INTO RoleMenus(RoleId,MenuId) VALUES(@roleId,@menuId)", new { roleId, menuId });
    }
}