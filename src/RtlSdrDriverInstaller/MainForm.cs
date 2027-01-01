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
    private readonly Button _uninstallButton = new();
    private readonly Button _closeButton = new();
    private DetectionResult? _lastDetection;
    private bool _busy;
    private bool _canInstall;
    private bool _canUninstall;

    internal MainForm()
    {
        Text = "Instalador RTL-SDR Blog para Windows 11";
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 10F);
        ClientSize = new Size(960, 680);
        MinimumSize = new Size(760, 540);
        AutoScroll = true;
        StartPosition = FormStartPosition.CenterScreen;

        // Flow rows grow with wrapped text and the Windows display scale.
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 8,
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
            Text = "Instala o desinstala WinUSB en Interface 0 de un RTL-SDR Blog V3, V4 o V4L reconocido."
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
        _uninstallButton.Text = "Desinstalar WinUSB";
        _uninstallButton.Enabled = false;
        _uninstallButton.Click += async (_, _) => await UninstallAsync();
        _closeButton.Text = "Cerrar";
        _closeButton.Click += (_, _) => Close();
        foreach (var button in new[] { _detectButton, _installButton, _uninstallButton, _closeButton })
        {
            button.AutoSize = true;
            button.MinimumSize = new Size(120, 42);
            button.Padding = new Padding(10, 4, 10, 4);
            button.Margin = new Padding(0, 0, 12, 0);
            buttons.Controls.Add(button);
        }
        layout.Controls.Add(buttons, 0, 6);
        var instructions = new Label
        {
            AutoSize = true,
            Dock = DockStyle.Fill,
            BackColor = Color.WhiteSmoke,
            Padding = new Padding(12),
            Margin = new Padding(0, 18, 0, 0),
            Text =
                "1) INSTALAR: conecta un solo RTL-SDR Blog V3, V4 o V4L, pulsa Detectar dispositivo y después Instalar WinUSB. Confirma y mantenlo conectado hasta que termine.\r\n\r\n" +
                "2) DESINSTALAR: deja conectado un solo RTL-SDR Blog V3, V4 o V4L, pulsa Detectar dispositivo y después Desinstalar WinUSB. Confirma y mantenlo conectado hasta que termine.\r\n\r\n" +
                "Cierra tu programa SDR antes de empezar. La operación puede tardar varios minutos; espera sin desconectar el dongle y sin pulsar otros botones."
        };
        layout.Controls.Add(instructions, 0, 7);
        Controls.Add(layout);

        Shown += async (_, _) =>
        {
            FitWindowToContent(initial: true);
            await DetectAsync();
        };
        // Do not leave the driver helper running after closing its parent window.
        FormClosing += (_, e) => { if (_busy) e.Cancel = true; };
    }

    private void FitWindowToContent(bool initial = false)
    {
        var area = Screen.FromControl(this).WorkingArea;
        var scale = DeviceDpi / 96F;
        var maxWidth = Math.Max(1, area.Width - 32);
        var maxHeight = Math.Max(1, area.Height - 32);
        MinimumSize = new Size(Math.Min((int)(760 * scale), maxWidth), Math.Min((int)(540 * scale), maxHeight));
        if (initial)
            Size = new Size(Math.Min((int)(960 * scale), maxWidth), Math.Min((int)(720 * scale), maxHeight));
        PerformLayout();
        var content = Controls[0];
        var neededHeight = content.GetPreferredSize(new Size(ClientSize.Width, 0)).Height + Height - ClientSize.Height + 16;
        Height = Math.Min(maxHeight, Math.Max(Height, neededHeight));
        if (initial)
            Location = new Point(area.Left + (area.Width - Width) / 2, area.Top + (area.Height - Height) / 2);
        else if (Bottom > area.Bottom)
            Top = Math.Max(area.Top, area.Bottom - Height);
        AutoScrollPosition = Point.Empty;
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
        _canUninstall = false;
        if (!result.IsWindows11 || !result.IsX64)
        {
            ShowBlocked("Sistema no compatible", "Este prototipo funciona únicamente en Windows 11 x64.");
        }
        else if (result.ParentCount == 0)
        {
            ShowBlocked("No se encontró un RTL-SDR", "Conecta un solo RTL-SDR Blog V3, V4 o V4L y pulsa Detectar dispositivo.");
        }
        else if (result.IsWholeDeviceTarget)
        {
            _status.ForeColor = Color.DarkGreen;
            _status.Text = $"{DeviceClassifier.DisplayName(result.Model)}: WinUSB ya está instalado";
            _details.Text =
                "Está instalado sobre el dispositivo completo, normalmente por otra herramienta como Zadig.\r\n" +
                "Puede que ya funcione: cierra esta ventana y prueba la recepción en tu programa SDR.\r\n\r\n" +
                "Si no recibe, copia primero la rtlsdr.dll de la carpeta rtlsdr-dll en la de tu programa (ver LEEME.md).\r\n" +
                "Si aun así no recibe: pulsa Desinstalar WinUSB, desconecta y vuelve a conectar el receptor, " +
                "pulsa Detectar dispositivo y después Instalar WinUSB.";
            _canUninstall = true;
        }
        else if (result.ParentCount != 1 || result.InterfaceZeroCount != 1)
        {
            ShowBlocked("Detección ambigua", $"Dispositivos principales: {result.ParentCount}; Interface 0: {result.InterfaceZeroCount}; descripción USB: {result.BusDescription}; controlador: {(string.IsNullOrWhiteSpace(result.ParentService) ? "ninguno" : result.ParentService)}. No se realizarán cambios.");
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
            _canUninstall = !_canInstall;
            if (!_canInstall) _details.Text += "\r\nWinUSB ya está instalado.";
        }
    }

    private async Task UninstallAsync()
    {
        if (_busy || !_canUninstall || _lastDetection is not { } target ||
            !(target.IsSafeTarget || target.IsWholeDeviceTarget)) return;
        var whole = target.IsWholeDeviceTarget;
        var answer = MessageBox.Show(this,
            $"Se retirará el paquete WinUSB de {DeviceClassifier.DisplayName(target.Model)} ({(whole ? "dispositivo completo" : "Interface 0")}).\r\n\r\n" +
            "Cierra primero tu programa SDR. La recepción dejará de funcionar hasta que vuelvas a instalar WinUSB.\r\n\r\n" +
            (whole ? "" : "Interface 1 no se modificará. ") + "Si el paquete está compartido con otro dispositivo, la operación se detendrá.\r\n\r\n¿Deseas desinstalar?",
            "Confirmar desinstalación", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
        if (answer != DialogResult.Yes) return;

        BeginOperation("Desinstalando WinUSB...", "Comprobando el paquete y retirando el controlador. Espere sin desconectar el RTL-SDR.");
        _lastDetection = null;
        try
        {
            var result = await DriverUninstaller.UninstallAsync(target);
            SaveLog(result.Log);
            if (!result.Success)
            {
                ShowBlocked("No se pudo desinstalar WinUSB", "Windows no completó la desinstalación. Cierra el programa SDR y vuelve a detectar el dispositivo. Se guardó el registro técnico.");
                return;
            }
            if (result.RebootRequired)
            {
                ShowBlocked("Reinicio pendiente", "Windows solicita reiniciar para completar la desinstalación. Reinicia el PC y vuelve a abrir el instalador.");
                return;
            }

            SetStage("Verificando desinstalación...", "Consultando el controlador que Windows tiene asociado ahora al dispositivo.");
            for (var attempt = 0; attempt < 3; attempt++)
            {
                await Task.Delay(1500);
                _lastDetection = await UsbDetector.DetectAsync();
                if (whole && _lastDetection.IsSafeTarget)
                {
                    // Windows restored the composite driver, so Interface 0 is visible again.
                    ShowDetection(_lastDetection);
                    return;
                }
                if (!whole && _lastDetection.IsSafeTarget &&
                    string.Equals(_lastDetection.InterfaceZeroInstanceId, target.InterfaceZeroInstanceId, StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(_lastDetection.InterfaceZeroService, "WinUSB", StringComparison.OrdinalIgnoreCase))
                {
                    ShowDetection(_lastDetection);
                    _status.Text = "WinUSB desinstalado";
                    _details.Text += "\r\nPuedes volver a instalarlo con Instalar WinUSB.";
                    return;
                }
            }
            ShowBlocked("Desinstalación pendiente de comprobar",
                "Windows retiró el paquete, pero aún no se confirmó que el V3/V4/V4L seleccionado haya quedado sin WinUSB. Desconéctalo, vuelve a conectarlo y pulsa Detectar dispositivo. Windows puede asociar otro paquete disponible.");
        }
        catch (Exception ex)
        {
            ShowBlocked("No se pudo completar la desinstalación", ex.Message);
        }
        finally
        {
            EndOperation();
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
            MessageBox.Show(this, "WinUSB está instalado y el dispositivo informa un estado correcto. Ya puedes abrir tu programa SDR.\r\n\r\nSi no recibe, sobre todo con un V4L, copia en la carpeta del programa la rtlsdr.dll incluida en la carpeta rtlsdr-dll (ver LEEME.md).",
                "Instalación verificada", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private void BeginOperation(string message, string activity)
    {
        _busy = true;
        _canInstall = false;
        _canUninstall = false;
        _detectButton.Enabled = false;
        _installButton.Enabled = false;
        _uninstallButton.Enabled = false;
        _closeButton.Enabled = false;
        _progress.Visible = true;
        _progress.MarqueeAnimationSpeed = 30;
        _activity.Visible = true;
        Cursor = Cursors.WaitCursor;
        SetStage(message, activity);
        FitWindowToContent();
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
        _uninstallButton.Enabled = _canUninstall;
        _closeButton.Enabled = true;
        FitWindowToContent();
    }

    private void ShowBlocked(string title, string details)
    {
        _status.ForeColor = Color.DarkRed;
        _status.Text = title;
        _details.Text = details;
        _canInstall = false;
        _canUninstall = false;
        _installButton.Enabled = false;
        _uninstallButton.Enabled = false;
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
