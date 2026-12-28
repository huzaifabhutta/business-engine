using System.Buffers.Binary;
using Engine.Runtime;

namespace Engine.Storage;

/// <summary>
/// Creates version 7 IDs. They start with the time, so a database can add them quickly. After the time comes a count, so that
/// IDs of the same millisecond, or after the clock was set back, still sort in the order in which they were made.
/// </summary>
/// <param name="time">The clock.</param>
public sealed class SystemIdSource(TimeProvider time) : IIdSource
{
    private const int MostInOneMillisecond = 0x0FFF;
    private readonly Lock _turn = new();
    private long _last;
    private int _count;

    /// <inheritdoc/>
    public Guid Create()
    {
        var (millisecond, count) = Next();
        Span<byte> bytes = stackalloc byte[16];
        Guid.CreateVersion7(DateTimeOffset.FromUnixTimeMilliseconds(millisecond)).TryWriteBytes(bytes, bigEndian: true, out _);
        BinaryPrimitives.WriteUInt16BigEndian(bytes[6..], (ushort)(0x7000 | count));
        return new Guid(bytes, bigEndian: true);
    }

    private (long Millisecond, int Count) Next()
    {
        lock (_turn)
        {
            var now = time.GetUtcNow().ToUnixTimeMilliseconds();
            if (now > _last) (_last, _count) = (now, 0);
            else if (_count < MostInOneMillisecond) _count++;
            else (_last, _count) = (_last + 1, 0);
            return (_last, _count);
        }
    }
}
