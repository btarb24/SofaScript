using System.IO;
using QRCoder;
using SofaScript.Components;
using SofaScript.Host;
using SofaScript.State;

namespace SofaScript;

public static class Program
{
    public const int Port = 5080;

    [STAThread]
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            ContentRootPath = AppContext.BaseDirectory,
        });

        // wwwroot (with the Blazor script) sits next to the exe after every build, so the folder is portable;
        // see the CopyWebAssetsToOutput target in SofaScript.csproj.
        builder.WebHost.UseUrls($"http://0.0.0.0:{Port}");

        builder.Services.AddSingleton(CreateHostInfo());
        builder.Services.AddSingleton<SettingsStore>();
        builder.Services.AddSingleton<ChartState>();
        builder.Services
            .AddRazorComponents()
            .AddInteractiveServerComponents(o => o.DisconnectedCircuitRetentionPeriod = TimeSpan.FromMinutes(30));

        var app = builder.Build();
        app.UseAntiforgery();
        app.MapStaticAssets();
        app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

        try
        {
            app.StartAsync().GetAwaiter().GetResult();
        }
        catch (IOException ex)
        {
            System.Windows.MessageBox.Show(
                $"SofaScript could not start its web server on port {Port}. Is another copy already running?\n\n{ex.Message}",
                "SofaScript");
            return;
        }

        if (args.Contains("--server-only"))
        {
            // Development: no window; open http://localhost:5080/display in a browser instead.
            app.WaitForShutdown();
            return;
        }

        var wpf = new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnMainWindowClose };
        wpf.Run(new MainWindow(new Uri($"http://localhost:{Port}/display")));

        app.StopAsync().GetAwaiter().GetResult();
    }

    private static HostInfo CreateHostInfo()
    {
        var ips = NetworkInfo.GetLanIPv4();
        if (ips.Count == 0)
        {
            ips = ["localhost"];
        }

        var urls = ips.Select(ip => $"http://{ip}:{Port}/admin").ToList();

        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(urls[0], QRCodeGenerator.ECCLevel.M);
        var svg = new SvgQRCode(data).GetGraphic(10);

        return new HostInfo(urls[0], urls.Skip(1).ToList(), svg, MonitorInfo.GetActivePanelSizesMm());
    }
}
