using System.Drawing;

namespace RtlSdrDriverInstaller;

internal sealed class MainForm : Form
{
    private readonly Label _status = new();
    private readonly Label _details = new();
    private readonly Label _activity = new();
    private readonly ProgressBar _progress = new();
    private readonly Button _detectButton = new();
    private readonly Button _installButton = new();
    private readonly Button _closeButton = new();
    private DetectionResult? _lastDetection;
    private bool _busy;
    private bool _canInstall;

    internal MainForm()
    {
        Text = "Instalador RTL-SDR Blog para Windows 11";
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 10F);
        ClientSize = new Size(700, 510);
        MinimumSize = new Size(640, 500);
        AutoScroll = true;
        StartPosition = FormStartPosition.CenterScreen;

        // Flow rows grow with wrapped text and the Windows display scale.
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 7,
            Padding = new Padding(24)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        for (var row = 0; row < layout.RowCount; row++)
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var title = new Label
        {
            Text = "Controlador RTL-SDR Blog",
            Font = new Font("Segoe UI", 18F, FontStyle.Bold)
        };
        var subtitle = new Label
        {
            Text = "Instala WinUSB exclusivamente en Interface 0 de un V3 o V4 reconocido."
        };
        _status.Font = new Font("Segoe UI", 13F, FontStyle.Bold);
        _status.Text = "Conecta un RTL-SDR Blog y pulsa Detectar.";
        _details.Text = "La aplicación no modificará Interface 1 ni dispositivos desconocidos.";

        var labels = new[] { title, subtitle, _status, _details, _activity };
        for (var row = 0; row < labels.Length; row++)
        {
            labels[row].AutoSize = true;
            labels[row].Dock = DockStyle.Fill;
            labels[row].Margin = new Padding(0, 0, 0, 14);
            layout.Controls.Add(labels[row], 0, row);
        }
        _activity.ForeColor = Color.DimGray;
        _activity.Visible = false;

        _progress.Dock = DockStyle.Top;
        _progress.Height = 22;
        _progress.Margin = new Padding(0, 0, 0, 18);
        _progress.Style = ProgressBarStyle.Marquee;
        _progress.MarqueeAnimationSpeed = 0;
        _progress.Visible = false;
        layout.Controls.Add(_progress, 0, 5);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            WrapContents = true,
            Margin = Padding.Empty
        };
        _detectButton.Text = "Detectar dispositivo";
        _detectButton.Click += async (_, _) => await DetectAsync();
        _installButton.Text = "Instalar WinUSB";
        _installButton.Enabled = false;
        _installButton.Click += async (_, _) => await InstallAsync();
        _closeButton.Text = "Cerrar";
        _closeButton.Click += (_, _) => Close();
        foreach (var button in new[] { _detectButton, _installButton, _closeButton })
        {
            button.AutoSize = true;
            button.MinimumSize = new Size(120, 42);
            button.Padding = new Padding(10, 4, 10, 4);
            button.Margin = new Padding(0, 0, 12, 0);
            buttons.Controls.Add(button);
        }
        layout.Controls.Add(buttons, 0, 6);
        Controls.Add(layout);

        Shown += async (_, _) => await DetectAsync();
        // Do not leave the driver helper running after closing its parent window.
        FormClosing += (_, e) => { if (_busy) e.Cancel = true; };
    }

    private async Task DetectAsync()
    {
        if (_busy) return;
        BeginOperation("Buscando RTL-SDR conectado...", "Consultando los dispositivos USB. Espere un momento.");
        _lastDetection = null;
        try
        {
            _lastDetection = await UsbDetector.DetectAsync();
            ShowDetection(_lastDetection);
        }
        catch (Exception ex)
        {
            ShowBlocked("Error de detección", ex.Message);
        }
        finally
        {
            EndOperation();
        }
    }

    private void ShowDetection(DetectionResult result)
    {
        _canInstall = false;
        if (!result.IsWindows11 || !result.IsX64)
        {
            ShowBlocked("Sistema no compatible", "Este prototipo funciona únicamente en Windows 11 x64.");
        }
        else if (result.ParentCount == 0)
        {
            ShowBlocked("No se encontró un RTL-SDR", "Conecta un solo RTL-SDR Blog V3 o V4 y pulsa Detectar dispositivo.");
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
            _status.Text = $"{DeviceClassifier.DisplayName(result.Model)} detectado";
            _details.Text =
                $"Descripción USB: {result.BusDescription}\r\n" +
                "Destino verificado: VID 0BDA / PID 2838 / Interface 0 (MI_00)\r\n" +
                $"Controlador actual: {(string.IsNullOrWhiteSpace(result.InterfaceZeroService) ? "ninguno" : result.InterfaceZeroService)}\r\n" +
                $"Interface 1 detectada: {(result.InterfaceOneCount == 1 ? "sí; permanecerá intacta" : "no")}";
            _canInstall = !result.InterfaceZeroService.Equals("WinUSB", StringComparison.OrdinalIgnoreCase);
            if (!_canInstall) _details.Text += "\r\nWinUSB ya está instalado.";
        }
    }

    private async Task InstallAsync()
    {
        if (_busy) return;
        if (!_canInstall || _lastDetection is not { IsSafeTarget: true } target)
        {
            MessageBox.Show(this, "Vuelve a detectar el dispositivo antes de instalar.",
                "Instalación bloqueada", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var modelName = DeviceClassifier.DisplayName(target.Model);
        var answer = MessageBox.Show(this,
            $"Se instalará WinUSB en:\r\n\r\n{modelName}\r\nVID 0BDA / PID 2838 / Interface 0\r\n\r\nInterface 1 no será modificada.\r\n\r\n¿Deseas continuar?",
            "Confirmar instalación", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2);
        if (answer != DialogResult.Yes) return;

        BeginOperation("Comprobando dispositivo...", "Verificando el dispositivo antes de instalar. No lo desconectes.");
        _lastDetection = null;
        var verified = false;
        try
        {
            var current = await UsbDetector.DetectAsync();
            if (!current.IsSafeTarget || current.Model != target.Model ||
                !current.InterfaceZeroInstanceId.Equals(target.InterfaceZeroInstanceId, StringComparison.OrdinalIgnoreCase))
            {
                ShowBlocked("El dispositivo cambió", "Vuelve a detectar el RTL-SDR. No se inició la instalación.");
                return;
            }

            SetStage("Instalando WinUSB...", "La instalación está en curso. No necesitas pulsar nada. No desconectes el RTL-SDR.");
            var (success, log) = await DriverInstaller.InstallAsync(current.Model);
            SaveLog(log);
            if (!success)
            {
                ShowBlocked("No se pudo instalar WinUSB", "Se guardó un informe técnico en la carpeta de registros.");
                return;
            }

            SetStage("Verificando instalación...", "Esperando a que Windows actualice el dispositivo. No lo desconectes.");
            // A successful helper exit alone does not confirm that WinUSB is active.
            for (var attempt = 0; attempt < 3; attempt++)
            {
                await Task.Delay(1500);
                _lastDetection = await UsbDetector.DetectAsync();
                var result = _lastDetection;
                verified = result.IsSafeTarget && result.Model == target.Model &&
                    result.InterfaceZeroInstanceId.Equals(target.InterfaceZeroInstanceId, StringComparison.OrdinalIgnoreCase) &&
                    result.InterfaceZeroService.Equals("WinUSB", StringComparison.OrdinalIgnoreCase) &&
                    result.InterfaceZeroStatus.Equals("OK", StringComparison.OrdinalIgnoreCase);
                if (verified) break;
            }
            if (verified)
            {
                ShowDetection(_lastDetection!);
                _status.Text = "WinUSB instalado y verificado";
            }
            else
            {
                ShowBlocked("No se pudo confirmar la instalación",
                    "El instalador terminó, pero Windows aún no confirma WinUSB activo en el dispositivo seleccionado. Pulsa Detectar dispositivo para comprobar su estado.");
            }
        }
        catch (Exception ex)
        {
            ShowBlocked("Error de instalación", "Se guardó un informe técnico en la carpeta de registros.");
            SaveLog(ex.ToString());
        }
        finally
        {
            EndOperation();
        }

        if (verified)
        {
            MessageBox.Show(this, "WinUSB está instalado y el dispositivo informa un estado correcto. Ya puedes abrir tu programa SDR.",
                "Instalación verificada", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private void BeginOperation(string message, string activity)
    {
        _busy = true;
        _canInstall = false;
        _detectButton.Enabled = false;
        _installButton.Enabled = false;
        _closeButton.Enabled = false;
        _progress.Visible = true;
        _progress.MarqueeAnimationSpeed = 30;
        _activity.Visible = true;
        Cursor = Cursors.WaitCursor;
        SetStage(message, activity);
    }

    private void SetStage(string message, string activity)
    {
        _status.ForeColor = Color.Black;
        _status.Text = message;
        _activity.Text = activity;
    }

    private void EndOperation()
    {
        _busy = false;
        _progress.MarqueeAnimationSpeed = 0;
        _progress.Visible = false;
        _activity.Visible = false;
        Cursor = Cursors.Default;
        _detectButton.Enabled = true;
        _installButton.Enabled = _canInstall;
        _closeButton.Enabled = true;
    }

    private void ShowBlocked(string title, string details)
    {
        _status.ForeColor = Color.DarkRed;
        _status.Text = title;
        _details.Text = details;
        _canInstall = false;
        _installButton.Enabled = false;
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
