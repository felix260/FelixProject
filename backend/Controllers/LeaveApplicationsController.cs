using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SqlSugar;

namespace Felix.Api.Controllers;

[ApiController]
[Authorize(Policy = "leave.access")]
[Route("api/leaves")]
public sealed class LeaveApplicationsController(ISqlSugarClient db) : ControllerBase
{
    [HttpGet]
    public IActionResult List()
    {
        var userId = CurrentUserId();
        if (userId is null) return Unauthorized();
        var canApprove = HasPermission(userId.Value, "leave.approve");
        var applications = db.Queryable<LeaveApplication>()
            .WhereIF(!canApprove, x => x.UserId == userId.Value)
            .OrderByDescending(x => x.CreatedAtUtc)
            .ToList();
        var userIds = applications.SelectMany(x => x.ReviewedByUserId.HasValue
                ? new[] { x.UserId, x.ReviewedByUserId.Value }
                : new[] { x.UserId })
            .Distinct().ToList();
        var users = userIds.Count == 0
            ? new Dictionary<int, string>()
            : db.Queryable<SystemUser>().Where(x => userIds.Contains(x.Id))
                .ToList().ToDictionary(x => x.Id, x => x.DisplayName);
        return Ok(applications.Select(x => new
        {
            x.Id,
            x.UserId,
            ApplicantName = users.GetValueOrDefault(x.UserId, "已删除用户"),
            StartAtUtc = DateTime.SpecifyKind(x.StartAtUtc, DateTimeKind.Utc),
            EndAtUtc = DateTime.SpecifyKind(x.EndAtUtc, DateTimeKind.Utc),
            x.Reason,
            x.Status,
            x.ReviewNote,
            x.ReviewedByUserId,
            ReviewerName = x.ReviewedByUserId is int reviewerId ? users.GetValueOrDefault(reviewerId) : null,
            ReviewedAtUtc = x.ReviewedAtUtc is DateTime reviewedAt ? (DateTime?)DateTime.SpecifyKind(reviewedAt, DateTimeKind.Utc) : null,
            CreatedAtUtc = DateTime.SpecifyKind(x.CreatedAtUtc, DateTimeKind.Utc),
            UpdatedAtUtc = DateTime.SpecifyKind(x.UpdatedAtUtc, DateTimeKind.Utc)
        }));
    }

    [HttpPost]
    public IActionResult Create(LeaveApplicationRequest request)
    {
        if (request.StartAt == default || request.EndAt == default || request.StartAt >= request.EndAt)
            return BadRequest(new { message = "请假结束时间必须晚于开始时间。" });
        var reason = request.Reason.Trim();
        if (reason.Length == 0) return BadRequest(new { message = "请填写请假事由。" });
        var userId = CurrentUserId();
        if (userId is null) return Unauthorized();
        var now = DateTime.UtcNow;
        var application = new LeaveApplication
        {
            UserId = userId.Value,
            StartAtUtc = request.StartAt.UtcDateTime,
            EndAtUtc = request.EndAt.UtcDateTime,
            Reason = reason,
            Status = "Pending",
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        application.Id = db.Insertable(application).ExecuteReturnIdentity();
        return Ok(new { id = application.Id, application.Status });
    }

    [HttpPut("{id:int}")]
    public IActionResult Update(int id, LeaveApplicationRequest request)
    {
        if (request.StartAt == default || request.EndAt == default || request.StartAt >= request.EndAt)
            return BadRequest(new { message = "请假结束时间必须晚于开始时间。" });
        var reason = request.Reason.Trim();
        if (reason.Length == 0) return BadRequest(new { message = "请填写请假事由。" });
        var userId = CurrentUserId();
        if (userId is null) return Unauthorized();
        var affected = db.Ado.ExecuteCommand("""
            UPDATE LeaveApplications
            SET StartAtUtc = @startAt, EndAtUtc = @endAt, Reason = @reason, UpdatedAtUtc = @updatedAt
            WHERE Id = @id AND UserId = @userId AND Status = 'Pending'
            """, new
        {
            id,
            userId,
            startAt = request.StartAt.UtcDateTime.ToString("O"),
            endAt = request.EndAt.UtcDateTime.ToString("O"),
            reason,
            updatedAt = DateTime.UtcNow.ToString("O")
        });
        if (affected > 0) return NoContent();
        var exists = db.Queryable<LeaveApplication>().Any(x => x.Id == id && x.UserId == userId.Value);
        return exists ? Conflict(new { message = "仅可修改待审批的请假申请。" }) : NotFound();
    }

    [HttpDelete("{id:int}")]
    public IActionResult Cancel(int id)
    {
        var userId = CurrentUserId();
        if (userId is null) return Unauthorized();
        var affected = db.Ado.ExecuteCommand("""
            UPDATE LeaveApplications SET Status = 'Cancelled', UpdatedAtUtc = @updatedAt
            WHERE Id = @id AND UserId = @userId AND Status = 'Pending'
            """, new { id, userId, updatedAt = DateTime.UtcNow.ToString("O") });
        if (affected > 0) return NoContent();
        var exists = db.Queryable<LeaveApplication>().Any(x => x.Id == id && x.UserId == userId.Value);
        return exists ? Conflict(new { message = "仅可撤销待审批的请假申请。" }) : NotFound();
    }

    [HttpPost("{id:int}/approve"), Authorize(Policy = "leave.approve")]
    public IActionResult Approve(int id, LeaveReviewRequest request) => Review(id, "Approved", request.Note);

    [HttpPost("{id:int}/reject"), Authorize(Policy = "leave.approve")]
    public IActionResult Reject(int id, LeaveReviewRequest request)
    {
        var note = request.Note?.Trim() ?? "";
        if (note.Length == 0) return BadRequest(new { message = "驳回时请填写审批意见。" });
        return Review(id, "Rejected", note);
    }

    private IActionResult Review(int id, string status, string? note)
    {
        var userId = CurrentUserId();
        if (userId is null) return Unauthorized();
        if (db.Queryable<LeaveApplication>().Any(x => x.Id == id && x.UserId == userId.Value && x.Status == "Pending"))
            return Conflict(new { message = "不能审批自己的请假申请。" });
        var affected = db.Ado.ExecuteCommand("""
            UPDATE LeaveApplications
            SET Status = @status, ReviewNote = @note, ReviewedByUserId = @userId,
                ReviewedAtUtc = @reviewedAt, UpdatedAtUtc = @reviewedAt
            WHERE Id = @id AND Status = 'Pending'
            """, new
        {
            id,
            status,
            note = note?.Trim() ?? "",
            userId,
            reviewedAt = DateTime.UtcNow.ToString("O")
        });
        if (affected > 0) return NoContent();
        return db.Queryable<LeaveApplication>().Any(x => x.Id == id)
            ? Conflict(new { message = "该申请已处理，列表已过期，请刷新后重试。" })
            : NotFound();
    }

    private int? CurrentUserId()
    {
        var value = User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        return int.TryParse(value, out var id) ? id : null;
    }

    private bool HasPermission(int userId, string code) => db.Ado.GetInt("""
        SELECT COUNT(*) FROM Users u
        JOIN UserRoles ur ON ur.UserId = u.Id
        JOIN Roles r ON r.Id = ur.RoleId AND r.IsEnabled = 1
        JOIN RolePermissions rp ON rp.RoleId = r.Id
        JOIN Permissions p ON p.Id = rp.PermissionId
        WHERE u.Id = @userId AND u.IsEnabled = 1 AND p.Code = @code
        """, new { userId, code }) > 0;
}
