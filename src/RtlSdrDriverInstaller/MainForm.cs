using System.Drawing;

namespace RtlSdrDriverInstaller;

internal sealed class MainForm : Form
{
    private readonly Label _status = new();
    private readonly Label _details = new();
    private readonly Button _detectButton = new();
    private readonly Button _installButton = new();
    private DetectionResult? _lastDetection;

    internal MainForm()
    {
        Text = "Instalador RTL-SDR Blog para Windows 11";
        ClientSize = new Size(620, 390);
        MinimumSize = new Size(636, 429);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 10F);

        var title = new Label
        {
            Text = "Controlador RTL-SDR Blog",
            Font = new Font("Segoe UI", 20F, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(28, 24)
        };
        var subtitle = new Label
        {
            Text = "Instala WinUSB exclusivamente en Interface 0 de un V3 o V4 reconocido.",
            AutoSize = true,
            Location = new Point(32, 72)
        };
        _status.SetBounds(32, 118, 550, 34);
        _status.Font = new Font("Segoe UI", 13F, FontStyle.Bold);
        _status.Text = "Conecta un RTL-SDR Blog y pulsa Detectar.";
        _details.SetBounds(32, 160, 550, 110);
        _details.Text = "La aplicación no modificará Interface 1 ni dispositivos desconocidos.";

        _detectButton.Text = "Detectar dispositivo";
        _detectButton.SetBounds(32, 292, 185, 46);
        _detectButton.Click += async (_, _) => await DetectAsync();

        _installButton.Text = "Instalar WinUSB";
        _installButton.SetBounds(235, 292, 185, 46);
        _installButton.Enabled = false;
        _installButton.Click += async (_, _) => await InstallAsync();

        var closeButton = new Button { Text = "Cerrar" };
        closeButton.SetBounds(438, 292, 145, 46);
        closeButton.Click += (_, _) => Close();

        Controls.AddRange([title, subtitle, _status, _details, _detectButton, _installButton, closeButton]);
        Shown += async (_, _) => await DetectAsync();
    }

    private async Task DetectAsync()
    {
        SetBusy(true, "Buscando RTL-SDR conectado...");
        try
        {
            _lastDetection = await UsbDetector.DetectAsync();
            var result = _lastDetection;
            var modelName = DeviceClassifier.DisplayName(result.Model);

            if (!result.IsWindows11 || !result.IsX64)
            {
                ShowBlocked("Sistema no compatible", "Este prototipo funciona únicamente en Windows 11 x64.");
            }
            else if (result.ParentCount == 0)
            {
                ShowBlocked("No se encontró un RTL-SDR", "Conecta un solo RTL-SDR Blog V3 o V4 y vuelve a detectar.");
            }
            else if (result.ParentCount != 1 || result.InterfaceZeroCount != 1)
            {
                ShowBlocked("Detección ambigua", $"Dispositivos principales: {result.ParentCount}; Interface 0: {result.InterfaceZeroCount}. No se realizarán cambios.");
            }
            else if (result.Model == RtlModel.Unknown)
            {
                ShowBlocked("Dispositivo no autorizado", $"Descripción USB: {result.BusDescription}. Este modelo no está en la lista blanca.");
            }
            else
            {
                _status.ForeColor = Color.DarkGreen;
                _status.Text = $"{modelName} detectado";
                _details.Text =
                    $"Descripción USB: {result.BusDescription}\r\n" +
                    $"Destino verificado: VID 0BDA / PID 2838 / Interface 0 (MI_00)\r\n" +
                    $"Controlador actual: {(string.IsNullOrWhiteSpace(result.InterfaceZeroService) ? "ninguno" : result.InterfaceZeroService)}\r\n" +
                    $"Interface 1 detectada: {(result.InterfaceOneCount == 1 ? "sí; permanecerá intacta" : "no")}";
                _installButton.Enabled = !result.InterfaceZeroService.Equals("WinUSB", StringComparison.OrdinalIgnoreCase);
                if (!_installButton.Enabled)
                {
                    _details.Text += "\r\nWinUSB ya está instalado.";
                }
            }
        }
        catch (Exception ex)
        {
            ShowBlocked("Error de detección", ex.Message);
        }
        finally
        {
            _detectButton.Enabled = true;
        }
    }

    private async Task InstallAsync()
    {
        if (_lastDetection is not { IsSafeTarget: true } target)
        {
            MessageBox.Show("El dispositivo ya no cumple las reglas de seguridad. Vuelve a detectarlo.",
                "Instalación bloqueada", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var modelName = DeviceClassifier.DisplayName(target.Model);
        var answer = MessageBox.Show(
            $"Se instalará WinUSB en:\r\n\r\n{modelName}\r\nVID 0BDA / PID 2838 / Interface 0\r\n\r\nInterface 1 no será modificada.\r\n\r\n¿Deseas continuar?",
            "Confirmar instalación", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2);
        if (answer != DialogResult.Yes) return;

        SetBusy(true, "Instalando WinUSB...");
        try
        {
            var (success, log) = await DriverInstaller.InstallAsync(target.Model);
            SaveLog(log);
            if (!success)
            {
                ShowBlocked("No se pudo instalar WinUSB", "Se guardó un informe técnico en la carpeta de registros.");
                return;
            }

            await Task.Delay(1500);
            await DetectAsync();
            MessageBox.Show("La instalación terminó. Se verificó nuevamente el dispositivo.",
                "Proceso terminado", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            SaveLog(ex.ToString());
            ShowBlocked("Error de instalación", "Se guardó un informe técnico en la carpeta de registros.");
        }
        finally
        {
            _detectButton.Enabled = true;
        }
    }

    private void SetBusy(bool busy, string message)
    {
        _status.ForeColor = Color.Black;
        _status.Text = message;
        _detectButton.Enabled = !busy;
        _installButton.Enabled = false;
        Cursor = busy ? Cursors.WaitCursor : Cursors.Default;
    }

    private void ShowBlocked(string title, string details)
    {
        _status.ForeColor = Color.DarkRed;
        _status.Text = title;
        _details.Text = details;
        _installButton.Enabled = false;
        Cursor = Cursors.Default;
    }

    private static void SaveLog(string log)
    {
        var directory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "RTL-SDR-Blog-Driver-Installer", "Logs");
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, $"install-{DateTime.Now:yyyyMMdd-HHmmss}.log"), log);
    }
}

