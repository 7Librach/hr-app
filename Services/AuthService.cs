using HrApp.Data;
using HrApp.Models;

namespace HrApp.Services;

/// <summary>Сервис аутентификации и проверки прав доступа по ролям.</summary>
public sealed class AuthService(UserRepository users, AuditService audit)
{
    public AppUser? CurrentUser { get; private set; }

    public bool IsAdmin => CurrentUser?.RoleName == RoleNames.Admin;
    public bool CanEditHr => CurrentUser?.RoleName is RoleNames.Admin or RoleNames.HrInspector;

    public (bool Success, string Error) Login(string login, string password)
    {
        if (string.IsNullOrWhiteSpace(login) || string.IsNullOrEmpty(password))
            return (false, "Введите логин и пароль.");

        var user = users.GetByLogin(login);
        if (user is null)
            return (false, "Неверный логин или пароль.");
        if (!user.IsActive)
            return (false, "Учётная запись заблокирована.");
        if (!PasswordHasher.Verify(password, user.PasswordHash, user.Salt, user.Iterations))
            return (false, "Неверный логин или пароль.");

        CurrentUser = user;
        audit.Log(user.Id, "LOGIN", "users", user.Id);
        return (true, "");
    }

    public void SetSessionUser(AppUser user) => CurrentUser = user;
}

/// <summary>Контейнер зависимостей приложения (единая точка доступа к БД, репозиториям и сервисам).</summary>
public sealed class AppContextServices
{
    public Db Db { get; }
    public DepartmentRepository Departments { get; }
    public PositionRepository Positions { get; }
    public EmployeeRepository Employees { get; }
    public StaffingRepository Staffing { get; }
    public OrderRepository Orders { get; }
    public VacationRepository Vacations { get; }
    public TimesheetRepository Timesheets { get; }
    public UserRepository Users { get; }
    public AuditRepository Audits { get; }
    public AuditService Audit { get; }
    public AuthService Auth { get; }
    public ReportService Reports { get; }

    public AppContextServices(string? dbPath = null)
    {
        Db = new Db(dbPath);
        Db.Initialize();

        Departments = new DepartmentRepository(Db);
        Positions = new PositionRepository(Db);
        Employees = new EmployeeRepository(Db);
        Staffing = new StaffingRepository(Db);
        Orders = new OrderRepository(Db);
        Vacations = new VacationRepository(Db);
        Timesheets = new TimesheetRepository(Db);
        Users = new UserRepository(Db);
        Audits = new AuditRepository(Db);

        Audit = new AuditService(Audits);
        Auth = new AuthService(Users, Audit);
        Reports = new ReportService(Employees, Staffing, Vacations, Timesheets, Orders);
    }
}
