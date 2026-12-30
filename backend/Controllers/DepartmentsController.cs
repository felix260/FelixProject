using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SqlSugar;

namespace Felix.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/departments")]
public sealed class DepartmentsController(ISqlSugarClient db) : ControllerBase
{
    [HttpGet]
    public IActionResult List() => Ok(db.Queryable<Department>().OrderBy(x => x.SortOrder).OrderBy(x => x.Id).ToList());

    [HttpPost, Authorize(Policy = "system.departments")]
    public IActionResult Create(DepartmentRequest request)
    {
        var error = Validate(request, null);
        if (error is not null) return BadRequest(new { message = error });
        var item = new Department { Name = request.Name.Trim(), ParentId = request.ParentId, SortOrder = request.SortOrder, IsEnabled = request.IsEnabled };
        item.Id = db.Insertable(item).ExecuteReturnIdentity();
        return Ok(item);
    }

    [HttpPut("{id:int}"), Authorize(Policy = "system.departments")]
    public IActionResult Update(int id, DepartmentRequest request)
    {
        var item = db.Queryable<Department>().InSingle(id);
        if (item is null) return NotFound();
        var error = Validate(request, id);
        if (error is not null) return BadRequest(new { message = error });
        item.Name = request.Name.Trim();
        item.ParentId = request.ParentId;
        item.SortOrder = request.SortOrder;
        item.IsEnabled = request.IsEnabled;
        db.Updateable(item).ExecuteCommand();
        return Ok(item);
    }

    [HttpDelete("{id:int}"), Authorize(Policy = "system.departments")]
    public IActionResult Delete(int id)
    {
        if (db.Queryable<Department>().Any(x => x.ParentId == id)) return Conflict(new { message = "存在下级部门，不能删除。" });
        if (db.Queryable<SystemUser>().Any(x => x.DepartmentId == id)) return Conflict(new { message = "仍有用户属于该部门，不能删除。" });
        return db.Deleteable<Department>().In(id).ExecuteCommand() == 0 ? NotFound() : NoContent();
    }

    private string? Validate(DepartmentRequest request, int? id)
    {
        if (string.IsNullOrWhiteSpace(request.Name)) return "部门名称不能为空。";
        var visited = new HashSet<int>();
        var parent = request.ParentId;
        while (parent.HasValue)
        {
            if (parent == id || !visited.Add(parent.Value)) return "不能将部门设置为自身或下级部门的子部门。";
            var department = db.Queryable<Department>().InSingle(parent.Value);
            if (department is null) return "上级部门不存在。";
            parent = department.ParentId;
        }
        return null;
    }
}