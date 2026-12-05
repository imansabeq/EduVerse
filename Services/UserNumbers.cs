using EduVerse.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace EduVerse.Api.Services;

/// <summary>
/// Sequential numbers that people actually see: student 1..N, instructor 1..N,
/// admin 1..N, in sign-up order. The database id keeps being the id (relations,
/// links and APIs do not change); this is only the number shown in the UI, so it
/// stays small and tidy even after demo data is added.
/// </summary>
public static class UserNumbers
{
    public static async Task<Dictionary<int, int>> MapAsync(AppDbContext db)
    {
        var rows = await db.Users.AsNoTracking().Select(u => new { u.Id, u.Role, u.Email }).ToListAsync();
        var map = new Dictionary<int, int>();
        foreach (var group in rows.GroupBy(r => r.Role))
        {
            // demo accounts named student01@, student02@ ... come first, in that order,
            // so the number matches the email. Everyone else follows in sign-up order.
            var ordered = group
                .Select(r => new { r.Id, Demo = DemoNo(r.Email) })
                .OrderBy(r => r.Demo.HasValue ? 0 : 1)
                .ThenBy(r => r.Demo ?? 0)
                .ThenBy(r => r.Id);
            var n = 0;
            foreach (var row in ordered) map[row.Id] = ++n;
        }
        return map;
    }

    private static int? DemoNo(string email)
    {
        var m = System.Text.RegularExpressions.Regex.Match(email ?? "", @"^(student|instructor)(\d+)@", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return m.Success ? int.Parse(m.Groups[2].Value) : (int?)null;
    }

    public static async Task<int> ForAsync(AppDbContext db, int userId)
    {
        var map = await MapAsync(db);
        return map.TryGetValue(userId, out var n) ? n : 0;
    }
}
