using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace RtlSdrDriverInstaller;

internal sealed record DriverPackageInfo(
    string DeviceInstanceId,
    string PublishedName,
    string OriginalFileName,
    string Service,
    string[] BoundInstances);

internal sealed record UninstallResult(bool Success, bool RebootRequired, string Log);

internal static class DriverUninstaller
{
    // Enumerate absent devices too: removing an OEM package can affect every
    // device that uses it, not just the currently connected dongle.
    internal const string InspectScript = """
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
$target = $env:RTL_UNINSTALL_INSTANCE
$device = Get-PnpDevice -InstanceId $target -PresentOnly -ErrorAction Stop
$inf = [string](Get-PnpDeviceProperty -InstanceId $target -KeyName 'DEVPKEY_Device_DriverInfPath' -ErrorAction Stop).Data
$service = [string](Get-PnpDeviceProperty -InstanceId $target -KeyName 'DEVPKEY_Device_Service' -ErrorAction Stop).Data
if ($inf -notmatch '^oem[0-9]+\.inf$') { throw 'El dispositivo no utiliza un paquete OEM identificable.' }
$package = Get-WindowsDriver -Online -Driver $inf -ErrorAction Stop
$bound = @(
    foreach ($entry in @(Get-PnpDevice -ErrorAction Stop)) {
        $properties = @(Get-PnpDeviceProperty -InstanceId $entry.InstanceId -ErrorAction Stop)
        $binding = $properties | Where-Object { $_.KeyName -eq 'DEVPKEY_Device_DriverInfPath' }
        if ([string]$binding.Data -ieq $inf) { [string]$entry.InstanceId }
    }
)
[pscustomobject]@{
    DeviceInstanceId = [string]$device.InstanceId
    PublishedName = $inf
    OriginalFileName = [string]$package.OriginalFileName
    Service = $service
    BoundInstances = [string[]]$bound
} | ConvertTo-Json -Compress
""";

    internal static string? ValidatePackage(DetectionResult target, DriverPackageInfo package)
    {
        var whole = target.IsWholeDeviceTarget;
        var validTarget = whole
            ? target.ParentInstanceId.StartsWith(@"USB\VID_0BDA&PID_2838\", StringComparison.OrdinalIgnoreCase)
            : target.IsSafeTarget &&
              target.InterfaceZeroInstanceId.StartsWith(@"USB\VID_0BDA&PID_2838&MI_00\", StringComparison.OrdinalIgnoreCase) &&
              string.Equals(target.InterfaceZeroService, "WinUSB", StringComparison.OrdinalIgnoreCase);
        if (!validTarget)
            return "Solo se puede retirar WinUSB de Interface 0 de un V3, V4 o V4L reconocido.";
        if (!string.Equals(package.DeviceInstanceId, target.UninstallInstanceId, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(package.Service, "WinUSB", StringComparison.OrdinalIgnoreCase))
            return "El dispositivo o su controlador cambió. Pulsa Detectar dispositivo e inténtalo de nuevo.";
        if (!Regex.IsMatch(package.PublishedName ?? "", @"\Aoem[0-9]+\.inf\z", RegexOptions.IgnoreCase))
            return "No se pudo identificar un paquete OEM para desinstalar.";
        // A whole-device package comes from another tool, so its name is unknown;
        // the exclusive-use check below still applies.
        if (!whole && !string.Equals(Path.GetFileName(package.OriginalFileName), "rtl-sdr-blog-winusb.inf", StringComparison.OrdinalIgnoreCase))
            return "Este paquete no fue identificado como el de nuestro instalador. Utiliza el Administrador de dispositivos para revisarlo.";
        if (package.BoundInstances is not { Length: 1 } ||
            !string.Equals(package.BoundInstances[0], target.UninstallInstanceId, StringComparison.OrdinalIgnoreCase))
            return "El paquete está compartido con otros dispositivos, incluidos dispositivos desconectados, o no se pudo confirmar su uso exclusivo. No se eliminará.";
        return null;
    }

    internal static async Task<UninstallResult> UninstallAsync(DetectionResult selected)
    {
        var current = await UsbDetector.DetectAsync();
        if (!(current.IsSafeTarget || current.IsWholeDeviceTarget) || current.Model != selected.Model ||
            current.IsWholeDeviceTarget != selected.IsWholeDeviceTarget ||
            !string.Equals(current.UninstallInstanceId, selected.UninstallInstanceId, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("El dispositivo cambió. Vuelve a detectarlo antes de desinstalar.");

        var info = new ProcessStartInfo
        {
            FileName = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"),
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            CreateNoWindow = true
        };
        foreach (var arg in new[] { "-NoLogo", "-NoProfile", "-NonInteractive", "-EncodedCommand",
                     Convert.ToBase64String(Encoding.Unicode.GetBytes(InspectScript)) })
            info.ArgumentList.Add(arg);
        // Pass the device identifier as data, never interpolated PowerShell code.
        info.Environment["RTL_UNINSTALL_INSTANCE"] = current.UninstallInstanceId;
        var inspected = await RunAsync(info);
        if (inspected.ExitCode != 0)
            throw new InvalidOperationException("No se pudo comprobar el paquete del controlador. " + inspected.Error.Trim());
        var package = JsonSerializer.Deserialize<DriverPackageInfo>(inspected.Output.Trim())
            ?? throw new InvalidOperationException("Windows no devolvió información del paquete.");
        var reason = ValidatePackage(current, package);
        if (reason is not null) throw new InvalidOperationException(reason);

        // Recheck the selected device after the potentially slow package inventory.
        var latest = await UsbDetector.DetectAsync();
        if (latest.IsWholeDeviceTarget != current.IsWholeDeviceTarget || latest.Model != current.Model ||
            !string.Equals(latest.UninstallInstanceId, current.UninstallInstanceId, StringComparison.OrdinalIgnoreCase) ||
            ValidatePackage(latest, package) is not null)
            throw new InvalidOperationException("El dispositivo cambió durante la comprobación. No se inició la desinstalación.");

        var remove = new ProcessStartInfo
        {
            FileName = Path.Combine(Environment.SystemDirectory, "pnputil.exe"),
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        foreach (var arg in new[] { "/delete-driver", package.PublishedName, "/uninstall" })
            remove.ArgumentList.Add(arg);
        // Never use /force, /reboot, wildcard package names, or remove WinUSB.sys.
        var result = await RunAsync(remove);
        var reboot = result.ExitCode == 3010;
        return new UninstallResult(result.ExitCode == 0 || reboot, reboot,
            $"Dispositivo: {current.UninstallInstanceId}\r\nPaquete: {package.PublishedName}\r\n" +
            $"Código: {result.ExitCode}\r\n{result.Output}\r\n{result.Error}");
    }

    private static async Task<(int ExitCode, string Output, string Error)> RunAsync(ProcessStartInfo info)
    {
        using var process = Process.Start(info)
            ?? throw new InvalidOperationException("No se pudo iniciar la herramienta de Windows.");
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        return (process.ExitCode, await output, await error);
    }
}
