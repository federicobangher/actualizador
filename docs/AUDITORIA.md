# Auditoría completa (2.0.65, 17/12/2026)

Pedida por el usuario («hiciste una auditoría y relevamiento full? — sí, hacelo»). Alcance: el código de la 2.0.64 (5 proyectos, 44 809
líneas sin las pruebas: interfaz 4 365, motor 33 631, base 6 038, consola 571, aviso 204) y los guiones de instalación (864 líneas).

Método:

1. **Analizadores de .NET con todas las reglas** (`AnalysisMode=All`). En el código del programa no quedó ningún hallazgo de
   confiabilidad, seguridad o uso que sea un error: los 14 avisos de recursos y condiciones se revisaron uno por uno (ver «Revisado sin
   cambios»). Las comparaciones de texto sensibles a la configuración regional (CA1310) están todas en las pruebas, ninguna en el programa.
2. **Un mes de registros reales** del equipo del usuario (11/11 al 16/12/2026, 32 días): todos los avisos y errores agrupados por causa,
   y todos los códigos de salida distintos de cero de winget, instaladores y msiexec.
3. **Revisión dirigida** de lo que puede colgar, cerrar o dañar: hilos y avisos de la ventana, esperas, recursos de Windows (GDI,
   identificadores), análisis de datos de internet (JSON, YAML, HTML, expresiones regulares), limpieza del registro, desinstalación y los
   guiones que corren como administrador. La 2.0.64 ya había revisado todos los puntos de cierre del programa y los 33 hilos en segundo plano.

## Hallazgos y arreglos

| # | Gravedad | Hallazgo | Evidencia | Arreglo |
|---|---|---|---|---|
| 1 | Alta | El catálogo de winget nunca se actualizaba antes de buscar (2.0.52), y la reparación de orígenes dañados tampoco andaba | `winget source update --accept-source-agreements --disable-interactivity` → 0x8A150002 («argumentos no válidos») **138 veces** del 01/12 al 16/12 (winget 1.29.380 y 1.30.320); cada búsqueda perdía 3-4 s en el intento y su reintento | `WingetProvider.RunSource`: `--disable-interactivity` y, si no lo acepta, sin opciones; recuerda lo que anduvo |
| 2 | Media | El Catálogo de Microsoft Update limita las consultas | Registro del 16/12 (la 2.0.62 ya anota qué responde): «Too many search requests. Please wait a few minutes» después de 27 consultas en 9 s | `CatalogRules.IsThrottled` → `CatalogHealth.Throttled`: se deja de consultar con la primera respuesta de límite; nota propia. Lo consultado vale 24 h: la búsqueda siguiente completa lo que faltó |
| 3 | Media | Un error repetido en la ventana podía cerrar el programa de golpe | `Program.ShowError` mostraba un aviso por error aunque hubiera otro abierto; el aviso procesa el temporizador (cada 250 ms) y el dibujo, así que un error que se repite ahí abre avisos anidados hasta agotar la pila (sin registro: no se puede atrapar) | Un solo aviso a la vez; el mismo error no se repite durante un minuto (siempre queda en el registro) |
| 4 | Baja | El aviso junto al reloj y la consola no anotaban las excepciones no controladas | Revisión del código | Manejadores que las anotan |
| 5 | Baja | Falsa alarma en cada apertura: «Entorno: se quitaron variables…» | 11 veces del 10/12 al 16/12: `__COMPAT_LAYER` (Windows la pone al abrir como administrador desde el acceso directo) | Se sigue quitando; con sólo capas comunes se anota como información, con su valor |

Hallazgos de la 2.0.64 dentro de la misma revisión (cierres del programa): la versión nueva que se bajaba sola cerraba la ventana en uso;
el instalador cerraba a la fuerza otras ventanas abiertas; tres hilos de la ventana podían terminar el programa con una excepción; Opciones
y los diálogos no liberaban ayudas y fuentes; el registro no decía cómo ni por qué se cerraba el programa (ahora sí, con lo que registra
Windows).

## Revisado sin cambios

- **Hilos de la ventana**: todo acceso a controles desde un hilo pasa por `UiInvoke`/`BeginInvoke` (revisado con un script sobre todos
  los hilos); las listas compartidas con el motor se leen con `lock`.
- **Dibujo**: todos los lápices, pinceles, fuentes y trazados del dibujo se liberan (`using`); las fuentes de la ventana principal se crean
  una sola vez.
- **Esperas**: ninguna espera sin plazo salvo `Join` de hilos que tienen su propio plazo; cada pedido HTTP tiene su plazo
  (`CancellationTokenSource`) y su tope de tamaño; los procesos se esperan con plazo y su salida se vacía con espera acotada.
- **Datos de internet**: JSON con límite de anidamiento (256), YAML con límite de niveles, expresiones regulares con plazo global
  (`REGEX_DEFAULT_MATCH_TIMEOUT`), páginas con tope de tamaño.
- **Limpieza del registro**: sólo claves `…\Uninstall\<una clave>` validadas (`SplitKey`), respaldo `.reg` antes de borrar, y se vuelve a
  comprobar que la versión que queda siga instalada; controladores sólo `oem*.inf` publicados y sin forzar.
- **Guiones como administrador**: carpetas de HKLM (no variables de entorno), borrados con `-LiteralPath`.
- **Analizadores, falsos positivos revisados**: `ProcessRunner` (libera el proceso salvo cuando un hijo retiene la salida, a propósito);
  `Http.WatchedStream` (la respuesta la libera el `using` de quien llama); `WingetDirect` (`using`); la condición de Windows Update que
  «siempre es verdadera» cambia en el bucle; el semáforo de `UpdateManager` **no** se debe liberar (lo siguen usando los proveedores
  abandonados por tiempo); SHA-1 sólo donde el fabricante no publica otra cosa (Catálogo de Microsoft Update, install4j), además de la
  firma digital.

## Pendiente o fuera del programa

- **El cierre en la otra computadora**: desde la 2.0.64 queda anotado por qué se cierra; hace falta el diagnóstico de esa computadora
  (Más › Generar diagnóstico) después de que vuelva a pasar.
- **Límite de la API de GitHub** (60 consultas por hora por dirección de internet, sin cuenta): con varios equipos detrás de la misma
  conexión, a veces no se puede leer el SHA-256 publicado de 7-Zip o la versión de Cura y Mullvad (16, 5 y 6 veces en el mes). Las
  versiones se guardan 30 minutos y, si GitHub limita, se usa lo guardado hasta 3 días; los SHA-256 no se guardan, a propósito.
- **Firma propia**: `res\claves-de-firma.txt` sigue vacío; hasta ejecutar `Firmar.cmd` una vez, una cuenta de GitHub comprometida
  llegaría sola a todos los equipos.

# Auditoría de Actualizador (2.0.60, 10/12/2026)

Alcance: el código completo de la 2.0.59 (5 proyectos, unas 43 000 líneas sin las pruebas), los guiones de instalación y publicación y el
trabajo de GitHub, con foco en uso empresarial. Línea base: compila sin advertencias y pasan las 5084 pruebas; analizadores de .NET con
todas las reglas (sin hallazgos nuevos respecto de la auditoría de la 2.0.23).

## Seguridad

Hilo común: la ventana es `requireAdministrator`, pero lee de `%LOCALAPPDATA%\Actualizador` (o `Datos` en la portable), que puede escribir
cualquier proceso de la misma cuenta SIN elevar. Todo lo que de ahí decide qué se ejecuta elevado es un camino de escalada de privilegios.

| # | Gravedad | Riesgo | Arreglo |
|---|---|---|---|
| 1 | Crítica | `version_nueva.json`: con `archivo` = entrega de OTRO proyecto de GitHub y su `sha256`, al abrir Actualizador la bajaba, «verificaba» contra ese mismo SHA-256 e instalaba (con `res\claves-de-firma.txt` vacío no hay firma propia que lo frene) | Lo guardado sólo avisa (`Result.FromCache`); `SelfInstall.Stage` vuelve a consultar y exige `SelfUpdate.AssetBelongsTo` |
| 2 | Crítica | `opciones.json` → `fuenteVersiones`: un proyecto propio de GitHub y la ventana se «actualizaba» con él | `SettingsSeal` (HMAC-SHA256, clave sólo de administradores): sin sello válido, ese valor y `catalogoFuentes` se descartan y se avisa |
| 3 | Alta | `fuentes.json` → página «oficial» de un programa sin firma → instalador sin firma ejecutado como administrador (`UnsignedSiteVerdict`) | Sin sello, `VendorProvider.UntrustedPageVerdict` lo rechaza como administrador (con firma, lo de siempre) |
| 4 | Alta | Consultas guardadas en `%LOCALAPPDATA%\…\cache`: búsqueda de winget → otro paquete; Catálogo de Microsoft Update → otro controlador (p. ej. uno firmado pero vulnerable) | Elevado, `C:\Windows\Temp\Actualizador-consultas` con `ProtectedMachineDirectory` (como GitHub en la 2.0.50) |
| 5 | Media | `fuentes-oficiales.json` sin control: interruptores con valores a un instalador firmado (`/LOADINF=`, `TRANSFORMS=`) | Sin sello ni Program Files: `SourceCatalog.IsPlainSwitches` |
| 6 | Alta | Variables de la cuenta (`HKCU\Environment`) heredadas por lo que se abre elevado: `COR_PROFILER` en el PowerShell del desinstalador (ShellExecute, sin entorno propio) y del guion de la actualización sola (`SelfInstall.Launch` no limpiaba el entorno); `%ProgramFiles%` en instaladores | `ProcessRunner.SanitizeCurrentProcessEnvironment` al arrancar elevado; `SanitizeEnvironment` fija también Program Files / ProgramData de HKLM; `Launch` lo usa; `StartupHookSupport=false` |
| 7 | Alta | `Install-Actualizador.ps1` (elevado): `$env:ProgramFiles`/`$env:ProgramData`/`$env:PUBLIC` redefinibles por el usuario; respaldo `.reg` en `%TEMP%` que se importaba como administrador al volver atrás | Carpetas de HKLM (`Get-CarpetaSistema`, vista de 64 bits); respaldo en memoria (`Get-/Set-ValoresClave`) |
| 8 | Baja | `SelfInstall.PreviousFailure` leía y mostraba la última línea de cualquier archivo que dijera la memoria del equipo | `IsOwnLog` |
| 9 | Proceso | Sin claves de firma propia, una cuenta de GitHub comprometida llega sola a todos los equipos | Se anota al abrir; política `exigirFirmaVersiones`; recomendación: ejecutar `Firmar.cmd` una vez |

Límite que no se puede cerrar desde el programa: un proceso del mismo administrador puede definir `CORECLR_PROFILER` antes de que se abra la
ventana (el runtime lo lee antes del código propio). Se documenta la recomendación de cuentas estándar para los usuarios (docs/SEGURIDAD.md).

## Errores

| # | Síntoma | Causa | Arreglo |
|---|---|---|---|
| 1 | La revisión programada nunca decía que había una versión nueva de Actualizador | `Actualizador.Aviso` pasaba la opción tal cual (vacía) a `SelfUpdate.CheckIfDue`, que con una fuente vacía no consulta; la ventana usa `EffectiveSource` desde la 2.0.32 | `EffectiveSource` también en el aviso |

## Revisado sin cambios

Descargas (`Http.Send`: cada salto validado, HTTPS, tamaños acotados), descompresión de entregas (rutas, «:», tamaño), carpetas privadas de
descarga, verificación de firmas (`CheckSignature`: firmante de lo instalado sólo desde lugares que no escribe un usuario común), firma
propia (`VersionSignature`: RSA ≥ 3072, el texto firmado ata archivo, versión y SHA-256), política (`AclGuard`), registro de cambios con
HMAC encadenado, limpieza del registro (sólo claves `…\Uninstall\<clave>` con respaldo y `pnputil` sin forzar), tarea programada (XML
escapado, `LeastPrivilege`), funciones nativas sólo de System32, `ProcessRunner` (plazos, árbol de procesos, salida acotada), trabajo de
GitHub (acciones fijadas por commit, `persist-credentials: false`). Rendimiento: las ~200 expresiones compiladas cuestan unos 50 ms al
arrancar; no se justifica cambiarlas.

Pendiente (requiere Windows): ejecutar la suite en Windows (`build\Build.ps1`) y el análisis de sintaxis de los .ps1 con Windows
PowerShell 5.1 (lo hace el trabajo de GitHub antes de publicar).

---

# Auditoría de Actualizador (2.0.50, 28/11/2026)

Alcance: todo lo cambiado desde la auditoría de la 2.0.44 (2.0.45 a 2.0.50) y el diagnóstico del 28/11/2026 21:21 (Pc1).

## Errores (relevamiento)

| # | Síntoma | Causa | Arreglo |
|---|---|---|---|
| 1 | Logi Options+ 2.9 → 3.0 falla 6 veces: «el instalador es de tipo portable, que sólo puede instalar winget» | El manifiesto de winget de la 3.0.1024647 dice «portable» pero publica el instalador oficial con «Silent: /quiet» | Un «portable» .exe con interruptores de instalación se trata como instalador; con el mismo ProductCode que lo instalado se actualiza encima, sin desinstalar |
| 2 | «GitHub limitó las consultas»: Cura sin comparar, 7-Zip sin su SHA-256 | 60 consultas por hora sin cuenta, por IP, compartidas por los equipos de la red | Consultas de versiones guardadas 30 min, y hasta 3 días si GitHub responde que se pasó el límite; lo que verifica descargas nunca se guarda |
| 3 | La fila de Actualizador decía «se instala con el Instalar.cmd» | Texto anterior a la actualización sola (2.0.32) | Dice que se actualiza solo desde GitHub |
| 4 | «winget no pudo descargarlo» al fallar la descarga de la actualización encima | Mensaje pensado para otro caso | Mensaje propio |

Revisado sin cambios: las 52 filas sin verificar (componentes, juegos, programas sin fuente de versiones; todas con su motivo); la fila
de Logi Options+ sigue en «Disponibles» con la falla (2.0.49); sin excepciones del programa en los registros del día.

## Seguridad

| # | Riesgo | Arreglo |
|---|---|---|
| 1 | Las consultas guardadas de GitHub (de donde salen las direcciones de descarga, p. ej. de Cura) en %LOCALAPPDATA%: un proceso SIN elevar de la misma cuenta podía cambiarlas y el Actualizador elevado las usaba | Elevado, se guardan sólo en C:\Windows\Temp\Actualizador-github con permisos exclusivos de SYSTEM y Administradores; si la carpeta existe con otro dueño o permisos, no se guarda ni se lee nada |
| 2 | Que lo guardado sirva para verificar una descarga | Nunca se guarda releases/tags/… (SHA-256 de 7-Zip) ni el catálogo de winget |

Diseño revisado sin cambios: cookies por pedido en las redirecciones (2.0.45, cada cookie para su dominio, sólo durante ese pedido);
`winget download` (2.0.45: carpeta privada, se usa sólo el archivo con el SHA-256 del catálogo); firma propia de las versiones (2.0.46);
servidores que no responden (2.0.47: sólo acorta esperas, nunca esconde una falla); `--custom "ALLUSERS=1"` (2.0.48: texto fijo);
desinstalación silenciosa de Logi (texto fijo); lo que falló sigue en «Disponibles» (2.0.49: el historial sólo puede agregar filas
pendientes, no instalar nada); actualización encima de Logi (2.0.50: instalador oficial del manifiesto, SHA-256 del catálogo, tipo de
archivo y firma no revocada, como cualquier vía directa).

---

# Auditoría de Actualizador (2.0.44, 26/11/2026)

Alcance: lo nuevo desde la auditoría de la 2.0.41 (aprovisionamiento para todos de la 2.0.42, red de seguridad de «Disponibles» de la
2.0.42/2.0.43), lo que cambia en esta versión y la publicación automática en GitHub. Base: el diagnóstico del 26/11/2026 (registros del
06/11 al 26/11).

## Errores (relevamiento)

| # | Síntoma | Causa | Arreglo |
|---|---|---|---|
| 1 | Epic Online Services 5.4.0 → 5.8.0: «Falló la instalación … el manifiesto no indica cómo instalarlo en silencio» | Paquete nuevo de otra tecnología (ZIP con un .exe, sin interruptores); la reinstalación verificada sólo sabía hacerlo en silencio | Si el instalador no tiene modo silencioso, la misma vía con su ventana (con alguien frente a la pantalla y si la política lo permite); la anterior se desinstala en silencio |
| 2 | `Instalar.cmd` (código fuente) en un equipo sin SDK: «Instalá el SDK de .NET 8 x64 … y volvé a ejecutar» | Instalar desde el código siempre compilaba; además, «winget» no estaba en el PATH de la ventana elevada y ni se ofrecía instalar el SDK | Sin SDK se baja la misma versión ya publicada por GitHub, verificada; winget se busca también en el alias de la cuenta y en App Installer |
| 3 | «Kingston SSD Manager version 1.1.2.6» «Al día — Coincide con la última versión publicada en winget» junto a la 1.5.6.5 del mismo paquete | `winget list` no da versión disponible para la copia anterior y se tomaba la instalada como «la última» | La fila dice con qué copia más nueva convive (sigue «Al día»: ni winget ni Vigía la ofrecen) |

Visto en los registros y sin cambios: «COM … DISP_E_TYPEMISMATCH» (fabricante del equipo y Centro de seguridad) dejó de aparecer después
del 21/11 (ya arreglado); «api.github.com respondió 403 rate limit exceeded» el 23/11 (muchas búsquedas seguidas): la versión nueva de
Actualizador ya no usa la API (2.0.34) y el contraste con GitHub guarda lo consultado (1 a 13 consultas por búsqueda); el día del
diagnóstico no hubo ninguno.

## Seguridad

| # | Riesgo | Causa | Arreglo |
|---|---|---|---|
| 1 | Escalada/movimiento lateral: el Actualizador elevado aprovisionaba para TODAS las cuentas una app que podía haber registrado un usuario | `Get-AppxPackage -AllUsers -Name <paquete>` sin mirar el origen: una copia en modo desarrollador o firmada por el usuario con ese nombre servía | Sólo `SignatureKind` «Store» o «System» y nunca `IsDevelopmentMode` |
| 2 | Cadena de suministro: el trabajo que publica versiones usaba `actions/checkout@v4` y `actions/setup-dotnet@v4` | Una etiqueta se puede mover a otro código; el trabajo tiene `contents: write` | Fijadas por commit (los de «v4» al 26/11/2026); `persist-credentials: false` |
| 3 | Un error de sintaxis en un guion de PowerShell 5.1 se descubría en el equipo del técnico | Ninguna revisión de los .ps1 antes de publicar | Paso que analiza todos los .ps1 con el analizador de Windows PowerShell 5.1 |

Diseño revisado de lo nuevo:
- **Descarga de la versión publicada (`Get-EntregaPublicada`, corre elevada):** sólo `https://github.com/<repo>/releases/download/`, versión y
  repositorio validados con expresiones estrictas antes de armar la dirección; SHA-256 publicado; entradas del .zip revisadas antes de
  descomprimir (`..`, rutas absolutas, `:`); versión del ejecutable; cada archivo contra `SHA256SUMS.txt` (y `Install-Actualizador.ps1`
  lo repite antes de copiar); carpeta temporal con nombre aleatorio, borrada siempre. No se usa si se pidió firmar con un certificado.
- **Instalador con ventana:** misma verificación que en silencio (SHA-256 del catálogo, tipo de archivo, firma no revocada); sólo con alguien
  frente a la pantalla y con `permitirInstaladoresConVentana`; la desinstalación de la versión anterior sigue en silencio y con el programa
  abierto no se toca nada.

Resuelto en la 2.0.46 (firma propia con `Firmar.cmd`, ver docs/SEGURIDAD.md), activo desde la primera versión que traiga la clave pública. Era: el SHA-256 de cada entrega se publica en el mismo lugar que la entrega (GitHub). Protege de descargas
dañadas o cortadas, no de alguien que controle la cuenta de GitHub; la defensa es firmar con un certificado de firma de código
(`build\Sign.ps1`, `-CertificadoHuella`) y exigir la firma (`Instalar.cmd -ExigirFirma`). Lo mismo vale para la actualización sola.

---

# Auditoría de Actualizador (2.0.41, 24/11/2026)

| # | Síntoma / riesgo | Causa | Arreglo |
|---|---|---|---|
| 1 | Tor Browser 16.0.1 → 16.0.3: «Actualizar» abría www.torproject.org | Estaba en el catálogo sólo para comparar (portable, sin instalador registrado) | Se instala solo: instalador oficial con SHA-256 publicado y firma de The Tor Project, en silencio en la misma carpeta, conservando `Browser\TorBrowser\Data`; vuelve atrás si algo falla; como el usuario si la carpeta es suya |
| 2 | Escalada local: la entrada de «Aplicaciones» podía apuntar a un powershell.exe del usuario | `Install-Actualizador.ps1` (elevado) armaba `UninstallString` con `$env:SystemRoot`, que el usuario puede redefinir en su cuenta | `[Environment]::SystemDirectory` |
| 3 | Escalada local: el borrado al reiniciar (RunOnce, HKLM) y el PowerShell del desinstalador | Ídem, en `Uninstall-Actualizador.ps1` | Ídem |
| 4 | «Desinstalar Actualizador» desde la ventana elevada ejecutaba `%SystemRoot%\…\powershell.exe` | `GetEnvironmentVariable("SystemRoot")` | `SafePaths.Windows` (derivado de la carpeta de sistema) |
| 5 | Guiones de la actualización sola (corren elevados): `chcp` por nombre y `cd /d "%SystemRoot%\System32"` antes de abrir Actualizador | Actualizador quedaba abierto como administrador con la carpeta de trabajo que eligiera el usuario | `chcp.com` y System32 por ruta completa |
| 6 | Opciones › «Abrir la carpeta»: `Process.Start("explorer.exe", …)` elevado | Nombre suelto (se busca primero en la carpeta del programa: en la portable la escribe un usuario común) y Explorador como administrador | `ProcessRunner.OpenForUser` (ruta completa, sin elevar) |

Revisado sin cambios: descargas (HTTPS y dominio en cada redirección, respuestas de texto limitadas a 16 MB), descompresión de .zip
(rutas que salen de la carpeta rechazadas; dependencias de winget con nombre plano y SHA-256), carpetas privadas de descarga (dueño
Administradores, sin herencia, sin enlaces), lanzamientos de procesos (todos por ruta completa) y variables de entorno leídas.
Pendiente conocido: `Instalar.cmd`, `Portable.cmd` y `Publicar.cmd` usan `%SystemRoot%` (los ejecuta a mano el técnico; cmd no tiene otra
forma confiable de ubicar System32 y cada elevación pasa por el aviso de UAC).

---

# Auditoría de Actualizador (2.0.24, 21/11/2026)

| # | Síntoma | Causa | Arreglo |
|---|---|---|---|
| 1 | pc2/pc3/pc4: Vigía lista paquetes que el Actualizador no muestra | Regla de la 2.0.22 (copias viejas de marcos «al día») y filas del servicio ocultas cuando el usuario tenía su propia actualización del mismo paquete | Todo lo que ve winget como servicio aparece, con el nombre de Vigía; un paquete por cuenta puede tener dos filas (la tuya y la del servicio) |
| 2 | Outlook y Teams como opcionales | Se marcaban sólo si el usuario los tenía | Como servicio, todo marcado |
| 3 | «AMD PCI · Falló · Windows no lo aplicó» | Se informaba como falla una decisión de Windows | «Al día» con la explicación, y no se vuelve a ofrecer |

---

# Auditoría de Actualizador (2.0.23, 21/11/2026)

## Errores encontrados

| # | Síntoma | Causa | Arreglo |
|---|---|---|---|
| 1 | Las actualizaciones «como servicio» que salían bien quedaban en rojo; una búsqueda sin novedades repetía la consulta con `--scope machine` | `echo %ERRORLEVEL%> archivo`: con el código 0, cmd lee `0>` como redirección de la entrada; el código se leía -1 | `>archivo echo %ERRORLEVEL%`; prueba que revisa el guion con los códigos 0–9 |
| 2 | Con winget terminado bien y la versión vieja todavía listada, se reinstalaba por la vía directa | Se confirmaba sólo por la lista | Terminó bien = actualizada (con la explicación); reiniciar para terminar = actualizada, requiere reinicio |

## Revisión con los analizadores de .NET (todas las reglas, motor y base)

| Regla | Resultado |
|---|---|
| CA2000 (objetos sin liberar) | `ProcessRunner`: el proceso y los eventos se liberan en `finally`, salvo cuando un hijo sigue usando la salida (a propósito: cerrarla haría fallar el hilo lector). `Semaphore` de la búsqueda: vive lo que dura la búsqueda. Sin fugas reales. |
| CA1508 (código muerto) | Falsos positivos: `aborted` y `abortReason` los cambia el hilo que lee la salida; el criterio de Windows Update cambia dentro del bucle. |
| CA1806 (resultado sin usar) | `MsiCloseHandle` y `GetWindowThreadProcessId`: el resultado no cambia nada. |
| CA5350 (SHA-1) | Sólo para comparar con lo que publica TLauncher (starter4j) y el Catálogo de Microsoft Update, que no publican otro: nunca como única verificación de algo que se ejecuta como administrador. |
| CA5386 (TLS fijo) | A propósito: en Windows 7/8.1 con .NET Framework hay que pedir TLS 1.2 explícitamente; en .NET 8 decide el sistema. |
| CA1309/CA1310 (comparaciones según el idioma) | Sólo para ordenar nombres en pantalla (está bien que sea según el idioma). Las comparaciones de identificadores, rutas y versiones son ordinales. |

## Optimización

Lo de la 2.0.21 (modo liviano, búsquedas guardadas 3 días, prioridad baja, ventana quieta sin nada en curso) más, en esta versión, un
proceso de winget menos por búsqueda (el error 1 hacía repetir la consulta del equipo).

---

# Auditoría de Actualizador (2.0.22, 21/11/2026)

| # | Síntoma (pc7) | Causa | Arreglo |
|---|---|---|---|
| 1 | WindowsAppRuntime 1.4/1.5/1.6 «winget no encontró el paquete instalado» | Como servicio se instalaba con `--scope machine` (paquetes aprovisionados), pero el paquete está en lo que ve SYSTEM | Primero tal cual se vio (sin `--scope`), después `--scope machine` |
| 2 | «…y su manifiesto no publica un paquete MSIX para x64» | El respaldo sólo aprovisionaba `.msix`; Windows App Runtime se publica con un instalador `.exe` | Instalador oficial del manifiesto, con su SHA-256 y `--quiet` |
| 3 | Marcos viejos ofrecidos aunque el usuario tenga la versión nueva | Un marco convive en varias versiones; la vieja es un resto | «Al día» con la explicación |
| 4 | Roblox «terminó (código 0) pero sigue la 0.740» | Sólo se miraba una carpeta, y el instalador como usuario no toca un Roblox instalado en Program Files | Todas sus carpetas; como administrador si está en Program Files; segundo intento con su ventana |

---

# Auditoría de Actualizador (2.0.21, 21/11/2026)

| # | Síntoma | Causa | Arreglo |
|---|---|---|---|
| 1 | pc6: Vigía «3 programas con versión nueva» (Outlook, Teams, PDF24), Actualizador «Nada para actualizar» | Vigía consulta winget como SYSTEM; la 2.0.20 consultaba `--scope machine`, que en ese equipo no mostró lo mismo | winget como SYSTEM (tarea programada de una vez), instalación y confirmación en ese mismo contexto; `--scope machine` queda de respaldo |
| 2 | pc7: Roblox «terminó (código 0)» y sigue la 0.740 | El instalador se reabre a sí mismo y el primer proceso termina al instante | Se espera a la versión nueva, al «SUCCESS» de su registro o a que no quede ningún instalador abierto |
| 3 | Consumo en equipos viejos | Tres procesos de winget juntos, cuatro búsquedas por nombre a la vez (35 procesos en pc6), seis consultas web a la vez, búsquedas guardadas sólo 12 h | Modo liviano automático (≤ 4 procesadores o < 6 GB), búsquedas guardadas 3 días, hilos con prioridad baja, ventana quieta sin nada en curso |

---

# Auditoría de Actualizador (2.0.20, 21/11/2026)

Fuentes: las dos capturas del usuario (la consola de Vigía con 5 paquetes que el Actualizador no mostraba, y Roblox «Falló la
instalación»), y los registros, el historial y el diagnóstico reales de un equipo con Windows 11 26H2 (del 06/11 al 21/11/2026).

## 1. Lo que se encontró

| # | Síntoma | Causa | Arreglo |
|---|---|---|---|
| 1 | **Ningún controlador en la lista, nunca** (0 filas de controladores en todo el historial; «Fabricante del equipo» y «Centro de seguridad: COM 0x80020005» en cada búsqueda, 32 veces) | Las llamadas COM a WMI pasaban `null` en los parámetros opcionales (VT_EMPTY); WMI no lo convierte a objeto y responde DISP_E_TYPEMISMATCH. El error quedaba en `ctx.DriversError` sin mostrarse | Parámetros omitidos con `Missing.Value` (como VBScript); si COM falla igual, `Get-CimInstance` de PowerShell; si tampoco, la búsqueda lo dice |
| 2 | VCLibs, Windows App Runtime 1.4/1.5/1.6 y Teams con versión nueva en Vigía, no en el Actualizador | Vigía corre winget como servicio y ve los paquetes aprovisionados; `winget upgrade` del usuario no | `winget upgrade --scope machine` en paralelo; instalación con `--scope machine` y, si winget no puede (Windows < 24H2), el paquete oficial aprovisionado con su SHA-256 |
| 3 | Roblox «Desconocida → 0.747 · winget no tiene una actualización aplicable» | El paquete de winget pasó de «exe» a «portable»; Roblox no registra versión | Versión de `RobloxPlayerBeta.exe`; instalador oficial (setup.rbxcdn.com, SHA-256 y firma de Roblox) como el usuario |
| 4 | Claude «Falló: no cambió nada» con la última ya abierta | Squirrel: la entrada de «Aplicaciones» quedó en 6.6395.0.0; la versión real está en la carpeta «app-6.28899.2» | Esa carpeta es la versión del producto: «Al día» con la explicación |
| 5 | Ollama «Se abrió su página (ollama.com)» | Instalado sólo para el usuario y la ventana como administrador: no se instalaba «por seguridad» | El instalador verificado se ejecuta como el usuario, sin elevar (no hay nada que ganar) |
| 6 | «Descarga de hasta 90,5 GB» | Desde 24H2 Windows informa la suma de todos los archivos de la acumulativa | Más de 10 GB: el mínimo informado o «según lo que le falte» |
| 7 | La acumulativa de seguridad (26300.9974) falló con 0x800F081F y la preliminar (26300.10075) se instaló después | Se instalaban en el orden de la lista; la fila decía sólo «Error (0x800F081F)» | La más nueva primero, la anterior queda «incluida»; los errores comunes dicen qué hacer (DISM, sfc, espacio) |

## 2. Por qué no se vio antes

- **WMI (1)**: las pruebas corren en Linux, sin COM, y simulaban las filas de WMI ya leídas. Ninguna prueba ejercitaba la llamada
  real, y la falla quedaba en una propiedad que nadie mostraba. Cambio de proceso: lo que no se puede leer se dice en las notas de
  la búsqueda; y la consulta tiene una segunda vía (PowerShell) con su propio registro («la consulta se hizo con PowerShell»).
- **Aprovisionados (2)**: el Actualizador nunca miró el alcance «equipo» de los paquetes MSIX; se notó al comparar con Vigía.
- **Roblox (3)**: el cambio de tipo del paquete en winget-pkgs es de las últimas semanas.

## 3. Lo que se revisó y está bien

La cadena de confianza de lo que se ejecuta (HTTPS en cada salto, SHA-256, firma del mismo editor, nunca una versión más vieja,
archivo bloqueado entre la verificación y la ejecución, carpeta privada de descargas) se mantiene. Lo nuevo la respeta:

| Nuevo | Control |
|---|---|
| Como el usuario | Mismo SHA-256 y misma firma que antes; se ejecuta la copia de lo ya verificado, sin elevar. Sólo si el programa es del usuario actual y está en una carpeta suya |
| Aprovisionar | Paquete del manifiesto de winget-pkgs, sólo HTTPS y con su SHA-256; Windows exige la firma de Microsoft |
| Roblox | Sólo `https://*.rbxcdn.com/…-RobloxPlayerInstaller.exe`, SHA-256 del catálogo, firma válida de Roblox Corporation |
| PowerShell para WMI | La consulta va entre comillas simples de PowerShell (las comillas internas duplicadas); sólo consultas `SELECT prop, … FROM Clase` |

## 4. Pendiente (requiere Windows)

- Que WMI responda con los parámetros omitidos (si no, el registro dirá que se usó PowerShell).
- `winget upgrade --scope machine` sobre los paquetes aprovisionados del equipo de la captura.
- El instalador de Roblox con `-install -silent` (los interruptores del manifiesto oficial mientras fue «exe»).
- La carpeta «app-…» de Claude (se supone Squirrel por su `ProductCode: AnthropicClaude`).

---

# Auditoría de Actualizador (2.0.18, 15/11/2026)

## 1. Por qué la 2.0.17 «seguía haciendo lo mismo»

| | |
|---|---|
| Síntoma | CrystalDiskInfo 9.9.4 → 9.9.5: «Pendiente: Se abrió su página (crystalmark.info)», fila opcional. |
| Causa | El instalador nunca se encontraba: **SourceForge responde una página (JavaScript) a todo User-Agent de navegador**, y Actualizador se presentaba como `Mozilla/5.0 (compatible; Actualizador…)`. El botón de crystalmark.info pasa por una página «Redirecting…» con un enlace `…/CrystalDiskInfo9_9_5.exe/download` que no se reconocía como instalador. |
| Por qué las pruebas no lo vieron | Simulaban que esos servidores redirigen al archivo. Se escribió la simulación según lo que se suponía, no según lo que hacen. |
| Arreglo | User-Agent de herramienta de descargas para SourceForge; páginas intermedias (botón, JavaScript, espejo de SourceForge); segunda búsqueda al tocar «Actualizar»; la fila dice el motivo si igual abre la página. |
| Cambio de proceso | Las simulaciones nuevas reproducen el comportamiento documentado de cada servidor (según el User-Agent). Cada vez que algo «no se puede instalar solo», la fila guarda y muestra el motivo: un error así se diagnostica con una captura. |

## 2. Lo que se revisó

### Cadena de confianza de lo que se ejecuta como administrador

| Control | Estado |
|---|---|
| HTTPS en cada salto de redirección, puerto estándar, sin IPs ni nombres locales | Correcto (`Http.Send`, `SiteVersions.IsSecureDownload`) |
| Firma Authenticode válida, no revocada, del mismo editor que lo instalado | Correcto; elevado, no se toman como referencia carpetas que pueda escribir un usuario común |
| SHA-256 del catálogo (winget, GitHub, fabricante) | Correcto; el de winget-pkgs sólo para la misma versión |
| Sin firma (el autor no firma) | Sólo si lo instalado tampoco tiene firma (comprobado), mismo producto y exactamente la versión publicada; apagable por política |
| Nunca una versión anterior a la instalada | Correcto (instalador, winget y página oficial) |
| Archivo bloqueado entre la verificación y la ejecución | Correcto (se mantiene abierto hasta que arranca el instalador) |
| Carpeta privada de descargas (elevado: `C:\Windows\Temp`, dueño Administradores, sin herencia) | Correcto |
| Páginas abiertas con el navegador del usuario, sin elevar (`explorer.exe`) | Correcto; sólo `http/https` validados |
| Tamaño máximo de descarga (2 GB) y de respuesta de texto (16 MB) | Correcto |

### Datos de internet (páginas, JSON, YAML)

| Riesgo | Antes | 2.0.18 |
|---|---|---|
| Expresiones regulares sobre páginas de hasta 4 MB sin tiempo máximo (ReDoS) | Una página armada a propósito podía trabar la búsqueda | **2 s por expresión en todo el proceso** (`AppInfo.HardenProcess`, primera línea de cada ejecutable) |
| JSON anidado | Tope de 256 niveles | Sin cambios |
| YAML (manifiestos de winget-pkgs) sin tope de anidamiento ni tamaño | Miles de niveles agotaban la pila (el proceso se cierra sin aviso) | **Tope de 64 niveles y 2 MB** |

### Velocidad (2.0.17, se mantiene)

Microsoft Store sin novedades: menos de 1 minuto (antes, siempre 4) y en paralelo con lo demás; confirmación después de instalar: 20 s
como mucho (antes, 90 s con el instalador oficial y más de un minuto con winget).

## 3. ¿Reescribir desde cero?

No conviene, y no habría evitado este error.

- La estructura ya es la correcta: `Core` (sin interfaz) → `Engine` (proveedores independientes detrás de `IUpdateProvider`) → tres
  ejecutables (ventana, consola, aviso). Dependencias en un solo sentido, sin paquetes de terceros.
- Las 16 versiones anteriores dejaron más de 3.700 pruebas con casos reales (TeamViewer de 32 bits, LibreOffice 1603, GOM Player que
  cambió de nombre, Double Commander sin firma…). Una reescritura los perdería y volvería a cometer esos errores.
- El error de la 2.0.17 no era de estructura: era una suposición sobre un servidor externo que nunca se comprobó. Eso se corrige
  probando contra el comportamiento real y mostrando el motivo de cada fallo, que es lo que hace esta versión.

## 4. Pendiente (requiere Windows)

- Instalación real de CrystalDiskInfo 9.9.5 (descarga desde SourceForge, firma, instalación silenciosa).
- La consulta a la cola de Microsoft Store (PowerShell): si fallara, se mide por tiempo (2 minutos).
