using System.IdentityModel.Tokens.Jwt;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SqlSugar;

namespace Felix.Api.Controllers;

[ApiController, Authorize, Route("api/menus")]
public sealed class MenusController(ISqlSugarClient db) : ControllerBase
{
    [HttpGet]
    public IActionResult List() => Ok(db.Queryable<SystemMenu>().OrderBy(x => x.SortOrder).OrderBy(x => x.Id).ToList());

    [HttpGet("mine"), Authorize]
    public IActionResult Mine()
    {
        if (!int.TryParse(User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId)) return Unauthorized();
        var table = db.Ado.GetDataTable("""
            SELECT DISTINCT m.* FROM Menus m JOIN RoleMenus rm ON rm.MenuId=m.Id
            JOIN Roles r ON r.Id=rm.RoleId AND r.IsEnabled=1 JOIN UserRoles ur ON ur.RoleId=r.Id
            WHERE ur.UserId=@userId AND m.IsEnabled=1 ORDER BY m.SortOrder,m.Id
            """, new { userId });
        return Ok(table.Rows.Cast<System.Data.DataRow>().Select(row => new {
            id = Convert.ToInt32(row["Id"]), parentId = row["ParentId"] is DBNull ? (int?)null : Convert.ToInt32(row["ParentId"]),
            name = row["Name"].ToString(), path = row["Path"].ToString(), icon = row["Icon"].ToString(),
            permissionCode = row["PermissionCode"].ToString(), sortOrder = Convert.ToInt32(row["SortOrder"]), isEnabled = Convert.ToBoolean(row["IsEnabled"])
        }));
    }

    [HttpPost, Authorize(Policy = "system.menus")]
    public IActionResult Create(MenuRequest request)
    {
        var error = Validate(request, null);
        if (error is not null) return BadRequest(new { message = error });
        var item = new SystemMenu { ParentId = request.ParentId, Name = request.Name.Trim(), Path = request.Path?.Trim() ?? "", Icon = request.Icon?.Trim() ?? "", PermissionCode = request.PermissionCode?.Trim() ?? "", SortOrder = request.SortOrder, IsEnabled = request.IsEnabled };
        item.Id = db.Insertable(item).ExecuteReturnIdentity(); return Ok(item);
    }

    [HttpPut("{id:int}"), Authorize(Policy = "system.menus")]
    public IActionResult Update(int id, MenuRequest request)
    {
        var item = db.Queryable<SystemMenu>().InSingle(id); if (item is null) return NotFound();
        var error = Validate(request, id); if (error is not null) return BadRequest(new { message = error });
        item.ParentId = request.ParentId; item.Name = request.Name.Trim(); item.Path = request.Path?.Trim() ?? ""; item.Icon = request.Icon?.Trim() ?? ""; item.PermissionCode = request.PermissionCode?.Trim() ?? ""; item.SortOrder = request.SortOrder; item.IsEnabled = request.IsEnabled;
        db.Updateable(item).ExecuteCommand(); return Ok(item);
    }

    [HttpDelete("{id:int}"), Authorize(Policy = "system.menus")]
    public IActionResult Delete(int id)
    {
        if (db.Queryable<SystemMenu>().Any(x => x.ParentId == id)) return Conflict(new { message = "存在子菜单，不能删除。" });
        if (db.Ado.GetInt("SELECT COUNT(*) FROM RoleMenus WHERE MenuId=@id", new { id }) > 0) return Conflict(new { message = "菜单仍分配给角色，请先解除分配。" });
        return db.Deleteable<SystemMenu>().In(id).ExecuteCommand() == 0 ? NotFound() : NoContent();
    }

    private string? Validate(MenuRequest request, int? id)
    {
        if (string.IsNullOrWhiteSpace(request.Name)) return "菜单名称不能为空。";
        var parent = request.ParentId; var seen = new HashSet<int>();
        while (parent.HasValue)
        {
            if (parent == id || !seen.Add(parent.Value)) return "菜单不能成为自身或下级菜单的子菜单。";
            var item = db.Queryable<SystemMenu>().InSingle(parent.Value);
            if (item is null) return "上级菜单不存在。";
            parent = item.ParentId;
        }
        return null;
    }
}