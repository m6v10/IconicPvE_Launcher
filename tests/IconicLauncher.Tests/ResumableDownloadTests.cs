using System.Net;
using System.Net.Http.Headers;
using IconicLauncher.Core.Utils;

namespace IconicLauncher.Tests;

public class ResumableDownloadTests
{
    private sealed class CuttingStream : Stream
    {
        private readonly byte[] _data;
        private readonly int _start;
        private readonly int _cutAfter;
        private int _served;

        public CuttingStream(byte[] data, int start, int cutAfter)
        {
            _data = data;
            _start = start;
            _cutAfter = cutAfter;
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            var left = _data.Length - _start - _served;
            if (left <= 0) return 0;
            if (_served >= _cutAfter) throw new IOException("response ended prematurely");
            var n = Math.Min(Math.Min(count, left), _cutAfter - _served);
            Array.Copy(_data, _start + _served, buffer, offset, n);
            _served += n;
            return n;
        }

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private sealed class FakeHost : HttpMessageHandler
    {
        public byte[] Data = Array.Empty<byte>();
        public int CutAfter = int.MaxValue;
        public bool HonorRange = true;
        public HttpStatusCode Status = HttpStatusCode.OK;
        public int Requests;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            if (Status != HttpStatusCode.OK)
                return Task.FromResult(new HttpResponseMessage(Status));
            var start = 0;
            var partial = HonorRange && request.Headers.Range?.Ranges.FirstOrDefault()?.From is long from && from > 0;
            if (partial)
                start = (int)request.Headers.Range!.Ranges.First().From!.Value;
            var content = new StreamContent(new CuttingStream(Data, start, CutAfter));
            content.Headers.ContentLength = Data.Length - start;
            var response = new HttpResponseMessage(partial ? HttpStatusCode.PartialContent : HttpStatusCode.OK) { Content = content };
            if (partial)
                content.Headers.ContentRange = new ContentRangeHeaderValue(start, Data.Length - 1, Data.Length);
            return Task.FromResult(response);
        }
    }

    private static byte[] Payload(int size)
    {
        var data = new byte[size];
        new Random(42).NextBytes(data);
        return data;
    }

    [Fact]
    public async Task Resumes_when_every_connection_is_cut()
    {
        var host = new FakeHost { Data = Payload(1_000_000), CutAfter = 150_000 };
        var path = Path.GetTempFileName();
        try
        {
            await ResumableDownload.DownloadAsync(new HttpClient(host), "https://x/f.exe", path, null, CancellationToken.None, 0);
            Assert.Equal(host.Data, await File.ReadAllBytesAsync(path));
            Assert.Equal(7, host.Requests);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Single_request_when_nothing_is_cut()
    {
        var host = new FakeHost { Data = Payload(300_000) };
        var path = Path.GetTempFileName();
        try
        {
            await ResumableDownload.DownloadAsync(new HttpClient(host), "https://x/f.exe", path, null, CancellationToken.None, 0);
            Assert.Equal(host.Data, await File.ReadAllBytesAsync(path));
            Assert.Equal(1, host.Requests);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Restarts_from_zero_when_the_server_ignores_range()
    {
        var host = new FakeHost { Data = Payload(200_000), CutAfter = 120_000, HonorRange = false };
        var path = Path.GetTempFileName();
        try
        {
            await Assert.ThrowsAsync<IOException>(() =>
                ResumableDownload.DownloadAsync(new HttpClient(host), "https://x/f.exe", path, null, CancellationToken.None, 0));
            Assert.Equal(ResumableDownload.MaxAttempts, host.Requests);
            Assert.True(new FileInfo(path).Length <= 120_000);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Http_error_is_not_retried()
    {
        var host = new FakeHost { Data = Payload(1000), Status = HttpStatusCode.NotFound };
        var path = Path.GetTempFileName();
        try
        {
            await Assert.ThrowsAsync<HttpRequestException>(() =>
                ResumableDownload.DownloadAsync(new HttpClient(host), "https://x/f.exe", path, null, CancellationToken.None, 0));
            Assert.Equal(1, host.Requests);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
