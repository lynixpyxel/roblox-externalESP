using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Windows.Forms;

namespace ExternalESP
{
    public static class HttpServer
    {
        private static HttpListener listener;
        private static OverlayForm overlay;

        public static void Start(OverlayForm form, int port = 25565)
        {
            overlay = form;
            listener = new HttpListener();
            listener.Prefixes.Add($"http://127.0.0.1:{port}/");
            listener.Start();

            var t = new Thread(Loop) { IsBackground = true };
            t.Start();
        }

        private static void Loop()
        {
            while (listener.IsListening)
            {
                try
                {
                    var ctx = listener.GetContext();
                    if (ctx.Request.HttpMethod == "POST"
                        && ctx.Request.Url.AbsolutePath.Equals("/esp", StringComparison.OrdinalIgnoreCase))
                    {
                        using (var reader = new StreamReader(ctx.Request.InputStream, ctx.Request.ContentEncoding))
                        {
                            string body = reader.ReadToEnd();
                            var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                            var list = JsonSerializer.Deserialize<List<EspEntity>>(body, opts);
                            if (list != null) overlay.UpdateEntities(list);
                        }
                    }

                    ctx.Response.StatusCode  = 200;
                    ctx.Response.ContentType = "text/plain";
                    var buf = Encoding.UTF8.GetBytes("OK");
                    ctx.Response.OutputStream.Write(buf, 0, buf.Length);
                    ctx.Response.Close();
                }
                catch { /* swallow */ }
            }
        }

        public static void Stop()
        {
            try { listener?.Stop(); } catch { }
        }
    }

    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            var form = new OverlayForm();
            form.Shown += (s, e) => HttpServer.Start(form, 25565);
            Application.ApplicationExit += (s, e) => HttpServer.Stop();
            Application.Run(form);
        }
    }
}