using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace RtlSdrDriverInstaller;

internal sealed record DetectionResult(
    bool IsWindows11,
    bool IsX64,
    string ParentInstanceId,
    string BusDescription,
    string InterfaceZeroInstanceId,
    string InterfaceZeroStatus,
    string InterfaceZeroService,
    int ParentCount,
    int InterfaceZeroCount,
    int InterfaceOneCount,
    string ParentService = "")
{
    internal RtlModel Model => DeviceClassifier.Classify(BusDescription);
    internal bool IsSafeTarget =>
        IsWindows11 && IsX64 && Model != RtlModel.Unknown &&
        ParentCount == 1 && InterfaceZeroCount == 1;

    // WinUSB bound to the whole composite device (typically by Zadig) hides MI_00/MI_01.
    internal bool IsWholeDeviceTarget =>
        IsWindows11 && IsX64 && Model != RtlModel.Unknown &&
        ParentCount == 1 && InterfaceZeroCount == 0 && InterfaceOneCount == 0 &&
        string.Equals(ParentService, "WinUSB", StringComparison.OrdinalIgnoreCase);

    internal string UninstallInstanceId => IsWholeDeviceTarget ? ParentInstanceId : InterfaceZeroInstanceId;
}

internal static class UsbDetector
{
    private const string Script = @"
$ErrorActionPreference='Stop'
$os=Get-CimInstance Win32_OperatingSystem
$parents=@(Get-PnpDevice -PresentOnly | Where-Object { $_.InstanceId -match '^USB\\VID_0BDA&PID_2838\\' })
$i0=@(Get-PnpDevice -PresentOnly | Where-Object { $_.InstanceId -match '^USB\\VID_0BDA&PID_2838&MI_00\\' })
$i1=@(Get-PnpDevice -PresentOnly | Where-Object { $_.InstanceId -match '^USB\\VID_0BDA&PID_2838&MI_01\\' })
$p=$parents | Select-Object -First 1
$z=$i0 | Select-Object -First 1
function Prop($id,$key) { try { [string](Get-PnpDeviceProperty -InstanceId $id -KeyName $key -ErrorAction Stop).Data } catch { '' } }
[pscustomobject]@{
  IsWindows11=($os.Caption -like '*Windows 11*')
  IsX64=([Environment]::Is64BitOperatingSystem)
  ParentInstanceId=if($p){$p.InstanceId}else{''}
  BusDescription=if($p){Prop $p.InstanceId 'DEVPKEY_Device_BusReportedDeviceDesc'}else{''}
  InterfaceZeroInstanceId=if($z){$z.InstanceId}else{''}
  InterfaceZeroStatus=if($z){[string]$z.Status}else{''}
  InterfaceZeroService=if($z){Prop $z.InstanceId 'DEVPKEY_Device_Service'}else{''}
  ParentCount=$parents.Count
  InterfaceZeroCount=$i0.Count
  InterfaceOneCount=$i1.Count
  ParentService=if($p){Prop $p.InstanceId 'DEVPKEY_Device_Service'}else{''}
} | ConvertTo-Json -Compress
";

    internal static async Task<DetectionResult> DetectAsync()
    {
        var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(Script));
        var startInfo = new ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = $"-NoLogo -NoProfile -NonInteractive -EncodedCommand {encoded}",
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("No fue posible iniciar PowerShell.");
        var outputTask = process.StandardOutput.ReadToEndAsync();
        var errorTask = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        var output = await outputTask;
        var error = await errorTask;

        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(error)
                ? "Windows no pudo consultar los dispositivos USB."
                : error.Trim());
        }

        return JsonSerializer.Deserialize<DetectionResult>(output.Trim(), new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidOperationException("Windows devolvió un resultado de detección vacío.");
    }
}

