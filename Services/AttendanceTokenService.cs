using System.Security.Cryptography;
using System.Text;

namespace EduVerse.Api.Services;

/// <summary>
/// ROTATING QR TOKEN
/// -----------------
/// The instructor's screen shows a QR code that changes every 5 seconds. Why: if a student
/// sends a screenshot of the code to a friend who is not in the room, the code is already dead
/// by the time the friend uses it.
///
/// How the token is made (no token is stored anywhere, the server just recomputes it):
///   window = (current Unix time in seconds) / 5          (whole number, changes every 5 s)
///   token  = first 6 bytes (12 hex characters) of HMAC-SHA256( key = session secret,
///                                                             message = "{sessionId}:{window}" )
///
/// - The session secret is random, created with the session, and never leaves the server,
///   so nobody can predict a future token or invent one.
/// - The instructor's screen polls GET /api/attendance/sessions/{id}/token and redraws the QR.
/// - A student check-in is accepted only if the token matches the CURRENT window or the
///   PREVIOUS one. The previous window is allowed so a code scanned at second 4.9 is still
///   valid when the request arrives at second 5.1 (network delay). Anything older is rejected.
///   So a code is usable for at most about 10 seconds.
/// </summary>
public class AttendanceTokenService
{
    public const int WindowSeconds = 5;

    public static long WindowFor(DateTimeOffset now) => now.ToUnixTimeSeconds() / WindowSeconds;

    public string Compute(int sessionId, string secret, long window)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var mac = hmac.ComputeHash(Encoding.UTF8.GetBytes($"{sessionId}:{window}"));
        return Convert.ToHexString(mac, 0, 6);
    }

    /// <summary>The token for right now and the moment it stops being the current one.</summary>
    public (string Token, DateTime ExpiresAt) Current(int sessionId, string secret, DateTimeOffset now)
    {
        var window = WindowFor(now);
        var expires = DateTimeOffset.FromUnixTimeSeconds((window + 1) * WindowSeconds).UtcDateTime;
        return (Compute(sessionId, secret, window), expires);
    }

    /// <summary>True only for the current window's token or the one right before it.</summary>
    public bool Validate(int sessionId, string secret, string? submitted, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(submitted)) return false;
        var given = Encoding.UTF8.GetBytes(submitted.Trim().ToUpperInvariant());
        var window = WindowFor(now);

        var ok = false;
        for (long w = window - 1; w <= window; w++)
        {
            var expected = Encoding.UTF8.GetBytes(Compute(sessionId, secret, w));
            // Fixed-time comparison so response time does not leak how many characters matched.
            if (given.Length == expected.Length && CryptographicOperations.FixedTimeEquals(given, expected))
            {
                ok = true;
            }
        }
        return ok;
    }
}
