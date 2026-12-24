using Microsoft.AspNetCore.Mvc;
using SqlSugar;
using StackExchange.Redis;

namespace Felix.Api.Controllers;

[ApiController]
[Route("health")]
public sealed class HealthController(ISqlSugarClient db, IConfiguration configuration, ILogger<HealthController> logger) : ControllerBase
{
    [HttpGet("live")]
    public IActionResult Live() => Ok(new { status = "healthy" });

    [HttpGet("ready")]
    public async Task<IActionResult> Ready()
    {
        var database = "healthy";
        try { _ = db.Queryable<Administrator>().Any(); }
        catch (Exception ex) { logger.LogError(ex, "SQLite health check failed"); database = "unhealthy"; }

        var redis = "not_configured";
        var connectionString = configuration["Redis:ConnectionString"];
        if (!string.IsNullOrWhiteSpace(connectionString))
        {
            redis = "unavailable";
            try
            {
                var options = ConfigurationOptions.Parse(connectionString);
                options.AbortOnConnectFail = false;
                options.ConnectTimeout = 1000;
                options.SyncTimeout = 1000;
                options.AsyncTimeout = 1000;
                options.ConnectRetry = 0;
                using var connection = await ConnectionMultiplexer.ConnectAsync(options);
                if (connection.IsConnected)
                {
                    await connection.GetDatabase().PingAsync();
                    redis = "healthy";
                }
            }
            catch (Exception ex) { logger.LogWarning("Redis health check failed: {ErrorType}", ex.GetType().Name); }
        }
        var status = database == "unhealthy" ? "unhealthy" : redis == "unavailable" ? "degraded" : "healthy";
        return StatusCode(database == "healthy" ? StatusCodes.Status200OK : StatusCodes.Status503ServiceUnavailable,
            new { status, checks = new { sqlite = database, redis } });
    }
}