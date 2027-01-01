using System;
using Velopack;

namespace Zipify.App;

/// <summary>
/// The real entry point. Velopack must run before anything else: on install/update/uninstall
/// Windows launches Zipify with special hook arguments, which <see cref="VelopackApp.Run"/>
/// processes and then exits. On a normal launch it returns immediately and the WPF app starts.
/// </summary>
public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        VelopackApp.Build().Run();

        var app = new App();
        app.InitializeComponent();
        app.Run();
    }
}
