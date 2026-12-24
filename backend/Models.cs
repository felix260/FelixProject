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