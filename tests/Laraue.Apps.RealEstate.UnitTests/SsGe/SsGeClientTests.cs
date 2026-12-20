using System.Net;
using System.Text;
using Laraue.Apps.RealEstate.Crawling.AppServices.SsGe;

namespace Laraue.Apps.RealEstate.UnitTests.SsGe;

public class SsGeClientTests
{
    private const long Limit = 200 * 1024;

    private static SsGeCrawlerOptions Options(bool proxy) => new()
    {
        ListUrl = "https://home.ss.ge/list?page={0}",
        CityId = 1,
        UserAgent = "test",
        RequestDelay = TimeSpan.FromMilliseconds(1),
        TimeBetweenSessions = TimeSpan.FromMinutes(1),
        PauseWhenBlocked = TimeSpan.FromMinutes(1),
        PauseWhenUnreachable = TimeSpan.FromMinutes(1),
        MaxPagesPerSession = 1,
        SessionOverlap = TimeSpan.FromMinutes(30),
        Evomi = proxy
            ? new SsGeEvomiOptions
            {
                Enabled = true,
                Endpoint = "https://proxy.example",
                Username = "username",
                Password = "password",
                Country = "GE",
            }
            : null,
    };

    private static SsGeClient Client(ProxyTraffic? traffic, Func<HttpResponseMessage> answer, bool proxy = true) =>
        new(new HttpClient(new FakeHandler(answer)),
            Microsoft.Extensions.Options.Options.Create(Options(proxy)),
            traffic);

    [Fact]
    public async Task GetListPage_ShouldReturnBody_WhenDecodedPageIsBiggerThanTheLimitButTrafficIsNot()
    {
        // a real page: about 400 KB decoded, about 50 KB on the wire
        var traffic = new ProxyTraffic();
        var client = Client(traffic, () => new HttpResponseMessage { Content = new WireContent(400_000, 50_000, traffic) });

        var html = await client.GetListPageAsync(1);

        Assert.Equal(400_000, html.Length);
    }

    [Fact]
    public async Task GetListPage_ShouldThrow_WhenRequestTakesMoreTrafficThanTheLimit()
    {
        var traffic = new ProxyTraffic();
        var client = Client(traffic, () => new HttpResponseMessage { Content = new WireContent(2_000_000, 300_000, traffic) });

        await Assert.ThrowsAsync<ResponseTooLargeException>(() => client.GetListPageAsync(1));
    }

    [Fact]
    public async Task GetListPage_ShouldStopReading_WhenLimitIsReached()
    {
        var traffic = new ProxyTraffic();
        var client = Client(traffic, () => new HttpResponseMessage { Content = new WireContent(10_000_000, 5_000_000, traffic) });

        await Assert.ThrowsAsync<ResponseTooLargeException>(() => client.GetListPageAsync(1));

        // the limit with one buffer of a margin, not the whole answer
        Assert.InRange(traffic.Received, Limit, Limit + 64 * 1024);
    }

    [Fact]
    public async Task GetListPage_ShouldCountOnlyTheOwnRequest_WhenTrafficWasUsedBefore()
    {
        var traffic = new ProxyTraffic();
        traffic.AddReceived(Limit * 10);
        var client = Client(traffic, () => new HttpResponseMessage { Content = new WireContent(10_000, 5_000, traffic) });

        Assert.Equal(10_000, (await client.GetListPageAsync(1)).Length);
    }

    [Fact]
    public async Task GetListPage_ShouldNotLimitTheAnswer_WhenProxyIsNotUsed()
    {
        var client = Client(null, () => new HttpResponseMessage { Content = new StringContent(new string('a', 500_000)) }, proxy: false);

        Assert.Equal(500_000, (await client.GetListPageAsync(1)).Length);
    }

    [Fact]
    public async Task GetListPage_ShouldReadNonAsciiText_WhenAnswerIsLimited()
    {
        var client = Client(new ProxyTraffic(), () => new HttpResponseMessage { Content = new StringContent("ბინა", Encoding.UTF8) });

        Assert.Equal("ბინა", await client.GetListPageAsync(1));
    }

    [Fact]
    public async Task GetFlatPage_ShouldReturnNull_WhenFlatIsGone()
    {
        var client = Client(new ProxyTraffic(), () => new HttpResponseMessage(HttpStatusCode.Gone));

        Assert.Null(await client.GetFlatPageAsync("/flat/1"));
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    public async Task GetListPage_ShouldThrowSiteRefused_WhenSiteBlocks(HttpStatusCode status)
    {
        var client = Client(new ProxyTraffic(), () => new HttpResponseMessage(status));

        await Assert.ThrowsAsync<SiteRefusedException>(() => client.GetListPageAsync(1));
    }

    private sealed class FakeHandler(Func<HttpResponseMessage> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken) => Task.FromResult(answer());
    }

    /// <summary>
    /// A compressed body: no Content-Length, and the traffic grows in step with the decoded text that is read,
    /// like on a real connection.
    /// </summary>
    private sealed class WireContent(int decodedLength, int wireLength, ProxyTraffic traffic) : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
            throw new NotSupportedException("The body is read as a stream");

        protected override Task<Stream> CreateContentReadStreamAsync() =>
            Task.FromResult<Stream>(new WireStream(decodedLength, wireLength, traffic));

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }

    private sealed class WireStream(int decodedLength, int wireLength, ProxyTraffic traffic) : Stream
    {
        private int _position;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => decodedLength;

        public override long Position
        {
            get => _position;
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            var size = Math.Min(count, decodedLength - _position);
            Array.Fill(buffer, (byte)'a', offset, size);
            _position += size;
            traffic.AddReceived((long)size * wireLength / decodedLength);

            return size;
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            Task.FromResult(Read(buffer, offset, count));

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            var bytes = new byte[buffer.Length];
            var read = Read(bytes, 0, bytes.Length);
            bytes.AsMemory(0, read).CopyTo(buffer);

            return ValueTask.FromResult(read);
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
