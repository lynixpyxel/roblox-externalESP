using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json;

namespace EntityViewer;

public sealed class HttpServer
{
    private readonly HttpListener _listener = new();
    private readonly OverlayForm _target;
    private readonly int _port;

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public HttpServer(OverlayForm target, int port = 25565)
    {
        _target = target;
        _port   = port;
        _listener.Prefixes.Add($"http://127.0.0.1:{port}/");
    }

    public void Start()
    {
        try
        {
            _listener.Start();
        }
        catch (HttpListenerException ex)
        {
            MessageBox.Show(
                $"Tidak bisa bind ke port {_port}: {ex.Message}\n\n" +
                $"Kemungkinan port sudah dipakai aplikasi lain.",
                "HTTP Server Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        var t = new Thread(Loop) { IsBackground = true, Name = "HttpServerLoop" };
        t.Start();
        Debug.WriteLine($"[HTTP] Listening on http://127.0.0.1:{_port}/");
    }

    public void Stop()
    {
        try { if (_listener.IsListening) _listener.Stop(); } catch { }
        try { _listener.Close(); } catch { }
    }

    private void Loop()
    {
        while (_listener.IsListening)
        {
            HttpListenerContext ctx;
            try { ctx = _listener.GetContext(); }
            catch { break; } // listener di-stop

            try
            {
                Handle(ctx);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[HTTP] Handler error: {ex.Message}");
            }
            finally
            {
                try { ctx.Response.Close(); } catch { }
            }
        }
    }

    private void Handle(HttpListenerContext ctx)
    {
        var req = ctx.Request;

        // Selalu balas 200 walau data salah, biar producer tidak nge-block
        ctx.Response.StatusCode = 200;
        ctx.Response.ContentType = "text/plain";

        bool isPost   = req.HttpMethod.Equals("POST", StringComparison.OrdinalIgnoreCase);
        bool isEntity = req.Url?.AbsolutePath.Equals("/entities", StringComparison.OrdinalIgnoreCase) == true;

        if (!isPost || !isEntity)
        {
            Write(ctx, "Not Found");
            return;
        }

        string body;
        using (var reader = new StreamReader(req.InputStream, req.ContentEncoding))
            body = reader.ReadToEnd();

        try
        {
            var list = JsonSerializer.Deserialize<List<SpriteEntity>>(body, JsonOpts);
            if (list != null)
                _target.UpdateEntities(list);
        }
        catch (JsonException ex)
        {
            Debug.WriteLine($"[HTTP] Bad JSON: {ex.Message}");
        }

        Write(ctx, "OK");
    }

    private static void Write(HttpListenerContext ctx, string text)
    {
        var buf = Encoding.UTF8.GetBytes(text);
        ctx.Response.OutputStream.Write(buf, 0, buf.Length);
    }
}