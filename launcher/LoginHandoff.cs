using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace T6Launcher;

internal static class LoginHandoff
{
    internal static string Start(string account, string password, CancellationToken cancellation)
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start(4);
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        string token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        byte[] data = JsonSerializer.SerializeToUtf8Bytes(new { account, password });
        _ = ServeAsync(listener, port, token, data, cancellation);
        return $"http://127.0.0.1:{port}/{token}";
    }

    private static async Task ServeAsync(TcpListener listener, int port, string token, byte[] data,
        CancellationToken cancellation)
    {
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        lifetime.CancelAfter(TimeSpan.FromSeconds(20));
        try
        {
            for (int attempt = 0; attempt < 8; attempt++)
            {
                using var connection = await listener.AcceptTcpClientAsync(lifetime.Token).ConfigureAwait(false);
                using var requestTimeout = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
                requestTimeout.CancelAfter(TimeSpan.FromSeconds(2));
                bool claimed = false;
                try
                {
                    using var stream = connection.GetStream();
                    string request = await ReadHeadersAsync(stream, requestTimeout.Token).ConfigureAwait(false);
                    string[] lines = request.Split("\r\n");
                    string expected = $"GET /{token} HTTP/1.1";
                    if (!string.Equals(lines[0], expected, StringComparison.Ordinal)
                        || !HasHeader(lines, "Host", $"127.0.0.1:{port}")
                        || (lines.Any(line => line.StartsWith("Origin:", StringComparison.OrdinalIgnoreCase))
                            && !HasHeader(lines, "Origin", PortalLogin.ExtensionOrigin)))
                    {
                        await stream.WriteAsync("HTTP/1.1 404 Not Found\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"u8.ToArray(),
                            requestTimeout.Token).ConfigureAwait(false);
                        continue;
                    }

                    claimed = true;
                    var response = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\n"
                        + $"Access-Control-Allow-Origin: {PortalLogin.ExtensionOrigin}\r\n"
                        + "Content-Type: application/json\r\nCache-Control: no-store\r\n"
                        + $"Content-Length: {data.Length}\r\nConnection: close\r\n\r\n");
                    await stream.WriteAsync(response, requestTimeout.Token).ConfigureAwait(false);
                    await stream.WriteAsync(data, requestTimeout.Token).ConfigureAwait(false);
                    return;
                }
                catch (Exception error) when (error is IOException or OperationCanceledException)
                {
                    if (claimed || lifetime.IsCancellationRequested)
                        return;
                }
            }
        }
        catch (Exception error) when (error is SocketException or OperationCanceledException)
        {
            // Unclaimed handoffs simply expire; the browser offers its regular login form.
        }
        finally
        {
            listener.Stop();
            CryptographicOperations.ZeroMemory(data);
        }
    }

    private static bool HasHeader(string[] lines, string name, string value) =>
        lines.Any(line => line.StartsWith(name + ":", StringComparison.OrdinalIgnoreCase)
            && line[(name.Length + 1)..].Trim().Equals(value, StringComparison.OrdinalIgnoreCase));

    private static async Task<string> ReadHeadersAsync(NetworkStream stream, CancellationToken cancellation)
    {
        byte[] buffer = new byte[8192];
        int received = 0;
        while (received < buffer.Length)
        {
            int count = await stream.ReadAsync(buffer.AsMemory(received), cancellation).ConfigureAwait(false);
            if (count == 0)
                break;
            received += count;
            int end = buffer.AsSpan(0, received).IndexOf("\r\n\r\n"u8);
            if (end >= 0)
                return Encoding.ASCII.GetString(buffer, 0, end);
        }
        return "";
    }
}
