using System.Security.Cryptography;

namespace Crm.Domain.Common;

/// <summary>
/// Time-ordered GUIDs laid out for SQL Server.
///
/// SQL Server does NOT sort uniqueidentifier left-to-right: it compares bytes 10–15 first,
/// then 8–9, 6–7, 4–5 and 0–3. A plain random (or UUID v7) key therefore lands at random
/// positions in the clustered index → page splits and fragmentation on every insert.
///
/// Here bytes 10–15 hold the UTC timestamp (ms, big-endian) and bytes 8–9 a per-millisecond
/// counter, so new ids are always "greater" in SQL Server: inserts append at the end of the
/// index (like an IDENTITY) and ORDER BY Id equals creation order (used for keyset paging).
/// The remaining 8 bytes are cryptographically random → ids stay unguessable.
/// </summary>
public static class SequentialGuid
{
    private static readonly Lock Gate = new();
    private static long _lastMilliseconds;
    private static ushort _counter;

    public static Guid Create() => Create(DateTimeOffset.UtcNow);

    public static Guid Create(DateTimeOffset timestamp)
    {
        long ms;
        ushort counter;
        lock (Gate)
        {
            ms = timestamp.ToUnixTimeMilliseconds();
            if (ms <= _lastMilliseconds)
            {
                ms = _lastMilliseconds;           // clock went back or same ms → keep monotonic
                if (++_counter == 0) ms = ++_lastMilliseconds;
            }
            else
            {
                _lastMilliseconds = ms;
                _counter = (ushort)RandomNumberGenerator.GetInt32(0, 0x4000); // random start, room to grow
            }

            counter = _counter;
        }

        Span<byte> bytes = stackalloc byte[16];
        RandomNumberGenerator.Fill(bytes[..8]);

        bytes[8] = (byte)(counter >> 8);
        bytes[9] = (byte)counter;
        for (var i = 0; i < 6; i++)
        {
            bytes[15 - i] = (byte)(ms >> (8 * i));
        }

        return new Guid(bytes);
    }
}
