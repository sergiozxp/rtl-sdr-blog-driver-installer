# RTL-SDR Blog Driver Installer

Herramienta comunitaria para instalar y desinstalar **WinUSB** en receptores
**RTL-SDR Blog V3, V4 y V4L**, en **Windows 11 x64 (Intel/AMD)**.

## Descargar para Windows

**[Descargar el instalador para Windows 11 x64 (.zip)](https://github.com/sergiozxp/rtl-sdr-blog-driver-installer/releases/latest/download/RTL-SDR-Blog-Driver-Installer-Windows-x64.zip)**

[Versiones y notas de publicación](https://github.com/sergiozxp/rtl-sdr-blog-driver-installer/releases)

La descarga pública no requiere una cuenta de GitHub. Descarga el ZIP que indica
Windows; los archivos «Source code» contienen el código fuente.

## Preparación

1. Descarga el ZIP y utiliza **Extraer todo** en el Explorador de Windows.
2. Conserva juntos todos los archivos extraídos, incluidos
   `RTL-SDR-Blog-Driver-Installer.exe` y `wdi-simple.exe`.
3. Cierra cualquier programa SDR y conecta **un solo RTL-SDR Blog V3, V4 o V4L**.
4. Ejecuta `RTL-SDR-Blog-Driver-Installer.exe` y acepta el permiso de administrador.

No ejecutes el programa directamente dentro del ZIP.

## Instalar WinUSB

Con el receptor **conectado**, pulsa **Detectar dispositivo**. Comprueba el modelo
detectado, pulsa **Instalar WinUSB** y confirma. Mantén el receptor conectado
hasta que termine la instalación y su verificación. Después puedes abrir tu
programa SDR; para el V4 y el V4L, este también debe contar
con soporte para ese modelo. Si no recibe, copia en la carpeta del programa la
`rtlsdr.dll` incluida en [`rtlsdr-dll`](rtlsdr-dll/LEEME.md).

## Desinstalar WinUSB

Con el receptor **conectado** y el programa SDR cerrado, pulsa **Detectar
dispositivo** y luego **Desinstalar WinUSB**. Confirma y espera sin desconectarlo.
La comprobación y retirada del paquete pueden tardar varios minutos.

La desinstalación automática se limita al paquete creado por este instalador y
comprueba que no esté compartido con otro dispositivo, incluso desconectado.
Si el paquete no cumple esas condiciones, el programa explica por qué no lo retira.
Si Windows solicita reiniciar, el programa lo indica y no reinicia por su cuenta.

Tras desinstalar, debes volver a instalar WinUSB para recibir con el programa SDR.

### Si WinUSB ya estaba instalado con otra herramienta

Herramientas como Zadig pueden instalar WinUSB sobre el dispositivo completo. En ese
caso Windows no muestra Interface 0 y el programa lo indica. Prueba primero la
recepción; si no funciona, pulsa **Desinstalar WinUSB**, reconecta el receptor y
pulsa **Detectar dispositivo** e **Instalar WinUSB**. Aquí se puede retirar un paquete
de otra herramienta, siempre que no lo use ningún otro dispositivo.

## Compatibilidad y estado de las pruebas

- Windows 11 x64; Windows ARM64 y otros sistemas no están validados.
- Detección de V3 mediante `RTL2838UHIDIR`, de V4 mediante `Blog V4`
  y de V4L mediante `Blog V4L`, con
  `VID 0BDA / PID 2838`.
- El programa trabaja únicamente sobre **Interface 0 (`MI_00`)** y conserva
  Interface 1 (`MI_01`). No admite dispositivos desconocidos ni detecciones ambiguas.
- **Administrador de dispositivos:** después de instalar WinUSB es normal que todavía
  aparezca un «Bulk-In, Interface» con advertencia correspondiente a Interface 1
  (`MI_01`). Es la interfaz auxiliar/infrarroja no utilizada y no afecta la recepción
  SDR. **No instales WinUSB ni otro controlador sobre Interface 1.**
- **V3:** instalación, recepción y desinstalación comprobadas por el mantenedor.
- **V4 y V4L:** soportados por el código; la prueba final de instalación, recepción y
  desinstalación en hardware sigue pendiente.
- La compilación incluye pruebas de clasificación y 20 casos de protección de
  la desinstalación. Estas pruebas automáticas no sustituyen las pruebas de hardware.

## Avisos de Windows

Los ejecutables de esta versión **no tienen firma digital de editor**. Windows
puede mostrar «Editor desconocido» y solicitar permisos de administrador.
SmartScreen no bloqueó la prueba realizada con el V3, pero su comportamiento
puede variar entre equipos y versiones. No se garantiza la ausencia de avisos.

## Registros y problemas

Los registros se guardan en:

`%LOCALAPPDATA%\RTL-SDR-Blog-Driver-Installer\Logs`

Puedes [informar de un problema](https://github.com/sergiozxp/rtl-sdr-blog-driver-installer/issues)
indicando el modelo, la versión de Windows, el mensaje observado y el registro
correspondiente, después de revisar cualquier dato personal que pueda contener.

## Código, compilación y licencias

Interfaz en C# / .NET 8 / Windows Forms. GitHub Actions compila `wdi-simple.exe`
desde [libwdi](https://github.com/pbatard/libwdi) y el programa principal para x64.
El proyecto se distribuye bajo **GPL-3.0-or-later**; libwdi, bajo
**LGPL-3.0-or-later**. Los textos de licencia se incluyen en el ZIP.

Las versiones públicas se publican desde una compilación aprobada. `BUILDINFO.txt`
identifica su origen y `SHA256SUMS.txt`, adjunto a cada publicación, permite
comprobar la integridad del ZIP.
