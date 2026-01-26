using Uno.UI.Hosting;
using Velopack;

namespace Emerald;
public class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // Velopack must be initialized as early as possible
        // This handles install, uninstall, and update hooks
        VelopackApp.Build().Run();

        var host = UnoPlatformHostBuilder.Create()
            .App(() => new App())
            .UseX11()
            .UseLinuxFrameBuffer()
            .UseMacOS()
            .UseWin32()
            .Build();

        host.Run();
    }
}
