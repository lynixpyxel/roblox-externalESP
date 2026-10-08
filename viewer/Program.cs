namespace EntityViewer;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();

        var overlay = new OverlayForm();
        var server  = new HttpServer(overlay, port: 25565);

        overlay.Shown += (_, _) => server.Start();
        overlay.FormClosed += (_, _) => server.Stop();

        Application.Run(overlay);
    }
}