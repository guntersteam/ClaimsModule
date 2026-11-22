using System.Buffers.Binary;

namespace ClaimsModule.Domain.Common;

/// <summary>
/// Generates GUIDs that sort sequentially in SQL Server (COMB layout), so identities can be assigned in the
/// domain before persistence without fragmenting clustered indexes (§15.1).
/// SQL Server compares uniqueidentifier bytes 10–15 first, then 8–9, so the timestamp is written there.
/// </summary>
public static class SequentialGuid
{
    private static long _lastTicks = DateTime.UtcNow.Ticks;

    public static Guid NewGuid()
    {
        var ticks = NextTicks();

        Span<byte> guid = stackalloc byte[16];
        Guid.NewGuid().TryWriteBytes(guid);

        Span<byte> timestamp = stackalloc byte[8];
        BinaryPrimitives.WriteInt64BigEndian(timestamp, ticks);

        // Most significant 6 bytes of the timestamp -> bytes 10..15, least significant 2 bytes -> bytes 8..9.
        timestamp[..6].CopyTo(guid[10..]);
        timestamp[6..].CopyTo(guid[8..]);

        return new Guid(guid);
    }

    private static long NextTicks()
    {
        while (true)
        {
            var last = Interlocked.Read(ref _lastTicks);
            var candidate = Math.Max(DateTime.UtcNow.Ticks, last + 1);
            if (Interlocked.CompareExchange(ref _lastTicks, candidate, last) == last)
            {
                return candidate;
            }
        }
    }
}
