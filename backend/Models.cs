using System.ComponentModel.DataAnnotations;
using SqlSugar;

namespace Felix.Api;

[SugarTable("Administrators")]
public sealed class Administrator
{
    [SugarColumn(IsPrimaryKey = true, IsIdentity = true)]
    public int Id { get; set; }
    [SugarColumn(Length = 100, IsNullable = false)]
    public string UserName { get; set; } = "";
    [SugarColumn(Length = 500, IsNullable = false)]
    public string PasswordHash { get; set; } = "";
}

[SugarTable("Tasks")]
public sealed class TaskItem
{
    [SugarColumn(IsPrimaryKey = true, IsIdentity = true)]
    public int Id { get; set; }
    [SugarColumn(Length = 200, IsNullable = false)]
    public string Title { get; set; } = "";
    [SugarColumn(Length = 2000, IsNullable = false)]
    public string Description { get; set; } = "";
    public bool IsCompleted { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

public sealed class LoginRequest
{
    [Required, StringLength(100)]
    public string UserName { get; set; } = "";
    [Required, StringLength(256)]
    public string Password { get; set; } = "";
}

public sealed class TaskRequest
{
    [Required, StringLength(200)]
    public string Title { get; set; } = "";
    [StringLength(2000)]
    public string? Description { get; set; }
    public bool IsCompleted { get; set; }
}

[SugarTable("Departments")]
public sealed class Department
{
    [SugarColumn(IsPrimaryKey = true, IsIdentity = true)]
    public int Id { get; set; }
    [SugarColumn(IsNullable = true)]
    public int? ParentId { get; set; }
    [SugarColumn(Length = 100, IsNullable = false)]
    public string Name { get; set; } = "";
    public int SortOrder { get; set; }
    public bool IsEnabled { get; set; } = true;
}

public sealed class DepartmentRequest
{
    public int? ParentId { get; set; }
    [Required, StringLength(100)]
    public string Name { get; set; } = "";
    public int SortOrder { get; set; }
    public bool IsEnabled { get; set; } = true;
}

[SugarTable("Users")]
public sealed class SystemUser
{
    [SugarColumn(IsPrimaryKey = true, IsIdentity = true)] public int Id { get; set; }
    [SugarColumn(Length = 100, IsNullable = false)] public string UserName { get; set; } = "";
    [SugarColumn(Length = 500, IsNullable = false)] public string PasswordHash { get; set; } = "";
    [SugarColumn(Length = 100, IsNullable = false)] public string DisplayName { get; set; } = "";
    [SugarColumn(IsNullable = true)] public int? DepartmentId { get; set; }
    public bool IsEnabled { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }
}

[SugarTable("Roles")]
public sealed class SystemRole
{
    [SugarColumn(IsPrimaryKey = true, IsIdentity = true)] public int Id { get; set; }
    [SugarColumn(Length = 100, IsNullable = false)] public string Name { get; set; } = "";
    [SugarColumn(Length = 100, IsNullable = false)] public string Code { get; set; } = "";
    [SugarColumn(Length = 500, IsNullable = false)] public string Description { get; set; } = "";
    public bool IsEnabled { get; set; } = true;
}

[SugarTable("Permissions")]
public sealed class SystemPermission
{
    [SugarColumn(IsPrimaryKey = true, IsIdentity = true)] public int Id { get; set; }
    [SugarColumn(Length = 150, IsNullable = false)] public string Code { get; set; } = "";
    [SugarColumn(Length = 100, IsNullable = false)] public string Name { get; set; } = "";
}

[SugarTable("Menus")]
public sealed class SystemMenu
{
    [SugarColumn(IsPrimaryKey = true, IsIdentity = true)] public int Id { get; set; }
    [SugarColumn(IsNullable = true)] public int? ParentId { get; set; }
    [SugarColumn(Length = 100, IsNullable = false)] public string Name { get; set; } = "";
    [SugarColumn(Length = 200, IsNullable = false)] public string Path { get; set; } = "";
    [SugarColumn(Length = 100, IsNullable = false)] public string Icon { get; set; } = "";
    [SugarColumn(Length = 150, IsNullable = false)] public string PermissionCode { get; set; } = "";
    public int SortOrder { get; set; }
    public bool IsEnabled { get; set; } = true;
}

[SugarTable("DictionaryTypes")]
public sealed class DictionaryType
{
    [SugarColumn(IsPrimaryKey = true, IsIdentity = true)] public int Id { get; set; }
    [SugarColumn(Length = 100, IsNullable = false)] public string Name { get; set; } = "";
    [SugarColumn(Length = 100, IsNullable = false)] public string Code { get; set; } = "";
    public bool IsEnabled { get; set; } = true;
}

[SugarTable("DictionaryItems")]
public sealed class DictionaryItem
{
    [SugarColumn(IsPrimaryKey = true, IsIdentity = true)] public int Id { get; set; }
    public int TypeId { get; set; }
    [SugarColumn(Length = 100, IsNullable = false)] public string Label { get; set; } = "";
    [SugarColumn(Length = 100, IsNullable = false)] public string Value { get; set; } = "";
    public int SortOrder { get; set; }
    public bool IsEnabled { get; set; } = true;
}

public sealed class UserRequest
{
    [Required, StringLength(100)] public string UserName { get; set; } = "";
    [Required, StringLength(100)] public string DisplayName { get; set; } = "";
    [StringLength(256)] public string? Password { get; set; }
    public int? DepartmentId { get; set; }
    public bool IsEnabled { get; set; } = true;
    public List<int> RoleIds { get; set; } = [];
}

public sealed class RoleRequest
{
    [Required, StringLength(100)] public string Name { get; set; } = "";
    [Required, StringLength(100)] public string Code { get; set; } = "";
    [StringLength(500)] public string? Description { get; set; }
    public bool IsEnabled { get; set; } = true;
    public List<int> PermissionIds { get; set; } = [];
    public List<int> MenuIds { get; set; } = [];
}

public sealed class MenuRequest
{
    public int? ParentId { get; set; }
    [Required, StringLength(100)] public string Name { get; set; } = "";
    [StringLength(200)] public string? Path { get; set; }
    [StringLength(100)] public string? Icon { get; set; }
    [StringLength(150)] public string? PermissionCode { get; set; }
    public int SortOrder { get; set; }
    public bool IsEnabled { get; set; } = true;
}

public sealed class DictionaryTypeRequest
{
    [Required, StringLength(100)] public string Name { get; set; } = "";
    [Required, StringLength(100)] public string Code { get; set; } = "";
    public bool IsEnabled { get; set; } = true;
}

public sealed class DictionaryItemRequest
{
    [Required, StringLength(100)] public string Label { get; set; } = "";
    [Required, StringLength(100)] public string Value { get; set; } = "";
    public int SortOrder { get; set; }
    public bool IsEnabled { get; set; } = true;
}

[SugarTable("LeaveApplications")]
public sealed class LeaveApplication
{
    [SugarColumn(IsPrimaryKey = true, IsIdentity = true)] public int Id { get; set; }
    public int UserId { get; set; }
    public DateTime StartAtUtc { get; set; }
    public DateTime EndAtUtc { get; set; }
    [SugarColumn(Length = 1000, IsNullable = false)] public string Reason { get; set; } = "";
    [SugarColumn(Length = 20, IsNullable = false)] public string Status { get; set; } = "Pending";
    [SugarColumn(Length = 1000, IsNullable = false)] public string ReviewNote { get; set; } = "";
    [SugarColumn(IsNullable = true)] public int? ReviewedByUserId { get; set; }
    [SugarColumn(IsNullable = true)] public DateTime? ReviewedAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

public sealed class LeaveApplicationRequest
{
    [Required] public DateTimeOffset StartAt { get; set; }
    [Required] public DateTimeOffset EndAt { get; set; }
    [Required, StringLength(1000)] public string Reason { get; set; } = "";
}

public sealed class LeaveReviewRequest
{
    [StringLength(1000)] public string? Note { get; set; }
}