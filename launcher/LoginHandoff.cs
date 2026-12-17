using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace T6Launcher;

internal static class LoginHandoff
{
    internal const string PortalHome = "http://www.zhaijidi.com/";
    private const string PortalAction = PortalHome + "index.do";
    private const int AutoSubmitDelayMilliseconds = 2200;
    private static readonly Lazy<(string Css, string Backdrop)> Theme = new(LoadTheme);

    internal readonly record struct Result(bool MemberReached, bool TabOpened, bool SaveEligible);
    internal readonly record struct Attempt(string Address, string WindowTitle, Task<Result> Report);

    internal static Attempt Start(string account, string password, int route, string directUrl,
        bool remember, CancellationToken cancellation)
    {
        string token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        string windowTitle = T("第六大陸登入 ") + Convert.ToHexString(RandomNumberGenerator.GetBytes(5));
        var (css, backdrop) = Theme.Value;
        var page = Encoding.UTF8.GetBytes($$"""
            <!doctype html>
            <html lang="{{Language}}">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>{{windowTitle}}</title>
            <style>{{css}}</style>
            </head>
            <body>
            <main class="scene" id="t6-login-bridge" data-route="{{route}}" data-remember="{{(remember ? "yes" : "no")}}">
              <img class="backdrop" src="data:image/jpeg;base64,{{backdrop}}" alt="">
              <section class="login-card" aria-labelledby="login-title">
                <h1 id="login-title">{{T("正在登入第六大陸")}}</h1>
                <p class="status" id="login-status" role="status">{{T("正在準備送出登入表單…")}}</p>
                <div class="progress" role="progressbar" aria-label="{{T("登入進度")}}"
                     style="--prepare-time: {{AutoSubmitDelayMilliseconds}}ms"><span></span></div>
                <form id="t6-login-form" method="post" action="{{PortalAction}}" autocomplete="off">
                  <input type="hidden" name="game" value="">
                  <input type="hidden" name="username" value="{{WebUtility.HtmlEncode(account)}}">
                  <input type="hidden" name="password" value="{{WebUtility.HtmlEncode(password)}}">
                  <button class="primary" type="submit">{{T("立即登入")}}</button>
                </form>
                <nav class="alternatives" aria-label="{{T("其他登入方式")}}">
                  <a href="{{PortalHome}}">{{T("前往官網手動登入")}}</a>
                  <a href="{{WebUtility.HtmlEncode(directUrl)}}">{{T("直接開啟遊戲")}}</a>
                </nav>
              </section>
            </main>
            <script nonce="{{token}}">
            const form = document.getElementById("t6-login-form");
            const button = form.querySelector("button");
            let sent = false;
            function clearFields() {
                for (const input of form.querySelectorAll("input")) input.value = "";
            }
            function submitOnce(event) {
                if (event) event.preventDefault();
                if (sent) return;
                sent = true;
                document.getElementById("t6-login-bridge").classList.add("is-submitting");
                button.disabled = true;
                button.textContent = "{{T("登入中…")}}";
                document.getElementById("login-status").textContent = "{{T("正在等待官網回應…")}}";
                HTMLFormElement.prototype.submit.call(form);
                clearFields();
            }
            form.addEventListener("submit", submitOnce);
            const autoSubmit = setTimeout(submitOnce, {{AutoSubmitDelayMilliseconds}});
            for (const link of document.querySelectorAll(".alternatives a")) {
                link.addEventListener("click", event => {
                    if (event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
                    clearTimeout(autoSubmit);
                    sent = true;
                    clearFields();
                });
            }
            </script>
            </body>
            </html>
            """);

        var listener = new TcpListener(IPAddress.Loopback, 0);
        try { listener.Start(4); }
        catch
        {
            CryptographicOperations.ZeroMemory(page);
            throw;
        }

        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        return new Attempt($"http://127.0.0.1:{port}/start/{token}", windowTitle,
            ServeAsync(listener, port, token, page, remember, cancellation));
    }

    private static (string Css, string Backdrop) LoadTheme()
    {
        var assembly = typeof(LoginHandoff).Assembly;
        using var style = new StreamReader(assembly.GetManifestResourceStream("T6Launcher.LoginHandoff.css")!);
        using var image = assembly.GetManifestResourceStream("T6Launcher.Backdrop.jpg")!;
        using var buffer = new MemoryStream();
        image.CopyTo(buffer);
        return (style.ReadToEnd(), Convert.ToBase64String(buffer.ToArray()));
    }

    private static async Task<Result> ServeAsync(TcpListener listener, int port, string token, byte[] page,
        bool remember, CancellationToken cancellation)
    {
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        lifetime.CancelAfter(TimeSpan.FromSeconds(45));
        bool pageServed = false;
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
                    bool correctHost = HasHeader(lines, "Host", $"127.0.0.1:{port}");
                    if (pageServed && correctHost && lines[0] == $"POST /result/{token} HTTP/1.1"
                        && HasHeader(lines, "X-T6-Login", token))
                    {
                        await stream.WriteAsync("HTTP/1.1 204 No Content\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n"u8.ToArray(),
                            requestTimeout.Token).ConfigureAwait(false);
                        return new Result(true, HasHeader(lines, "X-T6-Opened", "yes"),
                            remember && HasHeader(lines, "X-T6-Save", "yes"));
                    }

                    if (pageServed || !correctHost || lines[0] != $"GET /start/{token} HTTP/1.1"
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
                        + $"style-src 'unsafe-inline'; img-src data:; base-uri 'none'; frame-ancestors 'none'; form-action {PortalHome.TrimEnd('/')}\r\n"
                        + $"Content-Length: {page.Length}\r\nConnection: close\r\n\r\n");
                    await stream.WriteAsync(response, requestTimeout.Token).ConfigureAwait(false);
                    await stream.WriteAsync(page, requestTimeout.Token).ConfigureAwait(false);
                    CryptographicOperations.ZeroMemory(page);
                    pageServed = true;
                    lifetime.CancelAfter(TimeSpan.FromSeconds(45));
                }
                catch (Exception error) when (error is IOException or OperationCanceledException)
                {
                    if (claimed || lifetime.IsCancellationRequested)
                        return default;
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
        return default;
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
