namespace EntityViewer;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();

        // Panel dibuat DULU agar overlay (yang di-show belakangan) berada di atasnya
        var killerPanel = new KillerPanelForm();
        killerPanel.Show();

        var overlay = new OverlayForm(killerPanel);
        var server  = new HttpServer(overlay, port: 25565);

        overlay.Shown      += (_, _) => server.Start();
        overlay.FormClosed += (_, _) =>
        {
            server.Stop();
            try { killerPanel.Close(); } catch { }
        };

        Application.Run(overlay);
    }
}