using HrApp.Data;
using HrApp.Models;

namespace HrApp.Services;

/// <summary>Сервис записи и чтения журнала аудита действий пользователей.</summary>
public sealed class AuditService(AuditRepository repo)
{
    public void Log(int userId, string action, string entity, int? entityId = null) =>
        repo.Write(userId, action, entity, entityId);

    public List<AuditEntry> GetEntries(string? dateFrom = null, string? dateTo = null) =>
        repo.GetAll(dateFrom, dateTo);
}
