namespace Zipify.Core.Providers;

/// <summary>
/// Wraps an entry's data stream and an <see cref="IDisposable"/> it depends on (the open archive),
/// disposing both together. This lets <c>OpenEntryAsync</c> hand back a single stream the caller
/// can read and dispose without having to also track the archive's lifetime.
/// </summary>
internal sealed class OwningStream : Stream
{
    private readonly Stream _inner;
    private readonly IDisposable _owned;

    public OwningStream(Stream inner, IDisposable owned)
    {
        _inner = inner;
        _owned = owned;
    }

    public override bool CanRead => _inner.CanRead;
    public override bool CanSeek => _inner.CanSeek;
    public override bool CanWrite => false;
    public override long Length => _inner.Length;
    public override long Position { get => _inner.Position; set => _inner.Position = value; }

    public override int Read(byte[] buffer, int offset, int count) => _inner.Read(buffer, offset, count);
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
        _inner.ReadAsync(buffer, cancellationToken);
    public override int Read(Span<byte> buffer) => _inner.Read(buffer);

    public override long Seek(long offset, SeekOrigin origin) => _inner.Seek(offset, origin);
    public override void Flush() => _inner.Flush();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _inner.Dispose();
            _owned.Dispose();
        }
        base.Dispose(disposing);
    }
}
