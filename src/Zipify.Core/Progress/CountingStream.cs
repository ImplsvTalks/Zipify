namespace Zipify.Core.Progress;

/// <summary>
/// A pass-through stream that counts bytes read/written and invokes a callback, so byte-level
/// progress can be reported while copying entry data without buffering the whole payload.
/// </summary>
public sealed class CountingStream : Stream
{
    private readonly Stream _inner;
    private readonly Action<long> _onBytes; // called with the cumulative byte count
    private readonly bool _leaveOpen;
    private long _total;

    public CountingStream(Stream inner, Action<long> onBytes, bool leaveOpen = false)
    {
        _inner = inner;
        _onBytes = onBytes;
        _leaveOpen = leaveOpen;
    }

    public long TotalBytes => _total;

    public override int Read(byte[] buffer, int offset, int count)
    {
        var n = _inner.Read(buffer, offset, count);
        if (n > 0) { _total += n; _onBytes(_total); }
        return n;
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        var n = await _inner.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
        if (n > 0) { _total += n; _onBytes(_total); }
        return n;
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        _inner.Write(buffer, offset, count);
        _total += count;
        _onBytes(_total);
    }

    public override bool CanRead => _inner.CanRead;
    public override bool CanSeek => _inner.CanSeek;
    public override bool CanWrite => _inner.CanWrite;
    public override long Length => _inner.Length;
    public override long Position { get => _inner.Position; set => _inner.Position = value; }
    public override void Flush() => _inner.Flush();
    public override long Seek(long offset, SeekOrigin origin) => _inner.Seek(offset, origin);
    public override void SetLength(long value) => _inner.SetLength(value);

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_leaveOpen) _inner.Dispose();
        base.Dispose(disposing);
    }
}
