# Actualizador 2.0 — programas, controladores y Windows

Actualiza desde un solo lugar **programas, controladores, Windows y apps de Microsoft Store**, para usar equipo por
equipo (técnico) o desatendido (scripts, RMM, Intune/SCCM).

| Qué | De dónde sale la versión nueva |
|---|---|
| Programas | winget, páginas oficiales de cada fabricante (Office, navegadores, Adobe, AIMP, 7-Zip, controlador de NVIDIA, GitHub…) y el catálogo `fuentes-oficiales.json`. Si la página oficial publica una versión que winget todavía no tiene, se ubica su instalador y se instala desde acá, verificado (2.0.17); la página se abre sólo si no se puede |
| Controladores | Windows Update, Catálogo de Microsoft Update y herramientas del fabricante del equipo |
| Windows | Windows Update (API del Agente de Windows Update) |
| Microsoft Store | La propia Store (actualiza todas las apps) |

Nada se instala sin verificar: hash SHA-256 publicado, firma Authenticode del mismo editor que el programa instalado y
versión real del archivo después de instalar.

## Uso

**Ventana** (`Actualizador.exe`, siempre como administrador): no busca nada al abrir. «Buscar actualizaciones» (F5) compara todo;
después se marca lo que se quiere («Marcar todo» / «Desmarcar todo», o una por una) y «Actualizar» instala **sólo lo marcado**.
Dos listas: «Disponibles» (lo recomendado y, en violeta, lo opcional) y «Al día y sin verificar». Tema claro u oscuro (o según
Windows). Historial (Ctrl+H), registro paso a paso, opciones, diagnóstico para soporte y exportación a CSV/JSON en «Más».

Lo que no está en ningún catálogo también se intenta comparar: los juegos de Steam (según Steam), los componentes de Windows
(van con Windows Update) y **tus propios programas**, si en Opciones › «Tus programas» indicás la carpeta donde dejás sus
versiones nuevas («RelojMonitor_1.9.0.7z»).

**Limpieza del registro** (2.0.53): las actualizaciones suelen dejar en «Aplicaciones instaladas» la entrada de la versión
anterior, y en el almacén de controladores los paquetes viejos. La casilla «Limpiar el registro al terminar» de la confirmación
(marcada de fábrica) borra lo que dejó lo que se acaba de actualizar; «Más › Limpiar el registro (versiones viejas)…» revisa todo
el equipo y muestra la lista antes de borrar. Así de cada programa y controlador queda sólo la última versión. Se borran sólo
entradas sin nada detrás o que la versión nueva reemplazó (con copia `.reg` en `respaldos-registro`, doble clic para volver a
ponerla) y controladores viejos que ningún dispositivo usa; lo que sigue instalado de verdad sólo se avisa.

**Consola** (`Actualizador.Cli.exe`):

```
Actualizador.Cli buscar --json C:\Inventario\
Actualizador.Cli actualizar --tipos programas,controladores --cerrar-programas
Actualizador.Cli politica
Actualizador.Cli verificar-registro
Actualizador.Cli limpiar-registro --simular        # muestra qué sobra; sin --simular, lo borra (con copia .reg)
Actualizador.Cli actualizar --limpiar-registro
Actualizador.Cli ayuda
```

Códigos de salida: `0` al día / todo instalado · `10` hay pendientes · `3` alguna falló · `4` cancelado ·
`5` bloqueado por la política · `1` argumentos · `2` error.

**Paquetes de Python y Node.js** (2.0.72): los paquetes de pip de las Python instaladas se comparan con PyPI y se actualizan a la
versión más nueva que no rompa los demás (si `pip check` encuentra algo roto, se vuelve atrás); Node.js, a la última de su misma rama
desde nodejs.org. Las Python de otras cuentas del equipo y los entornos de los proyectos de PyCharm (2.0.73) se revisan leyendo sus
archivos, sin ejecutarlos: sus paquetes viejos se muestran con cómo actualizarlos desde esa cuenta o desde el proyecto.

**Revisión programada**: Opciones › «Buscar actualizaciones automáticamente y avisar» (o `Actualizador.Cli programar
semanal --dia viernes --hora 12:30`). Busca sin instalar nada y avisa junto al reloj.

**Actualización automática** (2.0.66): Opciones › «Al iniciar Windows, buscar e instalar solas estas actualizaciones» (Windows,
navegadores web y, desde la 2.0.68, Microsoft Office de todas las versiones en lugar de 7-Zip). Un minuto después de iniciar la sesión avisa junto al reloj que empezó, busca, instala sólo lo elegido (nunca
reinicia ni cierra programas abiertos; con la ventana de Actualizador abierta espera a que se cierre), avisa cómo quedó y recuerda, cada
30 minutos (se puede cambiar), lo que queda por actualizar.

## Empresa

- **Política** por directiva de grupo (`HKLM\SOFTWARE\Policies\Actualizador`) o `%ProgramData%\Actualizador\politica.json`:
  fuentes permitidas, bloqueos, editores aprobados, punto de restauración obligatorio, opciones bloqueadas… → [docs/POLITICAS.md](docs/POLITICAS.md)
- **Trazabilidad**: cada búsqueda e instalación va al Visor de eventos (Aplicación, origen `Actualizador`) y a un
  registro de cambios con HMAC encadenado que detecta borrados o ediciones → [docs/SEGURIDAD.md](docs/SEGURIDAD.md)
- **Instalación verificada**: `Instalar.cmd` comprueba el SHA-256 de cada archivo (y la firma, con `-ExigirFirma`).
- **Configuración sellada** (2.0.60): lo que la ventana (elevada) lee de la carpeta del usuario y decide qué se ejecuta —dónde se publican
  las versiones nuevas, el catálogo de fuentes, las páginas indicadas a mano— sólo vale si lo guardó Actualizador (HMAC con una clave que
  sólo leen los administradores). La política puede fijar `fuenteVersiones` y exigir la firma propia (`exigirFirmaVersiones`) →
  [docs/SEGURIDAD.md](docs/SEGURIDAD.md)

## Compilar

Hace falta el **SDK de .NET 8** sólo en el equipo donde se compila (`winget install Microsoft.DotNet.SDK.8`).
Con el código fuente, `Instalar.cmd` en un equipo sin el SDK baja esa misma versión ya compilada y publicada por GitHub
(verificada con su SHA-256) en vez de pedir el SDK.

```
powershell -ExecutionPolicy Bypass -File build\Build.ps1         # compila y corre las pruebas
powershell -ExecutionPolicy Bypass -File build\Publish.ps1       # publish\Actualizador (con .NET adentro)
powershell -ExecutionPolicy Bypass -File build\Empaquetar.ps1    # dist\Actualizador-2.0.73.7z para los equipos (.zip sin 7-Zip)
Instalar.cmd                                                     # publica (si hace falta) e instala en este equipo
Instalar.cmd /quitar                                             # desinstala (también: Configuración › Aplicaciones, o Más › Desinstalar)
Publicar.cmd                                                     # publica esta versión en GitHub: los equipos se actualizan solos
```

**Actualización automática (2.0.32):** cada versión se publica en GitHub (`federicobangher/actualizador`): sola, cuando llega a `main`
una versión que todavía no está publicada (`.github/workflows/publicar.yml`, desde la 2.0.36), o con `Publicar.cmd` desde una PC. Cada
equipo con la 2.0.32 o posterior la encuentra al abrir Actualizador, la baja, verifica su SHA-256, la instala en silencio y se vuelve a
abrir. La portable también, desde la 2.0.37: copia los archivos nuevos en su carpeta sin tocar «Datos».

**Firma de las versiones (2.0.46):** después de que GitHub publica una versión, `Firmar.cmd` (doble clic, en tu PC) la firma con tu clave,
que nunca sube a GitHub. Desde que el programa trae tu clave pública (`res\claves-de-firma.txt`, compilada adentro), cada equipo se
actualiza solo **únicamente** con versiones firmadas: alguien que entre a la cuenta de GitHub no puede colar una versión falsa. Hasta que
la firmes, la versión nueva sólo se avisa. La primera vez `Firmar.cmd` crea la clave (con contraseña), guarda un respaldo `.pfx` para un
pendrive y sube la clave pública al proyecto.

Firma de código con un certificado comercial (Authenticode): `build\Publish.ps1 -CertificadoHuella <huella>` (o `-Pfx archivo.pfx`).

## Versión portable

Además de la que se instala, una que **no se instala**: para llevar en un pendrive y usar equipo por equipo.

```
Portable.cmd                                                     # dist\Actualizador-2.0.73-portable.7z (o .zip sin 7-Zip)
powershell -ExecutionPolicy Bypass -File build\EmpaquetarPortable.ps1 -CertificadoHuella <huella>   # firmada
```

- `Actualizador.exe` (la ventana), **un solo archivo con .NET 8 adentro**: el equipo no necesita nada instalado. Lo que la hace
  portable es el archivo `Actualizador.portable` que va al lado. Desde la 2.0.39, para que pese lo menos posible, no trae la consola
  (`Actualizador.Cli.exe`, está en la instalada) ni las bibliotecas nativas de WPF (`*_cor3.dll`): unos 63 MB en lugar de 106. Desde
  la 2.0.57 (`build\Recortar`) tampoco lleva lo que el programa nunca carga (WPF, depuración, ensamblados de .NET que no referencia) y va
  sin comprimir por dentro, para que arranque sin descomprimir nada en memoria: 74 MB en el disco; su `.7z` pesa unos 25 MB.
- Guarda todo en la carpeta `Datos` de al lado: las opciones del técnico en `Datos\` y lo de cada equipo (historial,
  ignoradas, registros, diagnósticos) en `Datos\equipos\NOMBRE-DEL-EQUIPO\`. Si ahí no se puede escribir (CD, pendrive
  protegido), usa `%LOCALAPPDATA%\Actualizador` como la instalada.
- Respeta la política de la empresa y deja el registro de cambios y el Visor de eventos en el equipo, como la instalada.
- No se registra en Aplicaciones ni en el menú Inicio (se quita borrando la carpeta) y no programa revisiones automáticas.
- Antes de comprimir, el script abre la ventana armada (`--comprobar-arranque`, sin mostrarla) y comprueba que pida administrador. Detalle en
  `deploy\LEEME-portable.txt` (va como LEEME.txt adentro de la portable).

Arquitectura y decisiones: [docs/ARQUITECTURA.md](docs/ARQUITECTURA.md). Cambios: [CHANGELOG.md](CHANGELOG.md).
