using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace T6Launcher;

internal static class LoginHandoff
{
    internal const string PortalHome = "http://www.zhaijidi.com/";
    private const string PortalAction = PortalHome + "index.do";

    internal readonly record struct Attempt(string Address, string WindowTitle);

    internal static Attempt Start(string account, string password, int route, string directUrl, CancellationToken cancellation)
    {
        string token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        string windowTitle = "第六大陸登入 " + Convert.ToHexString(RandomNumberGenerator.GetBytes(5));
        var page = Encoding.UTF8.GetBytes($$"""
            <!doctype html><html lang="zh-Hant"><head><meta charset="utf-8">
            <title>{{windowTitle}}</title>
            <style>body{background:#e9f7ff;color:#143d68;font:16px 'Microsoft JhengHei UI',sans-serif;margin:12vh auto;max-width:440px;padding:24px}a{color:#005b9f}</style>
            </head><body><main id="t6-login-bridge" data-route="{{route}}">
            <h1>正在登入第六大陸</h1><p>瀏覽器將送出你在啟動器填寫的資料。</p>
            <form id="t6-login-form" method="post" action="{{PortalAction}}" autocomplete="off">
              <input type="hidden" name="game" value="">
              <input type="hidden" name="username" value="{{WebUtility.HtmlEncode(account)}}">
              <input type="hidden" name="password" value="{{WebUtility.HtmlEncode(password)}}">
              <button type="submit">登入</button>
            </form>
            <p><a href="{{PortalHome}}">前往官網手動登入</a> · <a href="{{WebUtility.HtmlEncode(directUrl)}}">直接開啟遊戲線路</a></p>
            </main>
            <script nonce="{{token}}">
            const form = document.getElementById("t6-login-form");
            let sent = false;
            function submitOnce(event) {
                if (event) event.preventDefault();
                if (sent) return;
                sent = true;
                form.querySelector("button").disabled = true;
                HTMLFormElement.prototype.submit.call(form);
                for (const input of form.querySelectorAll("input")) input.value = "";
            }
            form.addEventListener("submit", submitOnce);
            setTimeout(submitOnce, 2200);
            </script>
            </body></html>
            """);

        var listener = new TcpListener(IPAddress.Loopback, 0);
        try { listener.Start(4); }
        catch
        {
            CryptographicOperations.ZeroMemory(page);
            throw;
        }

        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        _ = ServeAsync(listener, port, token, page, cancellation);
        return new Attempt($"http://127.0.0.1:{port}/start/{token}", windowTitle);
    }

    private static async Task ServeAsync(TcpListener listener, int port, string token, byte[] page,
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
                    if (lines[0] != $"GET /start/{token} HTTP/1.1"
                        || !HasHeader(lines, "Host", $"127.0.0.1:{port}")
                        || (lines.Any(line => line.StartsWith("Sec-Fetch-Mode:", StringComparison.OrdinalIgnoreCase))
                            && !HasHeader(lines, "Sec-Fetch-Mode", "navigate")))
                    {
                        await stream.WriteAsync("HTTP/1.1 404 Not Found\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"u8.ToArray(),
                            requestTimeout.Token).ConfigureAwait(false);
                        continue;
                    }

                    claimed = true;
                    byte[] response = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\n"
                        + "Content-Type: text/html; charset=utf-8\r\nCache-Control: no-store\r\nReferrer-Policy: no-referrer\r\n"
                        + "X-Content-Type-Options: nosniff\r\nX-Frame-Options: DENY\r\n"
                        + $"Content-Security-Policy: default-src 'none'; script-src 'nonce-{token}'; "
                        + $"style-src 'unsafe-inline'; base-uri 'none'; frame-ancestors 'none'; form-action {PortalHome.TrimEnd('/')}\r\n"
                        + $"Content-Length: {page.Length}\r\nConnection: close\r\n\r\n");
                    await stream.WriteAsync(response, requestTimeout.Token).ConfigureAwait(false);
                    await stream.WriteAsync(page, requestTimeout.Token).ConfigureAwait(false);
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
            // An unused sign-in page expires without writing credentials to disk.
        }
        finally
        {
            listener.Stop();
            CryptographicOperations.ZeroMemory(page);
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
