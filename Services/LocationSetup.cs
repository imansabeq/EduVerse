using EduVerse.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace EduVerse.Api.Services;

/// <summary>Makes sure the AttendanceSessions table has the Location column (also in an older database).</summary>
public static class LocationSetup
{
    public static async Task EnsureAsync(AppDbContext db)
    {
        if (!db.Database.IsSqlite()) return;
        var has = await db.Database
            .SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM pragma_table_info('AttendanceSessions') WHERE name = 'Location'")
            .FirstAsync();
        if (has == 0)
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE AttendanceSessions ADD COLUMN Location TEXT NOT NULL DEFAULT ''");
    }

    /// <summary>Returns "ok" when the column exists and can be read.</summary>
    public static async Task<string> CheckAsync(AppDbContext db)
    {
        await EnsureAsync(db);
        var n = await db.AttendanceSessions.AsNoTracking().CountAsync(s => s.Location != null);
        return "ok, sessions readable with Location: " + n;
    }
}
