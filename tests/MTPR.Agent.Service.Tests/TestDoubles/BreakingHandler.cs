namespace MTPR.Agent.Service.Tests.TestDoubles;

/// <summary>
/// Breaks the first connection to the events of a session after its first piece, as a network that fails does.
/// </summary>
public sealed class BreakingHandler() : DelegatingHandler(new HttpClientHandler())
{
    public int Connections { get; private set; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var response = await base.SendAsync(request, cancellationToken);

        if (request.RequestUri!.AbsolutePath.EndsWith("/events", StringComparison.Ordinal) && ++Connections == 1)
        {
            response.Content = new StreamContent(new BreakingStream(await response.Content.ReadAsStreamAsync(cancellationToken)));
        }

        return response;
    }

    private sealed class BreakingStream(Stream inner) : Stream
    {
        private int reads;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            ++reads == 1 ? await inner.ReadAsync(buffer, cancellationToken) : throw new IOException("The connection broke.");

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
