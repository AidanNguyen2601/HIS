using Microsoft.Extensions.Diagnostics.HealthChecks;
using HIS.Web.Data;

namespace HIS.Web.Infrastructure;

/// <summary>Ứng dụng khỏe khi còn kết nối được CSDL</summary>
public class DatabaseHealthCheck : IHealthCheck
{
    private readonly HisDbContext _db;
    public DatabaseHealthCheck(HisDbContext db) => _db = db;

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default) =>
        await _db.Database.CanConnectAsync(ct) ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy();
}
