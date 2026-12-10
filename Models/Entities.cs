namespace HrApp.Models;

/// <summary>Роли пользователей системы и константы статусов.</summary>
public static class RoleNames
{
    public const string Admin = "Администратор";
    public const string HrInspector = "Инспектор ОК";
    public const string Manager = "Руководитель";
}

/// <summary>Подразделение (отдел) с поддержкой иерархии.</summary>
public sealed class Department
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int? ParentId { get; set; }
    public string? ParentName { get; set; }
    public override string ToString() => Name;
}

/// <summary>Должность из справочника должностей.</summary>
public sealed class Position
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public decimal SalaryMin { get; set; }
    public decimal SalaryMax { get; set; }
    public override string ToString() => Name;
}

/// <summary>Карточка сотрудника предприятия.</summary>
public sealed class Employee
{
    public int Id { get; set; }
    public string LastName { get; set; } = "";
    public string FirstName { get; set; } = "";
    public string MiddleName { get; set; } = "";
    public string BirthDate { get; set; } = "";
    public string Passport { get; set; } = "";
    public string Inn { get; set; } = "";
    public string Snils { get; set; } = "";
    public string Address { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Email { get; set; } = "";
    public string HireDate { get; set; } = "";
    public string? FireDate { get; set; }
    public int DepartmentId { get; set; }
    public int PositionId { get; set; }
    public string Status { get; set; } = "Работает";

    public string DepartmentName { get; set; } = "";
    public string PositionName { get; set; } = "";

    public string FullName => string.IsNullOrWhiteSpace(MiddleName)
        ? $"{LastName} {FirstName}"
        : $"{LastName} {FirstName} {MiddleName}";

    public override string ToString() => FullName;
}

/// <summary>Позиция штатного расписания.</summary>
public sealed class StaffUnit
{
    public int Id { get; set; }
    public int DepartmentId { get; set; }
    public int PositionId { get; set; }
    public decimal Units { get; set; }
    public decimal Salary { get; set; }
    public string EffectiveFrom { get; set; } = "";

    public string DepartmentName { get; set; } = "";
    public string PositionName { get; set; } = "";
    public int Occupied { get; set; }
    public decimal Vacant => Math.Max(0, Units - Occupied);
}

/// <summary>Кадровый приказ (приём, перевод, увольнение, отпуск).</summary>
public sealed class HrOrder
{
    public int Id { get; set; }
    public string OrderType { get; set; } = "hire";
    public string Number { get; set; } = "";
    public string OrderDate { get; set; } = "";
    public int EmployeeId { get; set; }
    public string Reason { get; set; } = "";
    public string BaseDocument { get; set; } = "";
    public int CreatedBy { get; set; }

    public string EmployeeName { get; set; } = "";
    public string CreatedByLogin { get; set; } = "";

    public string TypeRu => OrderType switch
    {
        "hire" => "Приём",
        "transfer" => "Перевод",
        "fire" => "Увольнение",
        "vacation" => "Отпуск",
        _ => OrderType
    };
}

/// <summary>Запись графика отпусков сотрудника.</summary>
public sealed class Vacation
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public string DateFrom { get; set; } = "";
    public string DateTo { get; set; } = "";
    public int Days { get; set; }
    public string Kind { get; set; } = "Ежегодный основной";
    public int? OrderId { get; set; }

    public string EmployeeName { get; set; } = "";
    public string DepartmentName { get; set; } = "";
    public string? OrderNumber { get; set; }
}

/// <summary>Строка табеля учёта рабочего времени за один день.</summary>
public sealed class TimesheetRow
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public string WorkDate { get; set; } = "";
    public decimal Hours { get; set; }
    public string Code { get; set; } = "Я";
}

/// <summary>Учётная запись пользователя системы.</summary>
public sealed class AppUser
{
    public int Id { get; set; }
    public string Login { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string Salt { get; set; } = "";
    public int Iterations { get; set; }
    public int RoleId { get; set; }
    public int? EmployeeId { get; set; }
    public bool IsActive { get; set; } = true;

    public string RoleName { get; set; } = "";
    public string? EmployeeName { get; set; }
}

/// <summary>Запись журнала аудита действий пользователей.</summary>
public sealed class AuditEntry
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string UserLogin { get; set; } = "";
    public string Action { get; set; } = "";
    public string Entity { get; set; } = "";
    public int? EntityId { get; set; }
    public string Ts { get; set; } = "";
}
