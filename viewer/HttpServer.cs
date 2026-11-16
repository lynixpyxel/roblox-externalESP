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
            Console.WriteLine($"[HTTP] Server berjalan di http://127.0.0.1:{_port}/");
        }
        catch (HttpListenerException ex)
        {
            MessageBox.Show($"Tidak bisa bind ke port {_port}: {ex.Message}", "Error",
                            MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        var t = new Thread(Loop) { IsBackground = true, Name = "HttpServerLoop" };
        t.Start();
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
            catch { break; }

            try { Handle(ctx); }
            catch (Exception ex)
            {
                Console.WriteLine($"[HTTP] Handler error: {ex.Message}");
            }
            finally
            {
                try { ctx.Response.Close(); } catch { }
            }
        }
    }

    // ===== ROUTER =====
    private void Handle(HttpListenerContext ctx)
    {
        var req  = ctx.Request;
        var path = req.Url?.AbsolutePath.ToLowerInvariant() ?? "";
        bool isPost = req.HttpMethod.Equals("POST", StringComparison.OrdinalIgnoreCase);

        ctx.Response.ContentType = "text/plain";

        if (isPost && path == "/entities") { HandleEntities(ctx); return; }
        if (isPost && path == "/killer")   { HandleKiller(ctx);   return; }

        ctx.Response.StatusCode = 404;
        Write(ctx, "Not Found");
    }

    // ===== /entities =====
    private void HandleEntities(HttpListenerContext ctx)
    {
        string body;
        using (var reader = new StreamReader(ctx.Request.InputStream, ctx.Request.ContentEncoding))
            body = reader.ReadToEnd();

        try
        {
            var list = JsonSerializer.Deserialize<List<SpriteEntity>>(body, JsonOpts);
            if (list != null)
            {
                _target.UpdateEntities(list);

                int players = list.FindAll(x => x.Type == "player").Count;
                int gens    = list.FindAll(x => x.Type == "generator").Count;
                if (gens > 0)
                    Console.WriteLine($"[HTTP] Diterima: {players} Player, {gens} Generator.");
            }
        }
        catch (JsonException ex)
        {
            Console.WriteLine($"[HTTP] Bad JSON (entities): {ex.Message}");
        }

        Write(ctx, "OK");
    }

    // ===== /killer =====
    private void HandleKiller(HttpListenerContext ctx)
    {
        string body;
        using (var reader = new StreamReader(ctx.Request.InputStream, ctx.Request.ContentEncoding))
            body = reader.ReadToEnd();

        Console.WriteLine($"[HTTP] /killer ← {body.Length} bytes");

        try
        {
            var data = JsonSerializer.Deserialize<KillerPanelData>(body, JsonOpts);
            if (data != null)
                _target.UpdateKillerPanel(data);
        }
        catch (JsonException ex)
        {
            Console.WriteLine($"[HTTP] Bad JSON (killer): {ex.Message}");
            Console.WriteLine($"[HTTP] Raw body: {body}");
        }

        Write(ctx, "OK");
    }

    private static void Write(HttpListenerContext ctx, string text)
    {
        var buf = Encoding.UTF8.GetBytes(text);
        ctx.Response.OutputStream.Write(buf, 0, buf.Length);
    }
}