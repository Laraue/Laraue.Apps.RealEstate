namespace Laraue.Apps.RealEstate.Crawling.AppServices.SsGe;

/// <summary>
/// Bytes that went through the paid proxy, counted on the wire as the proxy bills them: encrypted and
/// compressed, with headers and handshakes. The decoded page is several times bigger.
/// </summary>
/// <param name="onSent">Called with every count sent to the proxy, for a metric.</param>
/// <param name="onReceived">Called with every count received from the proxy, for a metric.</param>
public sealed class ProxyTraffic(Action<long>? onSent = null, Action<long>? onReceived = null)
{
    private long _sent;
    private long _received;

    public long Sent => Interlocked.Read(ref _sent);

    public long Received => Interlocked.Read(ref _received);

    public void AddSent(long bytes)
    {
        Interlocked.Add(ref _sent, bytes);
        onSent?.Invoke(bytes);
    }

    public void AddReceived(long bytes)
    {
        Interlocked.Add(ref _received, bytes);
        onReceived?.Invoke(bytes);
    }
}
