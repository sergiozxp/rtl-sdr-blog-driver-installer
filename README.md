# RTL-SDR Blog Driver Installer

Prototipo de instalador sencillo de WinUSB para dongles oficiales RTL-SDR Blog
V3 y V4 en Windows 11 x64.

## Alcance de seguridad

- Reconoce solamente `VID 0BDA / PID 2838`.
- V3 confirmado mediante descripción USB `RTL2838UHIDIR`.
- V4 confirmado mediante descripción USB `Blog V4`.
- Instala WinUSB solamente en `Interface 0` (`MI_00`).
- Rechaza cualquier dispositivo no reconocido.
- Nunca instala controladores en `Interface 1` (`MI_01`).
- Muestra una confirmación explícita antes de modificar el controlador.

## Estado

Proyecto experimental. La primera compilación debe probarse únicamente con los
dongles V3/V4 utilizados para obtener los perfiles de detección.

## Compilación

GitHub Actions compila `wdi-simple.exe` desde el repositorio oficial de
[`libwdi`](https://github.com/pbatard/libwdi) y publica un ZIP para Windows 11
x64. El ejecutable principal utiliza Windows Forms sobre .NET 8.

## Licencias

Este proyecto se distribuye bajo GPL-3.0-or-later. `libwdi` se distribuye bajo
LGPL-3.0-or-later; sus avisos se incluyen en el paquete generado.

## Downloads

Signed releases will be published from this repository. Code signing is provided free of charge by [SignPath Foundation](https://signpath.org/) through SignPath.io.

Development builds are available from the [GitHub Actions](https://github.com/sergiozxp/rtl-sdr-blog-driver-installer/actions) workflow artifacts.
