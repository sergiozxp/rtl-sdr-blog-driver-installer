using System.Diagnostics;

namespace RtlSdrDriverInstaller;

internal static class DriverInstaller
{
    internal static async Task<(bool Success, string Log)> InstallAsync(RtlModel model)
    {
        var helper = Path.Combine(AppContext.BaseDirectory, "wdi-simple.exe");
        if (!File.Exists(helper))
        {
            return (false, "Falta wdi-simple.exe en la carpeta del instalador.");
        }

        var deviceName = model == RtlModel.BlogV4 ? "RTL-SDR Blog V4" : "RTL-SDR Blog V3";
        var arguments =
            $"--type 0 --name \"{deviceName}\" --vid 0x0BDA --pid 0x2838 " +
            "--iid 0 --inf rtl-sdr-blog-winusb.inf --timeout 120000 --progressbar";

        var startInfo = new ProcessStartInfo
        {
            FileName = helper,
            Arguments = arguments,
            WorkingDirectory = AppContext.BaseDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("No fue posible iniciar libwdi.");
        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        var log = (await stdoutTask) + Environment.NewLine + (await stderrTask);
        return (process.ExitCode == 0, log.Trim());
    }
}

