using System.Diagnostics;
using System.Text;

namespace RtlSdrDriverInstaller;

internal static class UninstallSafetyTests
{
    internal static int Run()
    {
        const string id = @"USB\VID_0BDA&PID_2838&MI_00\TEST";
        const string other = @"USB\VID_0BDA&PID_2838&MI_00\OTHER";
        var target = new DetectionResult(true, true, @"USB\VID_0BDA&PID_2838\TEST",
            "RTL2838UHIDIR", id, "OK", "WinUSB", 1, 1, 1);
        var package = new DriverPackageInfo(id, "oem42.inf",
            @"C:\Windows\System32\DriverStore\FileRepository\rtl-sdr-blog-winusb.inf_test\rtl-sdr-blog-winusb.inf",
            "WinUSB", [id]);
        const string parent = @"USB\VID_0BDA&PID_2838\TEST";
        var whole = target with { BusDescription = "Blog V4L", InterfaceZeroInstanceId = "", InterfaceZeroStatus = "",
            InterfaceZeroService = "", InterfaceZeroCount = 0, InterfaceOneCount = 0, ParentService = "WinUSB" };
        var wholePackage = new DriverPackageInfo(parent, "oem102.inf", @"C:\x\blog_v4l.inf", "WinUSB", [parent]);
        var tests = new (string Name, DetectionResult Target, DriverPackageInfo Package, bool Allowed)[]
        {
            ("Recognized V3, exclusive package", target, package, true),
            ("Recognized V4, exclusive package", target with { BusDescription = "Blog V4" }, package, true),
            ("Recognized V4L, exclusive package", target with { BusDescription = "Blog V4L" }, package, true),
            ("Whole-device WinUSB from another tool", whole, wholePackage, true),
            ("Whole-device package shared", whole, wholePackage with { BoundInstances = [parent, other] }, false),
            ("Whole-device unknown dongle", whole with { BusDescription = "Generic" }, wholePackage, false),
            ("Whole-device without WinUSB", whole with { ParentService = "usbccgp" }, wholePackage, false),
            ("Whole-device built-in package", whole, wholePackage with { PublishedName = "winusb.inf" }, false),
            ("Whole-device foreign USB ID", whole with { ParentInstanceId = @"USB\VID_1234&PID_5678\TEST" }, wholePackage, false),
            ("Case-insensitive OEM filename", target, package with { PublishedName = "OEM42.INF" }, true),
            ("Unknown dongle", target with { BusDescription = "Generic" }, package, false),
            ("Multiple connected dongles", target with { ParentCount = 2 }, package, false),
            ("Disconnected target", target with { ParentCount = 0, InterfaceZeroCount = 0 }, package, false),
            ("Wrong operating system", target with { IsWindows11 = false }, package, false),
            ("Interface 1", target with { InterfaceZeroInstanceId = id.Replace("MI_00", "MI_01") }, package, false),
            ("Foreign USB device", target with { InterfaceZeroInstanceId = @"USB\VID_1234&PID_5678&MI_00\TEST" }, package, false),
            ("Different target driver", target with { InterfaceZeroService = "usbser" }, package, false),
            ("Driver changed during inventory", target, package with { Service = "usbser" }, false),
            ("Different device instance", target, package with { DeviceInstanceId = other }, false),
            ("Shared package, including absent device", target, package with { BoundInstances = [id, other] }, false),
            ("Package also used by Interface 1", target, package with { BoundInstances = [id, id.Replace("MI_00", "MI_01")] }, false),
            ("Missing binding inventory", target, package with { BoundInstances = [] }, false),
            ("Built-in Windows package", target, package with { PublishedName = "winusb.inf" }, false),
            ("Wildcard package", target, package with { PublishedName = "oem*.inf" }, false),
            ("Path instead of package name", target, package with { PublishedName = @"..\oem42.inf" }, false),
            ("Foreign installer package", target, package with { OriginalFileName = "zadig.inf" }, false)
        };
        foreach (var test in tests)
        {
            var allowed = DriverUninstaller.ValidatePackage(test.Target, test.Package) is null;
            if (allowed != test.Allowed)
            {
                Console.Error.WriteLine($"Fallo en protección de desinstalación: {test.Name}");
                return 1;
            }
        }
        // Parse the inspection script in Windows PowerShell without executing it.
        var source = Convert.ToBase64String(Encoding.Unicode.GetBytes(DriverUninstaller.InspectScript));
        var check = "$tokens=$null; $errors=$null; " +
            $"$source=[Text.Encoding]::Unicode.GetString([Convert]::FromBase64String('{source}')); " +
            "[void][System.Management.Automation.Language.Parser]::ParseInput($source,[ref]$tokens,[ref]$errors); " +
            "if ($errors.Count -gt 0) { $errors | ForEach-Object { [Console]::Error.WriteLine($_.Message) }; exit 1 }; exit 0";
        var start = new ProcessStartInfo
        {
            FileName = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"),
            UseShellExecute = false,
            CreateNoWindow = true
        };
        foreach (var arg in new[] { "-NoLogo", "-NoProfile", "-NonInteractive", "-EncodedCommand",
                     Convert.ToBase64String(Encoding.Unicode.GetBytes(check)) })
            start.ArgumentList.Add(arg);
        using var parser = Process.Start(start);
        if (parser is null) return 1;
        parser.WaitForExit();
        if (parser.ExitCode != 0) return 1;
        Console.WriteLine($"{tests.Length} pruebas de desinstalación superadas; no se modificó ningún dispositivo.");
        return 0;
    }
}
