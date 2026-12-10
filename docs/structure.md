# Структура приложения АИС «Отдел кадров» (`HrApp`)

Платформа: `.NET 10` (`net10.0-windows`), Windows Forms (весь интерфейс построен кодом, без `*.Designer.cs`), СУБД `SQLite` (`Microsoft.Data.Sqlite` 11.0.0, `Foreign Keys=True`).

---

## 1. Схема базы данных SQLite (10 таблиц, 3НФ)

Файл БД по умолчанию: `hr.db` рядом с исполняемым файлом. Даты хранятся в формате ISO `yyyy-MM-dd`, метки времени аудита — `yyyy-MM-dd HH:mm:ss`.

| № | Таблица | Колонки | Ключи, ограничения и индексы |
|---|---|---|---|
| 1 | `roles` | `id`, `name` | PK(`id`), UNIQUE(`name`) |
| 2 | `departments` | `id`, `name`, `parent_id` | PK(`id`), UNIQUE(`name`), FK(`parent_id` -> `departments.id` ON DELETE RESTRICT), `idx_departments_parent` |
| 3 | `positions` | `id`, `name`, `category`, `salary_min`, `salary_max` | PK(`id`), UNIQUE(`name`), CHECK(`salary_min >= 0`), CHECK(`salary_max >= salary_min`) |
| 4 | `employees` | `id`, `last_name`, `first_name`, `middle_name`, `birth_date`, `passport`, `inn`, `snils`, `address`, `phone`, `email`, `hire_date`, `fire_date`, `department_id`, `position_id`, `status` | PK(`id`), FK(`department_id` -> `departments.id` RESTRICT), FK(`position_id` -> `positions.id` RESTRICT), `idx_employees_dept`, `idx_employees_pos` |
| 5 | `users` | `id`, `login`, `password_hash`, `salt`, `iterations`, `role_id`, `employee_id`, `is_active` | PK(`id`), UNIQUE(`login`), FK(`role_id` -> `roles.id` RESTRICT), FK(`employee_id` -> `employees.id` SET NULL), `idx_users_role`, `idx_users_employee` |
| 6 | `staffing` | `id`, `department_id`, `position_id`, `units`, `salary`, `effective_from` | PK(`id`), UNIQUE(`department_id`, `position_id`), CHECK(`units > 0`), CHECK(`salary >= 0`), FK(`department_id` RESTRICT), FK(`position_id` RESTRICT), `idx_staffing_dept`, `idx_staffing_pos` |
| 7 | `orders` | `id`, `order_type`, `number`, `order_date`, `employee_id`, `reason`, `base_document`, `created_by` | PK(`id`), UNIQUE(`number`), CHECK(`order_type IN ('hire','transfer','fire','vacation')`), FK(`employee_id` -> `employees.id` RESTRICT), FK(`created_by` -> `users.id` RESTRICT), `idx_orders_employee`, `idx_orders_created_by` |
| 8 | `vacations` | `id`, `employee_id`, `date_from`, `date_to`, `days`, `kind`, `order_id` | PK(`id`), CHECK(`days > 0`), FK(`employee_id` -> `employees.id` RESTRICT), FK(`order_id` -> `orders.id` SET NULL), `idx_vacations_employee`, `idx_vacations_order` |
| 9 | `timesheet` | `id`, `employee_id`, `work_date`, `hours`, `code` | PK(`id`), UNIQUE(`employee_id`, `work_date`), CHECK(`hours >= 0 AND hours <= 24`), FK(`employee_id` -> `employees.id` RESTRICT), `idx_timesheet_employee` |
| 10 | `audit_log` | `id`, `user_id`, `action`, `entity`, `entity_id`, `ts` | PK(`id`), FK(`user_id` -> `users.id` RESTRICT), `idx_audit_user` |

Демо-сид (`SeedData.EnsureSeeded`): 3 роли, 6 отделов (2 уровня), 12 должностей, 26 сотрудников (25 работающих, 1 уволенный), 3 пользователя (`admin`, `kadr`, `boss`), 15 позиций штатного расписания, 6 приказов, 7 отпусков, табель за текущий месяц, 2 начальные записи аудита.

---

## 2. Слои и классы

### `Models/Entities.cs`
- `RoleNames` — константы имён ролей (`Admin`, `HrInspector`, `Manager`).
- `Department` — подразделение с поддержкой родительского `ParentId`.
- `Position` — должность со справочной вилкой окладов (`SalaryMin`, `SalaryMax`).
- `Employee` — карточка сотрудника, вычисляемое свойство `FullName`.
- `StaffUnit` — строка штатного расписания, расчёт `Vacant = Math.Max(0, Units - Occupied)`.
- `HrOrder` — кадровый приказ (`hire`/`transfer`/`fire`/`vacation`), свойство `TypeRu`.
- `Vacation` — запись графика отпусков со ссылкой на приказ `OrderId`.
- `TimesheetRow` — ячейка табеля за день (`Hours`, `Code`).
- `AppUser` — учётная запись пользователя (хеш PBKDF2, соль, число итераций, роль, флаг активности).
- `AuditEntry` — запись журнала аудита действий пользователей.

### `Data/`
- `Db` (`Data/Db.cs`) — подключение к SQLite (`Foreign Keys=True`), создание схемы и вызов сида.
- `SeedData` (`Data/SeedData.cs`) — первичное заполнение БД демонстрационными данными в одной транзакции.
- `DepartmentRepository` (`Data/OrgRepositories.cs`) — CRUD подразделений, защита от самоссылки.
- `PositionRepository` (`Data/OrgRepositories.cs`) — CRUD должностей.
- `EmployeeRepository` (`Data/EmployeeRepository.cs`) — поиск/фильтрация сотрудников (кириллический поиск без учёта регистра), чтение по ID, добавление и обновление.
- `StaffingRepository` (`Data/EmployeeRepository.cs`) — CRUD штатного расписания с подзапросом занятых ставок.
- `OrderRepository` (`Data/HrActionRepositories.cs`) — транзакционное оформление приказов (приём, перевод, увольнение, отпуск) с нумерацией `NNN-к/YYYY` и записью в `audit_log`.
- `VacationRepository` (`Data/HrActionRepositories.cs`) — учёт отпусков, проверка пересечений и годовой нормы 28 дней (ст. 114 ТК РФ).
- `TimesheetRepository` (`Data/HrActionRepositories.cs`) — загрузка табеля за месяц и пакетное `UPSERT`-сохранение в транзакции.
- `UserRepository` (`Data/UserAuditRepositories.cs`) — чтение ролей и пользователей, создание, смена роли/статуса и обновление хеша пароля.
- `AuditRepository` (`Data/UserAuditRepositories.cs`) — запись событий аудита и выборка с фильтром по периоду дат.

### `Services/`
- `PasswordHasher` (`Services/PasswordHasher.cs`) — генерация 16-байтной соли (`RandomNumberGenerator`), PBKDF2-HMAC-SHA256 (100 000 итераций, 32 байта), сравнение `CryptographicOperations.FixedTimeEquals`.
- `AuditService` (`Services/AuditService.cs`) — фасад записи и чтения журнала аудита.
- `AuthService` (`Services/AuthService.cs`) — проверка учётных данных, хранение `CurrentUser`, флаги прав `IsAdmin`, `CanEditHr`.
- `AppContextServices` (`Services/AuthService.cs`) — контейнер зависимостей приложения.
- `ReportData`, `ReportService` (`Services/ReportService.cs`) — формирование 5 кадровых отчётов и экспорт в HTML и CSV (UTF-8 с BOM).

### `Forms/` и точка входа
- `UiStyle` (`Forms/UiStyle.cs`) — единые шрифты, палитра, фабрики `DataGridView`, кнопок и верхних панелей.
- `Program` (`Program.cs`) — запуск GUI (`FormLogin` -> `FormMain`), режим `--selftest`, режим `--screenshots <папка>`.

---

## 3. Сигнатуры публичных методов репозиториев и сервисов

### Репозитории (`HrApp.Data`)
- `Db`: `SqliteConnection Open()`, `void Initialize()`
- `DepartmentRepository`: `List<Department> GetAll()`, `int Add(Department dept)`, `void Update(Department dept)`, `void Delete(int id)`
- `PositionRepository`: `List<Position> GetAll()`, `int Add(Position pos)`, `void Update(Position pos)`, `void Delete(int id)`
- `EmployeeRepository`: `List<Employee> GetAll(string? search = null, int? departmentId = null, string? status = null)`, `Employee? GetById(int id)`, `int Add(Employee e, SqliteConnection? externalConn = null, SqliteTransaction? tx = null)`, `void Update(Employee e)`
- `StaffingRepository`: `List<StaffUnit> GetAll()`, `int Add(StaffUnit u)`, `void Update(StaffUnit u)`, `void Delete(int id)`
- `OrderRepository`: `List<HrOrder> GetAll(string? orderType = null, string? dateFrom = null, string? dateTo = null)`, `string GenerateNextNumber(SqliteConnection conn, SqliteTransaction tx, string orderDate)`, `int CreateHireOrder(Employee? newEmployee, int? existingEmployeeId, int deptId, int posId, string orderDate, string reason, string baseDoc, int userId)`, `int CreateTransferOrder(int employeeId, int newDeptId, int newPosId, string orderDate, string reason, string baseDoc, int userId)`, `int CreateFireOrder(int employeeId, string orderDate, string reason, string baseDoc, int userId)`, `int CreateVacationOrder(int employeeId, string orderDate, string reason, string baseDoc, int userId, int? vacationId = null)`
- `VacationRepository`: `List<Vacation> GetAll(int? year = null)`, `int GetUsedDays(int employeeId, int year, int? excludeId = null)`, `bool HasOverlap(int employeeId, string dateFrom, string dateTo, int? excludeId = null)`, `int Add(Vacation v)`, `void Delete(int id)`
- `TimesheetRepository`: `List<TimesheetRow> GetMonth(int year, int month)`, `void SaveBatch(IEnumerable<TimesheetRow> rows)`
- `UserRepository`: `List<(int Id, string Name)> GetRoles()`, `List<AppUser> GetAll()`, `AppUser? GetByLogin(string login)`, `int Add(AppUser user)`, `void UpdateRoleAndStatus(int userId, int roleId, bool isActive)`, `void UpdatePassword(int userId, string hash, string salt, int iterations)`
- `AuditRepository`: `void Write(int userId, string action, string entity, int? entityId = null)`, `List<AuditEntry> GetAll(string? dateFrom = null, string? dateTo = null)`

### Сервисы (`HrApp.Services`)
- `PasswordHasher`: `(string HashBase64, string SaltBase64, int Iterations) HashPassword(string password)`, `bool Verify(string password, string hashBase64, string saltBase64, int iterations)`
- `AuditService`: `void Log(int userId, string action, string entity, int? entityId = null)`, `List<AuditEntry> GetEntries(string? dateFrom = null, string? dateTo = null)`
- `AuthService`: `(bool Success, string Error) Login(string login, string password)`, `void SetSessionUser(AppUser user)`, свойства `CurrentUser`, `IsAdmin`, `CanEditHr`
- `ReportService`: `ReportData BuildEmployeesReport()`, `ReportData BuildStaffingReport()`, `ReportData BuildVacationsReport(int year)`, `ReportData BuildTimesheetReport(int year, int month)`, `ReportData BuildMovementReport(string dateFrom, string dateTo)`, `string ExportHtml(ReportData data, string filePath)`, `string ExportCsv(ReportData data, string filePath)`

---

## 4. Формы, элементы управления и события (13 форм)

| Форма | Основные элементы управления | Ключевые события и действия |
|---|---|---|
| `FormLogin` | `TextBox` логин/пароль, `Label` ошибки, `Button` «Войти» / «Выход» | `Click` -> `AuthService.Login`, счётчик 3 попыток |
| `FormMain` | `MenuStrip`, боковая навигация `FlowLayoutPanel`, область контента `Panel`, `StatusStrip`, KPI-карточки, таблица приказов | `Click` пунктов меню/кнопок -> `ShowDashboard()` / `OpenSection(...)` |
| `FormEmployees` | `DataGridView`, поиск `TextBox`, фильтры `ComboBox` (отдел, статус), кнопки «Добавить», «Изменить», «Уволить» | `TextChanged`, `SelectedIndexChanged`, `CellDoubleClick`, `Click` (диалог `FormEmployeeEdit`, приказ об увольнении) |
| `FormEmployeeEdit` | `TableLayoutPanel`, поля ФИО, `DateTimePicker` (рождение, приём), паспорт/ИНН/СНИЛС/контакты, `ComboBox` (отдел, должность, статус) | `Load` -> `FillFields()`, `Click` «Сохранить» -> `ValidateInput()` (возраст >= 16, ИНН 12 цифр, СНИЛС) |
| `FormDepartments` | `SplitContainer`, `TreeView` отделов, поля наименования и родителя, кнопки CRUD | `AfterSelect` -> заполнение формы, `Click` «Добавить»/«Сохранить»/«Удалить» |
| `FormPositions` | `DataGridView`, поля наименования, категории `ComboBox`, `NumericUpDown` окладов, кнопки CRUD | `SelectionChanged`, `Click` «Добавить»/«Сохранить»/«Удалить» |
| `FormStaffing` | `DataGridView`, выбор отдела/должности, `NumericUpDown` ставок и оклада, `DateTimePicker`, строка итогов ФОТ | `SelectionChanged`, `Click` CRUD, пересчёт ставок и ФОТ |
| `FormOrders` | `DataGridView`, фильтр по типу, `GroupBox` оформления (`ComboBox` типа/сотрудника/отдела/должности, `CheckBox` новый сотрудник, `DateTimePicker`, причина/документ) | `SelectedIndexChanged`, `CheckedChanged`, `Click` «Оформить приказ» (транзакция + аудит) |
| `FormVacations` | `DataGridView`, год `NumericUpDown`, `Label` остатка 28 дн., выбор сотрудника/дат/вида, кнопки «Добавить»/«Приказ»/«Удалить» | `ValueChanged`, `SelectedIndexChanged` -> `UpdateBalance()`, `Click` (проверка пересечений и 28 дн.) |
| `FormTimesheet` | Сетка `DataGridView` (сотрудники × дни 1..31 + Явок/Часы), месяц/год, кнопки «Заполнить»/«Сохранить», строка нормы | `SelectedIndexChanged`, `ValueChanged`, `CellEndEdit` -> `RecalcRow`, `Click` пакетного сохранения |
| `FormReports` | Выбор отчёта `ComboBox`, параметры (год, месяц, период), `DataGridView`, кнопки «Сформировать», «Экспорт HTML», «Экспорт CSV», «Печать» | `SelectedIndexChanged`, `Click` (экспорт через `SaveFileDialog`, предпросмотр `PrintPreviewDialog` + `PrintDocument.PrintPage`) |
| `FormUsers` | `DataGridView`, поля логин/пароль/роль/активность, кнопки «Добавить», «Сохр. роль/статус», «Сменить пароль» | `SelectionChanged`, `Click` (хеширование PBKDF2, запрет самоблокировки) |
| `FormAudit` | `DataGridView`, `DateTimePicker` «с» / «по», кнопки «Показать» / «Все записи» | `Click` -> загрузка записей аудита за период |

---

## 5. Матрица прав доступа (роль × функция)

| Раздел / функция | Администратор (`admin`) | Инспектор ОК (`kadr`) | Руководитель (`boss`) |
|---|:---:|:---:|:---:|
| Сводка (`FormMain`) | Просмотр | Просмотр | Просмотр |
| Сотрудники (`FormEmployees`, `FormEmployeeEdit`) | Просмотр + CRUD + увольнение | Просмотр + CRUD + увольнение | Только просмотр |
| Подразделения (`FormDepartments`) | Просмотр + CRUD | Просмотр + CRUD | Только просмотр |
| Должности (`FormPositions`) | Просмотр + CRUD | Просмотр + CRUD | Только просмотр |
| Штатное расписание (`FormStaffing`) | Просмотр + CRUD | Просмотр + CRUD | Только просмотр |
| Кадровые приказы (`FormOrders`) | Просмотр + оформление | Просмотр + оформление | Только просмотр |
| График отпусков (`FormVacations`) | Просмотр + CRUD + приказ | Просмотр + CRUD + приказ | Только просмотр |
| Табель рабочего времени (`FormTimesheet`) | Просмотр + редактирование | Просмотр + редактирование | Только просмотр |
| Кадровые отчёты и экспорт HTML/CSV/печать (`FormReports`) | Полный доступ | Полный доступ | Полный доступ |
| Пользователи и роли (`FormUsers`) | Полный доступ | Скрыто | Скрыто |
| Журнал аудита (`FormAudit`) | Просмотр + фильтр | Скрыто | Скрыто |
