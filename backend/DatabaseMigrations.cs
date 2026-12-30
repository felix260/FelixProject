using SqlSugar;

namespace Felix.Api;

/// <summary>按版本升级数据库；已执行的迁移不可修改。</summary>
public static class DatabaseMigrations
{
    private static readonly (int Version, string Sql)[] Migrations =
    [
        (1, """
            CREATE TABLE IF NOT EXISTS Administrators (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                UserName TEXT NOT NULL,
                PasswordHash TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS Tasks (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Title TEXT NOT NULL,
                Description TEXT NOT NULL,
                IsCompleted INTEGER NOT NULL,
                CreatedAtUtc DATETIME NOT NULL,
                UpdatedAtUtc DATETIME NOT NULL
            );
            """),
        (2, """
            CREATE TABLE Departments (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                ParentId INTEGER NULL REFERENCES Departments(Id),
                Name TEXT NOT NULL,
                SortOrder INTEGER NOT NULL DEFAULT 0,
                IsEnabled INTEGER NOT NULL DEFAULT 1
            );
            CREATE INDEX IX_Departments_ParentId ON Departments(ParentId);
            """),
        (3, """
            CREATE TABLE Users (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                UserName TEXT NOT NULL COLLATE NOCASE UNIQUE,
                PasswordHash TEXT NOT NULL,
                DisplayName TEXT NOT NULL,
                DepartmentId INTEGER NULL REFERENCES Departments(Id),
                IsEnabled INTEGER NOT NULL DEFAULT 1,
                CreatedAtUtc TEXT NOT NULL
            );
            INSERT OR IGNORE INTO Users (Id, UserName, PasswordHash, DisplayName, DepartmentId, IsEnabled, CreatedAtUtc)
            SELECT Id, UserName, PasswordHash, UserName, NULL, 1, strftime('%Y-%m-%dT%H:%M:%fZ','now') FROM Administrators;

            CREATE TABLE Roles (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL UNIQUE,
                Code TEXT NOT NULL UNIQUE,
                Description TEXT NOT NULL DEFAULT '',
                IsEnabled INTEGER NOT NULL DEFAULT 1
            );
            CREATE TABLE Permissions (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Code TEXT NOT NULL UNIQUE,
                Name TEXT NOT NULL
            );
            CREATE TABLE Menus (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                ParentId INTEGER NULL REFERENCES Menus(Id),
                Name TEXT NOT NULL,
                Path TEXT NOT NULL DEFAULT '',
                Icon TEXT NOT NULL DEFAULT '',
                PermissionCode TEXT NOT NULL DEFAULT '',
                SortOrder INTEGER NOT NULL DEFAULT 0,
                IsEnabled INTEGER NOT NULL DEFAULT 1
            );
            CREATE TABLE UserRoles (
                UserId INTEGER NOT NULL REFERENCES Users(Id) ON DELETE CASCADE,
                RoleId INTEGER NOT NULL REFERENCES Roles(Id) ON DELETE CASCADE,
                PRIMARY KEY (UserId, RoleId)
            );
            CREATE TABLE RolePermissions (
                RoleId INTEGER NOT NULL REFERENCES Roles(Id) ON DELETE CASCADE,
                PermissionId INTEGER NOT NULL REFERENCES Permissions(Id) ON DELETE CASCADE,
                PRIMARY KEY (RoleId, PermissionId)
            );
            CREATE TABLE RoleMenus (
                RoleId INTEGER NOT NULL REFERENCES Roles(Id) ON DELETE CASCADE,
                MenuId INTEGER NOT NULL REFERENCES Menus(Id) ON DELETE CASCADE,
                PRIMARY KEY (RoleId, MenuId)
            );
            CREATE TABLE DictionaryTypes (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL,
                Code TEXT NOT NULL UNIQUE,
                IsEnabled INTEGER NOT NULL DEFAULT 1
            );
            CREATE TABLE DictionaryItems (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                TypeId INTEGER NOT NULL REFERENCES DictionaryTypes(Id) ON DELETE CASCADE,
                Label TEXT NOT NULL,
                Value TEXT NOT NULL,
                SortOrder INTEGER NOT NULL DEFAULT 0,
                IsEnabled INTEGER NOT NULL DEFAULT 1,
                UNIQUE(TypeId, Value)
            );
            CREATE INDEX IX_Users_DepartmentId ON Users(DepartmentId);
            CREATE INDEX IX_UserRoles_RoleId ON UserRoles(RoleId);
            CREATE INDEX IX_RolePermissions_PermissionId ON RolePermissions(PermissionId);
            CREATE INDEX IX_RoleMenus_MenuId ON RoleMenus(MenuId);
            CREATE INDEX IX_DictionaryItems_TypeId ON DictionaryItems(TypeId);
            INSERT INTO Roles (Name, Code, Description, IsEnabled) VALUES ('超级管理员', 'superadmin', '系统内置管理员角色', 1);
            INSERT INTO Permissions (Code, Name) VALUES
                ('system.users', '用户管理'), ('system.departments', '部门管理'),
                ('system.roles', '角色权限管理'), ('system.menus', '菜单管理'),
                ('system.dictionaries', '字典管理'), ('tasks.manage', '任务管理');
            INSERT INTO Menus (Name, Path, Icon, PermissionCode, SortOrder, IsEnabled) VALUES
                ('工作台', '/', 'Grid', '', 0, 1), ('任务管理', '/tasks', 'List', '', 10, 1),
                ('用户管理', '/users', 'User', 'system.users', 20, 1),
                ('部门管理', '/departments', 'OfficeBuilding', 'system.departments', 30, 1),
                ('角色权限', '/roles', 'Key', 'system.roles', 40, 1),
                ('菜单管理', '/menus', 'Menu', 'system.menus', 50, 1),
                ('字典管理', '/dictionaries', 'Collection', 'system.dictionaries', 60, 1);
            INSERT INTO RolePermissions (RoleId, PermissionId)
                SELECT r.Id, p.Id FROM Roles r CROSS JOIN Permissions p WHERE r.Code = 'superadmin';
            INSERT INTO RoleMenus (RoleId, MenuId)
                SELECT r.Id, m.Id FROM Roles r CROSS JOIN Menus m WHERE r.Code = 'superadmin';
            INSERT INTO UserRoles (UserId, RoleId)
                SELECT u.Id, r.Id FROM Users u CROSS JOIN Roles r WHERE r.Code = 'superadmin';
            """),
        (4, """
            CREATE TABLE LeaveApplications (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                UserId INTEGER NOT NULL REFERENCES Users(Id),
                StartAtUtc TEXT NOT NULL,
                EndAtUtc TEXT NOT NULL,
                Reason TEXT NOT NULL,
                Status TEXT NOT NULL DEFAULT 'Pending',
                ReviewNote TEXT NOT NULL DEFAULT '',
                ReviewedByUserId INTEGER NULL REFERENCES Users(Id),
                ReviewedAtUtc TEXT NULL,
                CreatedAtUtc TEXT NOT NULL,
                UpdatedAtUtc TEXT NOT NULL
            );
            CREATE INDEX IX_LeaveApplications_UserId_CreatedAtUtc ON LeaveApplications(UserId, CreatedAtUtc);
            CREATE INDEX IX_LeaveApplications_Status_StartAtUtc ON LeaveApplications(Status, StartAtUtc);
            INSERT INTO Permissions (Code, Name) VALUES ('leave.access', '请假申请'), ('leave.approve', '请假审批');
            INSERT INTO Menus (Name, Path, Icon, PermissionCode, SortOrder, IsEnabled)
                VALUES ('请假管理', '/leaves', 'Calendar', 'leave.access', 70, 1);
            INSERT INTO RolePermissions (RoleId, PermissionId)
                SELECT r.Id, p.Id FROM Roles r CROSS JOIN Permissions p
                WHERE r.Code = 'superadmin' AND p.Code IN ('leave.access', 'leave.approve');
            INSERT INTO RoleMenus (RoleId, MenuId)
                SELECT r.Id, m.Id FROM Roles r CROSS JOIN Menus m
                WHERE r.Code = 'superadmin' AND m.Path = '/leaves';
            """)
    ];

    public static void Apply(ISqlSugarClient db, ILogger logger)
    {
        db.Ado.BeginTran();
        try
        {
            db.Ado.ExecuteCommand("""
                CREATE TABLE IF NOT EXISTS SchemaMigrations (
                    Version INTEGER PRIMARY KEY,
                    AppliedAtUtc TEXT NOT NULL
                )
                """);
            var current = db.Ado.GetInt("SELECT COALESCE(MAX(Version), 0) FROM SchemaMigrations");
            if (current > Migrations[^1].Version)
                throw new InvalidOperationException("Database schema is newer than this application; refusing to start.");
            foreach (var migration in Migrations)
            {
                if (migration.Version <= current) continue;
                db.Ado.ExecuteCommand(migration.Sql);
                db.Ado.ExecuteCommand("INSERT INTO SchemaMigrations (Version, AppliedAtUtc) VALUES (@version, @applied)",
                    new { version = migration.Version, applied = DateTime.UtcNow.ToString("O") });
                logger.LogInformation("Applied database migration {Version}", migration.Version);
            }
            db.Ado.CommitTran();
        }
        catch
        {
            db.Ado.RollbackTran();
            throw;
        }
    }
}