using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SqlSugar;

namespace Felix.Api.Controllers;

[ApiController]
[Authorize(Policy = "tasks.manage")]
[Route("api/tasks")]
public sealed class TasksController(ISqlSugarClient db) : ControllerBase
{
    [HttpGet]
    public IActionResult List([FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        if (page < 1 || page > 100000 || pageSize is < 1 or > 100)
            return BadRequest(new { message = "page 须为 1–100000，pageSize 须为 1–100。" });
        var total = 0;
        var items = db.Queryable<TaskItem>().OrderByDescending(x => x.Id).ToPageList(page, pageSize, ref total);
        return Ok(new { items, total, page, pageSize });
    }

    [HttpGet("{id:int}")]
    public IActionResult Get(int id)
    {
        var item = db.Queryable<TaskItem>().InSingle(id);
        return item is null ? NotFound() : Ok(item);
    }

    [HttpPost]
    public IActionResult Create(TaskRequest request)
    {
        var title = request.Title.Trim();
        if (title.Length == 0) return BadRequest(new { message = "标题不能为空。" });
        var now = DateTime.UtcNow;
        var item = new TaskItem { Title = title, Description = request.Description?.Trim() ?? "", IsCompleted = request.IsCompleted, CreatedAtUtc = now, UpdatedAtUtc = now };
        item.Id = db.Insertable(item).ExecuteReturnIdentity();
        return CreatedAtAction(nameof(Get), new { id = item.Id }, item);
    }

    [HttpPut("{id:int}")]
    public IActionResult Update(int id, TaskRequest request)
    {
        var title = request.Title.Trim();
        if (title.Length == 0) return BadRequest(new { message = "标题不能为空。" });
        var item = db.Queryable<TaskItem>().InSingle(id);
        if (item is null) return NotFound();
        item.Title = title;
        item.Description = request.Description?.Trim() ?? "";
        item.IsCompleted = request.IsCompleted;
        item.UpdatedAtUtc = DateTime.UtcNow;
        return db.Updateable(item).ExecuteCommand() == 0 ? NotFound() : Ok(item);
    }

    [HttpDelete("{id:int}")]
    public IActionResult Delete(int id) => db.Deleteable<TaskItem>().In(id).ExecuteCommand() == 0 ? NotFound() : NoContent();
}