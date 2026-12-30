using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SqlSugar;

namespace Felix.Api.Controllers;

[ApiController, Authorize(Policy = "system.dictionaries"), Route("api/dictionaries")]
public sealed class DictionariesController(ISqlSugarClient db) : ControllerBase
{
    [HttpGet]
    public IActionResult List() => Ok(db.Queryable<DictionaryType>().OrderBy(x => x.Id).ToList().Select(type => new {
        type.Id, type.Name, type.Code, type.IsEnabled,
        items = db.Queryable<DictionaryItem>().Where(x => x.TypeId == type.Id).OrderBy(x => x.SortOrder).OrderBy(x => x.Id).ToList()
    }));

    [HttpPost("types")]
    public IActionResult CreateType(DictionaryTypeRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Code)) return BadRequest(new { message = "字典名称和编码不能为空。" });
        if (db.Queryable<DictionaryType>().Any(x => x.Code == request.Code.Trim())) return Conflict(new { message = "字典编码已存在。" });
        var type = new DictionaryType { Name = request.Name.Trim(), Code = request.Code.Trim(), IsEnabled = request.IsEnabled };
        type.Id = db.Insertable(type).ExecuteReturnIdentity(); return Ok(type);
    }

    [HttpPut("types/{id:int}")]
    public IActionResult UpdateType(int id, DictionaryTypeRequest request)
    {
        var type = db.Queryable<DictionaryType>().InSingle(id); if (type is null) return NotFound();
        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Code)) return BadRequest(new { message = "字典名称和编码不能为空。" });
        if (db.Queryable<DictionaryType>().Any(x => x.Code == request.Code.Trim() && x.Id != id)) return Conflict(new { message = "字典编码已存在。" });
        type.Name = request.Name.Trim(); type.Code = request.Code.Trim(); type.IsEnabled = request.IsEnabled;
        db.Updateable(type).ExecuteCommand(); return Ok(type);
    }

    [HttpDelete("types/{id:int}")]
    public IActionResult DeleteType(int id)
    {
        if (!db.Queryable<DictionaryType>().Any(x => x.Id == id)) return NotFound();
        db.Ado.BeginTran();
        try { db.Deleteable<DictionaryItem>().Where(x => x.TypeId == id).ExecuteCommand(); db.Deleteable<DictionaryType>().In(id).ExecuteCommand(); db.Ado.CommitTran(); }
        catch { db.Ado.RollbackTran(); throw; }
        return NoContent();
    }

    [HttpPost("types/{typeId:int}/items")]
    public IActionResult CreateItem(int typeId, DictionaryItemRequest request)
    {
        if (!db.Queryable<DictionaryType>().Any(x => x.Id == typeId)) return NotFound(new { message = "字典类型不存在。" });
        if (string.IsNullOrWhiteSpace(request.Label) || string.IsNullOrWhiteSpace(request.Value)) return BadRequest(new { message = "字典标签和值不能为空。" });
        if (db.Queryable<DictionaryItem>().Any(x => x.TypeId == typeId && x.Value == request.Value.Trim())) return Conflict(new { message = "该字典值已存在。" });
        var item = new DictionaryItem { TypeId = typeId, Label = request.Label.Trim(), Value = request.Value.Trim(), SortOrder = request.SortOrder, IsEnabled = request.IsEnabled };
        item.Id = db.Insertable(item).ExecuteReturnIdentity(); return Ok(item);
    }

    [HttpPut("items/{id:int}")]
    public IActionResult UpdateItem(int id, DictionaryItemRequest request)
    {
        var item = db.Queryable<DictionaryItem>().InSingle(id); if (item is null) return NotFound();
        if (string.IsNullOrWhiteSpace(request.Label) || string.IsNullOrWhiteSpace(request.Value)) return BadRequest(new { message = "字典标签和值不能为空。" });
        if (db.Queryable<DictionaryItem>().Any(x => x.TypeId == item.TypeId && x.Value == request.Value.Trim() && x.Id != id)) return Conflict(new { message = "该字典值已存在。" });
        item.Label = request.Label.Trim(); item.Value = request.Value.Trim(); item.SortOrder = request.SortOrder; item.IsEnabled = request.IsEnabled;
        db.Updateable(item).ExecuteCommand(); return Ok(item);
    }

    [HttpDelete("items/{id:int}")]
    public IActionResult DeleteItem(int id) => db.Deleteable<DictionaryItem>().In(id).ExecuteCommand() == 0 ? NotFound() : NoContent();
}