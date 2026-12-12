using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace T6Launcher;

internal static class LoginHandoff
{
    internal const string PortalHome = "http://www.zhaijidi.com/";

    internal static string Start(string account, string password, int route, string directUrl, CancellationToken cancellation)
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start(4);
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        string token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        byte[] data = JsonSerializer.SerializeToUtf8Bytes(new { account, password });
        var page = Encoding.UTF8.GetBytes($$"""
            <!doctype html><html lang="zh-Hant"><head><meta charset="utf-8">
            <meta name="referrer" content="no-referrer">
            <meta http-equiv="refresh" content="4;url={{PortalHome}}">
            <title>第六大陸啟動器</title>
            <style>body{background:#e9f7ff;color:#143d68;font:16px 'Microsoft JhengHei UI',sans-serif;margin:12vh auto;max-width:440px;padding:24px}a{color:#005b9f}</style>
            </head><body><main id="t6-login-bridge" data-route="{{route}}">
            <h1>正在開啟第六大陸</h1><p>若瀏覽器無法代填，會開啟官網供你手動登入。</p>
            <p><a href="{{PortalHome}}">前往官網登入</a> · <a href="{{WebUtility.HtmlEncode(directUrl)}}">直接開啟遊戲線路</a></p>
            </main></body></html>
            """);
        _ = ServeAsync(listener, port, token, data, page, cancellation);
        return $"http://127.0.0.1:{port}/start/{token}";
    }

    private static async Task ServeAsync(TcpListener listener, int port, string token, byte[] data, byte[] page,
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
                    if (HasHeader(lines, "Host", $"127.0.0.1:{port}")
                        && lines[0] == $"GET /start/{token} HTTP/1.1")
                    {
                        await WriteResponseAsync(stream, page, "text/html; charset=utf-8", "",
                            requestTimeout.Token).ConfigureAwait(false);
                        continue;
                    }

                    if (lines[0] != $"POST /{token} HTTP/1.1"
                        || !HasHeader(lines, "Host", $"127.0.0.1:{port}")
                        || !HasHeader(lines, "Origin", PortalLogin.ExtensionOrigin))
                    {
                        await stream.WriteAsync("HTTP/1.1 404 Not Found\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"u8.ToArray(),
                            requestTimeout.Token).ConfigureAwait(false);
                        continue;
                    }

                    claimed = true;
                    await WriteResponseAsync(stream, data, "application/json",
                        $"Access-Control-Allow-Origin: {PortalLogin.ExtensionOrigin}\r\n",
                        requestTimeout.Token).ConfigureAwait(false);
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

    private static async Task WriteResponseAsync(NetworkStream stream, byte[] data, string contentType,
        string additionalHeaders, CancellationToken cancellation)
    {
        var response = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\n"
            + $"Content-Type: {contentType}\r\nCache-Control: no-store\r\nReferrer-Policy: no-referrer\r\n"
            + "X-Content-Type-Options: nosniff\r\n"
            + $"Content-Length: {data.Length}\r\n{additionalHeaders}Connection: close\r\n\r\n");
        await stream.WriteAsync(response, cancellation).ConfigureAwait(false);
        await stream.WriteAsync(data, cancellation).ConfigureAwait(false);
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
