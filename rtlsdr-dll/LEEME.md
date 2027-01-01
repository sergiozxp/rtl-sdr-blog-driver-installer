# rtlsdr.dll para RTL-SDR Blog V4L, V4 y V3

Biblioteca que usan los programas SDR para manejar el receptor. El **V4L** necesita
esta versión: con una antigua puede no recibir nada aunque WinUSB esté bien instalado.

## Cómo usarla

1. Cierra el programa SDR y abre su carpeta (en SDR++, la que contiene `sdrpp.exe`).
2. Cambia el nombre de `rtlsdr.dll` a `rtlsdr_old.dll`.
3. Copia ahí el `rtlsdr.dll` de la carpeta **x64** (SDR++ y la mayoría) o **x86**
   (programas de 32 bits, como algunas versiones de SDR#).

Para volver atrás, borra la copia y restaura el nombre original.

## Origen y licencia

Archivos sin modificar de la versión V1.4.1 de
[rtlsdrblog/rtl-sdr-blog](https://github.com/rtlsdrblog/rtl-sdr-blog/releases/tag/V1.4.1).
No son obra de este proyecto. Licencia **GPL-2.0-or-later** (ver `COPYING`); el código
fuente correspondiente va en `codigo-fuente-rtl-sdr-blog-1.4.1.zip`.

SHA-256:

- x64: `271b84b41824eadc5d8995c240fea2509bc4eea9162007249bee95461a495863`
- x86: `4f2a92793ef38380a7b8eb4ae39e6d1aa3843b10e84beb91771361ad23497b30`
