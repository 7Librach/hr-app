using Microsoft.Data.Sqlite;

namespace HrApp.Data;

/// <summary>Подключение к SQLite, инициализация схемы БД (3НФ) и сид демо-данных.</summary>
public sealed class Db
{
    public string DbPath { get; }
    private readonly string _connectionString;

    public Db(string? dbPath = null)
    {
        DbPath = dbPath ?? Path.Combine(AppContext.BaseDirectory, "hr.db");
        var dir = Path.GetDirectoryName(DbPath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = DbPath,
            ForeignKeys = true,
            Mode = SqliteOpenMode.ReadWriteCreate
        }.ToString();
    }

    public SqliteConnection Open()
    {
        var conn = new SqliteConnection(_connectionString);
        conn.Open();
        return conn;
    }

    public void Initialize()
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = SchemaSql;
        cmd.ExecuteNonQuery();

        SeedData.EnsureSeeded(conn);
    }

    private const string SchemaSql = """
        CREATE TABLE IF NOT EXISTS roles (
            id   INTEGER PRIMARY KEY AUTOINCREMENT,
            name TEXT    NOT NULL UNIQUE
        );

        CREATE TABLE IF NOT EXISTS departments (
            id        INTEGER PRIMARY KEY AUTOINCREMENT,
            name      TEXT    NOT NULL UNIQUE,
            parent_id INTEGER NULL REFERENCES departments(id) ON DELETE RESTRICT
        );

        CREATE TABLE IF NOT EXISTS positions (
            id         INTEGER PRIMARY KEY AUTOINCREMENT,
            name       TEXT    NOT NULL UNIQUE,
            category   TEXT    NOT NULL,
            salary_min REAL    NOT NULL CHECK (salary_min >= 0),
            salary_max REAL    NOT NULL CHECK (salary_max >= salary_min)
        );

        CREATE TABLE IF NOT EXISTS employees (
            id            INTEGER PRIMARY KEY AUTOINCREMENT,
            last_name     TEXT    NOT NULL,
            first_name    TEXT    NOT NULL,
            middle_name   TEXT    NOT NULL DEFAULT '',
            birth_date    TEXT    NOT NULL,
            passport      TEXT    NOT NULL,
            inn           TEXT    NOT NULL,
            snils         TEXT    NOT NULL,
            address       TEXT    NOT NULL DEFAULT '',
            phone         TEXT    NOT NULL DEFAULT '',
            email         TEXT    NOT NULL DEFAULT '',
            hire_date     TEXT    NOT NULL,
            fire_date     TEXT    NULL,
            department_id INTEGER NOT NULL REFERENCES departments(id) ON DELETE RESTRICT,
            position_id   INTEGER NOT NULL REFERENCES positions(id) ON DELETE RESTRICT,
            status        TEXT    NOT NULL DEFAULT 'Работает'
        );

        CREATE TABLE IF NOT EXISTS users (
            id            INTEGER PRIMARY KEY AUTOINCREMENT,
            login         TEXT    NOT NULL UNIQUE,
            password_hash TEXT    NOT NULL,
            salt          TEXT    NOT NULL,
            iterations    INTEGER NOT NULL,
            role_id       INTEGER NOT NULL REFERENCES roles(id) ON DELETE RESTRICT,
            employee_id   INTEGER NULL     REFERENCES employees(id) ON DELETE SET NULL,
            is_active     INTEGER NOT NULL DEFAULT 1
        );

        CREATE TABLE IF NOT EXISTS staffing (
            id             INTEGER PRIMARY KEY AUTOINCREMENT,
            department_id  INTEGER NOT NULL REFERENCES departments(id) ON DELETE RESTRICT,
            position_id    INTEGER NOT NULL REFERENCES positions(id) ON DELETE RESTRICT,
            units          REAL    NOT NULL CHECK (units > 0),
            salary         REAL    NOT NULL CHECK (salary >= 0),
            effective_from TEXT    NOT NULL,
            UNIQUE (department_id, position_id)
        );

        CREATE TABLE IF NOT EXISTS orders (
            id            INTEGER PRIMARY KEY AUTOINCREMENT,
            order_type    TEXT    NOT NULL CHECK (order_type IN ('hire', 'transfer', 'fire', 'vacation')),
            number        TEXT    NOT NULL UNIQUE,
            order_date    TEXT    NOT NULL,
            employee_id   INTEGER NOT NULL REFERENCES employees(id) ON DELETE RESTRICT,
            reason        TEXT    NOT NULL DEFAULT '',
            base_document TEXT    NOT NULL DEFAULT '',
            created_by    INTEGER NOT NULL REFERENCES users(id) ON DELETE RESTRICT
        );

        CREATE TABLE IF NOT EXISTS vacations (
            id          INTEGER PRIMARY KEY AUTOINCREMENT,
            employee_id INTEGER NOT NULL REFERENCES employees(id) ON DELETE RESTRICT,
            date_from   TEXT    NOT NULL,
            date_to     TEXT    NOT NULL,
            days        INTEGER NOT NULL CHECK (days > 0),
            kind        TEXT    NOT NULL,
            order_id    INTEGER NULL REFERENCES orders(id) ON DELETE SET NULL
        );

        CREATE TABLE IF NOT EXISTS timesheet (
            id          INTEGER PRIMARY KEY AUTOINCREMENT,
            employee_id INTEGER NOT NULL REFERENCES employees(id) ON DELETE RESTRICT,
            work_date   TEXT    NOT NULL,
            hours       REAL    NOT NULL CHECK (hours >= 0 AND hours <= 24),
            code        TEXT    NOT NULL,
            UNIQUE (employee_id, work_date)
        );

        CREATE TABLE IF NOT EXISTS audit_log (
            id        INTEGER PRIMARY KEY AUTOINCREMENT,
            user_id   INTEGER NOT NULL REFERENCES users(id) ON DELETE RESTRICT,
            action    TEXT    NOT NULL,
            entity    TEXT    NOT NULL,
            entity_id INTEGER NULL,
            ts        TEXT    NOT NULL
        );

        CREATE INDEX IF NOT EXISTS idx_departments_parent   ON departments(parent_id);
        CREATE INDEX IF NOT EXISTS idx_users_role           ON users(role_id);
        CREATE INDEX IF NOT EXISTS idx_users_employee       ON users(employee_id);
        CREATE INDEX IF NOT EXISTS idx_employees_dept       ON employees(department_id);
        CREATE INDEX IF NOT EXISTS idx_employees_pos        ON employees(position_id);
        CREATE INDEX IF NOT EXISTS idx_staffing_dept        ON staffing(department_id);
        CREATE INDEX IF NOT EXISTS idx_staffing_pos         ON staffing(position_id);
        CREATE INDEX IF NOT EXISTS idx_orders_employee      ON orders(employee_id);
        CREATE INDEX IF NOT EXISTS idx_orders_created_by    ON orders(created_by);
        CREATE INDEX IF NOT EXISTS idx_vacations_employee   ON vacations(employee_id);
        CREATE INDEX IF NOT EXISTS idx_vacations_order      ON vacations(order_id);
        CREATE INDEX IF NOT EXISTS idx_timesheet_employee   ON timesheet(employee_id);
        CREATE INDEX IF NOT EXISTS idx_audit_user           ON audit_log(user_id);
        """;
}
