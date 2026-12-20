using System.Net;
using System.Net.Sockets;
using System.Text;
using Laraue.Apps.RealEstate.Crawling.AppServices.SsGe;

namespace Laraue.Apps.RealEstate.UnitTests.SsGe;

public class MeteredConnectionTests
{
    [Fact]
    public async Task Request_ShouldCountEveryByteToAndFromTheProxy()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        const string body = "hello";
        var response = $"HTTP/1.1 200 OK\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n{body}";
        var proxy = Task.Run(async () =>
        {
            using var client = await listener.AcceptTcpClientAsync();
            var stream = client.GetStream();
            var request = new StringBuilder();
            var buffer = new byte[4096];
            while (!request.ToString().Contains("\r\n\r\n"))
            {
                request.Append(Encoding.ASCII.GetString(buffer, 0, await stream.ReadAsync(buffer)));
            }

            await stream.WriteAsync(Encoding.ASCII.GetBytes(response));

            return request.ToString();
        });

        var traffic = new ProxyTraffic();
        using var handler = new SocketsHttpHandler
        {
            // a plain HTTP proxy: the request for the site goes to it as it is
            Proxy = new WebProxy($"http://127.0.0.1:{port}"),
            ConnectCallback = (context, cancellationToken) =>
                MeteredConnection.ConnectAsync(context, traffic, cancellationToken),
        };
        using var httpClient = new HttpClient(handler);

        var answer = await httpClient.GetStringAsync("http://site.example/page");
        var request = await proxy;

        Assert.Equal(body, answer);
        Assert.StartsWith("GET http://site.example/page ", request);
        Assert.Equal(Encoding.ASCII.GetByteCount(request), traffic.Sent);
        Assert.Equal(Encoding.ASCII.GetByteCount(response), traffic.Received);
    }
}
