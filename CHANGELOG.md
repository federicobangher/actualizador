# Cambios

## 2.0.80

Diagnóstico del usuario (31/12/2026 00:32, Windows 11 26H2 con la 2.0.79): en la primera pasada, 21 correctas y 5 con error; en la
segunda, Claude y Microsoft.UI.Xaml.2.8 (para todos los usuarios) volvieron a fallar.

- **Claude se actualiza sola.** winget falló siempre con ella (0x80070002, «no se encuentra el archivo»): dos veces ese día y también el
  6 y el 19/12, con otras versiones, mientras la app se iba actualizando sola. Anthropic documenta que Claude Desktop busca una versión
  nueva cada cuatro horas, más o menos, y la instala sola. La fila sigue en «Disponibles» mientras esté vieja, pero ya no se marca, no
  se intenta con winget (repetía el error en cada pasada), no abre ninguna página y el aviso no la recuerda.
- **Lo que ya quedó actualizado en otra fila no es una falla.** «Copilot (para todos los usuarios)» se daba por fallida («winget no tiene
  una actualización aplicable») porque era la misma instalación que se acababa de actualizar en la fila de tu usuario: winget como
  servicio ya veía la versión nueva. Ahora, si después de la respuesta de winget ya se ve la versión ofrecida, queda «Al día».
- **Los errores de Windows al aprovisionar, con su código.** Para Microsoft.UI.Xaml.2.8 (para todos los usuarios) la fila decía sólo
  «Excepción al llamar a "Wait"… Se han producido uno o varios errores», que es el envoltorio de la espera. Ahora dice el error de Windows
  que hay adentro y su código (también el de Add-AppxProvisionedPackage, «No se ha encontrado el elemento»), para saber qué lo frena.

## 2.0.79

Pedido del usuario (29/12/2026, con una captura): «queda así: dice que hay 1 pero no muestra nada». Y con un video de Opciones: «en
algunas computadoras no corre bien todas las opciones y cuando está el tema oscuro no se suele leer bien».

- **«Todas las apps de Microsoft Store» ya no cuenta como pendiente.** Esa fila está siempre: le pide a la Store que busque e instale
  sola. La búsqueda automática la anotaba como «por actualizar», así que la ventana decía «Queda 1 por actualizar» sin nada que mostrar
  y el aviso la recordaba cada media hora. Ya no se cuenta, y lo que anotó la 2.0.78 con esa fila se descarta al leerlo.
- **Lo que quedó de la búsqueda de hoy se ve en la ventana.** Antes de buscar, el centro de la ventana muestra la lista (nombre, versión
  instalada y la nueva) en vez de quedar vacío. No muestra lo que ya se actualizó después (historial) ni lo que ya tiene la versión
  nueva (registro de Windows), igual que el aviso; se relee cada minuto en segundo plano. Para actualizarlo se toca «Buscar
  actualizaciones», como siempre: abrir la ventana sigue sin buscar.
- **Opciones se desplaza sin romperse.** Al correr la barra, en algunos equipos quedaban pedazos de otros controles encima (Windows mueve
  lo dibujado y cada control repinta su parte cuando puede). Ahora, después de cada paso, se redibuja todo lo visible de una vez. Lo
  mismo en la ventana de confirmación.
- **La rueda del mouse no cambia opciones sin querer.** Al recorrer Opciones con la rueda, pasar por encima de «Tema», «Todos los días»,
  el día o la hora los cambiaba. Ahora la rueda mueve la ventana; cambia el valor sólo con la lista abierta o escribiendo en el campo.
- **Tema oscuro legible.** Las listas desplegables las dibuja Actualizador con los colores del tema: sin el azul de Windows en la opción
  elegida («Tema: Oscuro») y legibles deshabilitadas («Lunes» casi no se veía); la opción bajo el mouse, en violeta. La barra de
  desplazamiento de Opciones y las flechitas de los campos numéricos (hora, minutos) ya no quedan blancas en el tema oscuro.

## 2.0.78

Pedido del usuario (27/12/2026, con un video): «cada vez que abro el programa busca actualizaciones; eso sólo tiene que hacerlo 1 vez
por día cuando se inicia, si no vuelve lenta la computadora; tiene que buscar una vez al día y sí ir avisando si hay actualizaciones;
las que tiene que actualizar de forma automática son las de Windows, Office y todos los navegadores web». Y: «Ghostscript 9.53.3
también no actualiza».

- **Una búsqueda por día.** La actualización automática (al iniciar Windows) anota cuándo terminó su búsqueda y qué quedó por
  actualizar. En los inicios de Windows siguientes del mismo día ya no vuelve a buscar ni a instalar: sólo sigue avisando, cada tantos
  minutos, lo que quedó (y deja de avisar cuando se actualiza). Al otro día busca de nuevo. Lo que instala sola sigue siendo Windows,
  Office (todas las versiones) y los navegadores web.
- **Abrir la ventana no busca.** Tocar el ícono de Actualizador junto al reloj, su aviso o «Abrir Actualizador» abría la ventana y
  arrancaba una búsqueda completa cada vez (lo del video). Ahora se abre sin buscar y muestra lo de hoy: «Hoy a las 13:10 se buscaron
  actualizaciones: quedan 2 por actualizar», con sus nombres. Se busca de nuevo sólo con «Buscar actualizaciones». Lo mismo al abrirla
  desde el aviso de la revisión programada.
- **La revisión programada tampoco repite la búsqueda del día**: si la actualización automática ya buscó hoy, no busca. Anota lo suyo
  para que la ventana lo muestre.
- **Ghostscript**: «No figura en winget ni está en el catálogo». Ahora está en el catálogo de fabricantes y se compara con su página
  oficial (ghostscript.com, hoy la 10.08.1): aparece para actualizar y, al marcarla, abre su página de descargas. No se baja solo: la
  versión gratuita Artifex la publica sólo en su cuenta de GitHub, y Actualizador no baja nada de GitHub. Cada versión se instala en su
  carpeta, al lado de la anterior: la fila lo explica.

## 2.0.77

Diagnóstico del usuario (26/12/2026 19:35, con la 2.0.76): **Epic Games Launcher 0.139.0** «falló 3 veces» al actualizarse a la 1.3.210.0.
El usuario: «en la página oficial está la aplicación nueva». Es eso: la 0.139.0 es la **app nueva** de Epic (rehecha desde cero, que Epic
ofrece desde el 14/10/2026; se instala por usuario y numera 0.x; la 0.139.0 es del 18/12/2026). La 1.3.210.0 de winget es el
**launcher anterior**, otro producto. Los dos se registran con el mismo nombre y el mismo editor, y winget no los distingue: ofrece el
anterior como si fuera más nuevo.

- La app nueva está en el catálogo de fabricantes: se compara con sus notas de versión oficiales (launcher.epicgames.com). Con la
  última instalada queda «Al día»; si hay una más nueva, se muestra con su página (la app se actualiza sola: baja la versión nueva y
  la instala cuando la computadora está sin uso).
- Lo que winget ofrece para ella (el launcher anterior) ya no se ofrece ni se intenta, aunque esta vez no se pueda leer la página
  oficial («sin verificar», nunca el launcher anterior). Las fallas de antes no la dejan «pendiente».
- El launcher anterior (1.x, para todo el equipo) sigue con winget como siempre.

## 2.0.76

Diagnóstico del usuario (26/12/2026 18:46, pc6, con la 2.0.74): **Microsoft.UI.Xaml.2.8 (para todos los usuarios)** 8.2310 → 8.2501
fallaba siempre. Es la copia que ve winget como servicio (la misma que informa Vigía). winget como servicio no pudo extraer su paquete
(«No se pudo extraer el archivo comprimido del instalador»: viene en un .nupkg, y Microsoft no soporta winget en la cuenta del sistema),
y el aprovisionamiento directo con Add-AppxProvisionedPackage respondió «No se ha encontrado el elemento».

- Ahora, si Windows rechaza ese aprovisionamiento y el paquete es de Microsoft, se intenta como lo hace winget para todo el equipo:
  Windows prepara el paquete oficial ya verificado (SHA-256 del catálogo de winget; Windows exige además la firma de Microsoft) y lo
  aprovisiona para todas las cuentas, con la misma API de Windows que Actualizador ya usa para Outlook.
- Si igual falla, la fila dice lo que respondió cada camino y que es un componente que usan las apps de Microsoft Store, no un
  programa: las apps siguen funcionando con la versión que tienen. Como cualquier falla, después de dos intentos no se marca sola.
- Las pruebas cubren el guion y los tres caminos; en Windows real no se pudo probar desde acá.

## 2.0.75

Pedido del usuario (26/12/2026): «Microsoft Teams classic: Microsoft lo discontinuó y no hay versión nueva. Hay que desinstalarlo junto
con Teams Machine-Wide Installer; el Teams nuevo ya está instalado. Actualizador lo muestra Al día y está mal».

- **Programas discontinuados** (fuente nueva, «retirados»): un programa que su fabricante discontinuó y que ya no tiene versión nueva
  aparece en «Para actualizar» con «(desinstalar)», y al actualizar se desinstala en silencio con su propio desinstalador. El de una
  cuenta corre como esa cuenta y el del equipo como administrador; nunca se ejecuta uno de una carpeta que pueda modificar cualquier
  usuario. Se marca solo sólo si ya está instalado lo que lo reemplaza; si no, dice qué instalar antes.
- **Microsoft Teams classic**: Microsoft dejó de darle soporte el 1/7/2024 y desde el 1/7/2025 no funciona. Antes decía «Al día» (winget
  no tiene otra versión). Ahora aparece para desinstalar, junto con **Teams Machine-Wide Installer** (que lo vuelve a instalar en cada
  cuenta que inicia sesión), que se desinstala primero. Con el Teams nuevo instalado se marcan solos. Las filas de winget de los dos se
  reemplazan por éstas; el Teams nuevo, el personal y el complemento de Teams para Outlook no se tocan. Si está instalado en otra
  cuenta, se explica cómo quitarlo desde ella.
- Se puede apagar por política (fuente `retirados`).

## 2.0.74

Pedido del usuario (26/12/2026), con la lista del control de vulnerabilidades de la computadora del cliente («Urgente: Gpg4win
(3.1.15), GNU Privacy Guard; Importante: Greenshot… esas no actualizan»):

- **Gpg4win**: no se encontraba («No figura en winget ni está en el catálogo»). Winget lo publica como GnuPG.Gpg4win y el programa se
  registra con el editor «The Gpg4win Project», así que no se lo reconocía. Ahora está en el catálogo de fabricantes: se compara con su
  página oficial (gpg4win.org, hoy la 5.1.2) y se instala el instalador que enlaza esa página (files.gpg4win.org) sólo si tiene la firma
  digital de g10 Code GmbH, la que el propio Gpg4win indica verificar. Desde la 5.0 Gpg4win es sólo de 64 bits y su instalador reemplaza
  la de 32 bits; si igual quedara la vieja al lado, se desinstala con su propio desinstalador (las claves y la configuración están en el
  perfil del usuario y no se tocan).
- **GNU Privacy Guard**: la que instaló Gpg4win (la 2.2.27 es la que trae Gpg4win 3.1.15) fallaba por su cuenta, porque winget no tiene la
  versión nueva para 32 bits. Ahora dice que se actualiza con Gpg4win y no se intenta sola. Una GnuPG instalada en otra carpeta, o sin
  Gpg4win, sigue como antes.
- **Greenshot** (y cualquier programa que falló porque estaba abierto): después de dos intentos quedaba «Falló 2 veces… no se marca
  sola», aunque el instalador no tenía la culpa: Greenshot estaba abierto en el área de notificación. Una falla por estar abierto ya no
  cuenta para eso: se vuelve a marcar y dice que se cierra antes de instalar con «Cerrar los programas y apps abiertos» (que viene
  marcada). Dos fallas de verdad siguen sin marcarse solas.
- Corrección de la 2.0.73: los paquetes de Python que no se instalan desde acá (otra cuenta, o bloqueados por otro paquete) pasaban a
  «se abre su página de descarga» (la de PyPI). Ya no.

## 2.0.73

Auditoría y relevamiento completo pedido por el usuario (26/12/2026), con el diagnóstico de las 15:15 de su equipo con la 2.0.72
(«hacé una auditoría y relevamiento full y corregí todos los bugs, no supongas nada, fijate bien»). Se revisaron el diagnóstico (registro
de la ventana y del aviso, historial y la lista) y todo el código cambiado desde la 2.0.65.

- **Los paquetes de Python nunca se instalaban** (el error más grave): al tocar «Actualizar», pip 26.3 → 26.3.1 quedaba «No se llegó a
  instalar: su fuente terminó sin procesarla», dos veces seguidas. La 2.0.72 sumó Python a la búsqueda pero no a la lista fija de fuentes
  que se instalan, y su prueba llamaba directo al proveedor, sin pasar por «Actualizar». Ahora Python se instala después de los
  programas y antes de los controladores, y una fuente que no figure en esa lista se instala igual (antes de Windows Update) en vez de
  quedar sin procesar. Prueba nueva de punta a punta, como «Actualizar seleccionadas», y otra que exige que toda fuente con la que se
  busca se pueda instalar.
- **pip salía dos veces** («pip (paquete de Python 3.15)» y «… 3.15t»): Python 3.15 y su versión «free-threaded» 3.15t están en la misma
  carpeta y comparten los paquetes; actualizarlo en una lo actualiza en las dos. El ayudante ahora dice dónde está cada paquete y se
  muestra una sola vez, en la Python normal (las «t» se revisan después).
- **Lo que ni se llegó a intentar ya no cuenta como falla**: por el error de arriba, pip quedaba «Falló 2 veces con esta versión… no se
  marca sola». Ahora «su fuente terminó sin procesarla», «cancelada antes de empezar», «… no está disponible» y «la búsqueda anterior
  todavía no terminó» no cuentan para el historial de fallas; lo que falló de verdad (un instalador que terminó con error) sí.
- **Recordatorios**: un paquete de Python no figura en «Aplicaciones instaladas», y el recordatorio lo daba por actualizado (o
  desinstalado) en la primera vuelta. Ahora se recuerda hasta que el historial diga que se actualizó.
- **La revisión programada y la actualización automática no leían la opción de Python**: con «Buscar también los paquetes de Python»
  apagada en Opciones, los revisaban igual. Ahora las dos usan las mismas opciones (antes había dos copias del código).
- **Node.js**: para ofrecer cerrarlo se buscaba cualquier «node.exe» abierto en el equipo, y otros programas traen el suyo (Adobe,
  herramientas de desarrollo): se habrían cerrado. Ahora sólo lo que corre desde la carpeta de Node.js.
- El registro decía «la política de la empresa no permite consultar GitHub» para 7-Zip, sin ninguna política: GitHub está apagado de
  fábrica desde la 2.0.72. Ahora lo dice así.

Con el diagnóstico de las 15:29 (la computadora del cliente del control de vulnerabilidades, con la 2.0.72):

- **Python de otras cuentas y de los proyectos**: en la cuenta de soporte con la que se abrió Actualizador no hay ninguna Python
  registrada (sólo el Python Launcher y PyCharm), y la búsqueda decía «Proveedor python: 0 filas» sin explicar nada. Los paquetes que
  marcaba el control están en una Python de otra cuenta (la de python.org «para mí» se instala en la carpeta de cada usuario) o en el
  entorno virtual de un proyecto. Ahora se revisan también las Python de las demás cuentas (python.org y el administrador de Python,
  con lo instalado con `pip --user`) y los entornos de los proyectos de PyCharm de todas las cuentas. **No se ejecutan**: ejecutar como
  administrador una Python que otra cuenta puede modificar le daría a esa cuenta el control del equipo. Se leen los archivos de sus
  paquetes, se comparan con PyPI y los que tienen versión nueva aparecen en «Disponibles», sin casilla, con por qué y cómo actualizarlos
  (abrir Actualizador en esa cuenta, o el comando de pip para esa Python o ese proyecto). Sin los instalados desde una carpeta ni los de
  conda. Si no hay ninguna Python en ningún lado, se dice.
- **Un servidor que tarda y corta ya no demora cada búsqueda**: www.millenniumit.com tardaba ~10 s y cortaba la conexión, dos veces; se
  volvía a leer en el reintento de las páginas y otra vez en la vuelta 2 de «todo de una vez»: 44 s de los 50 s de cada búsqueda. Un
  servidor que en este rato no respondió dos veces seguidas (o cortó después de esperar) se consulta durante 30 minutos una sola vez y
  con 5 s de espera. Las fuentes oficiales de los fabricantes siguen con la espera completa.
- **Lo que falla siempre igual no se repite solo**: Android Studio (winget no lo actualiza: el fabricante pide hacerlo desde el
  programa) se volvía a marcar y se bajaban 1,4 GB para fallar igual; GnuPG de 32 bits (winget no publica la versión nueva para 32
  bits), lo mismo. Con una sola falla de ese tipo ya no se marcan solos (se pueden marcar a mano). Un corte de la descarga, en cambio,
  se sigue reintentando. El mensaje de «no admite actualización directa» ahora dice qué hacer.
- Pruebas: la caché del catálogo de fuentes no miraba de qué lista propia salía (en el programa es siempre la misma, pero las pruebas
  veían un catálogo vacío después de una que usaba otra lista). Corregido.

## 2.0.72

Pedido del usuario (26/12/2026), con la lista de un control de vulnerabilidades de un cliente: «Importante actualizar setuptools a
83.0.0, certifi a 2026.10.18, pyasn1 a 0.6.5, urllib3 a 2.8.0, lxml a 6.1.0, mistune a 3.3.4, Node.js a 24.17.0, Jinja2 a 3.1.6;
después Flask, protobuf, Pygments, bleach y fonttools. Instalé en una computadora de un cliente que tiene esos programas y no salió
para actualizar». Los paquetes de Python no son programas de Windows sino librerías dentro de Python: winget y Windows Update no los
informan, y Actualizador no los miraba. Node.js 24.17.0 es una versión de seguridad (junio de 2026).

- **Paquetes de Python (pip)**, de las Python registradas en Windows: las de python.org, la de Microsoft Store y las del administrador de
  Python. Cada paquete se compara con PyPI (pypi.org, la fuente oficial) y se ofrece **la versión más nueva que no rompa nada**: la que
  aceptan los demás paquetes instalados (si otro pide protobuf<5, la 4.25.x, no la 7), esa versión de Python y con paquete listo para el
  equipo; sin preliminares ni versiones retiradas. Si ninguna versión nueva es compatible, se muestra igual (no como «al día») con el
  motivo, sin marcar. Se instala con pip y después se revisa con «pip check»: si quedó algo roto que antes andaba, se vuelven a poner las
  versiones de antes de todo lo que cambió. Probado con una Python real: Jinja2 3.1.4 → 3.1.6, protobuf limitado a la 4.25.9 por otro
  paquete, y la vuelta atrás al forzar una versión que rompía.
- Una Python en una carpeta del usuario (la de python.org «para mí», la de la Store) se ejecuta como el usuario, sin elevar: si no, un
  programa del usuario podría dejar código ahí para que corra como administrador. La de Archivos de programa corre aislada (-I). No se
  tocan las Python que vienen adentro de otros programas (Inkscape, Blender, LibreOffice: se actualizan con el programa) ni Anaconda (sus
  paquetes los maneja conda), ni lo instalado desde una carpeta.
- Opciones › «Buscar también los paquetes de Python (pip)» (marcada de fábrica); en la consola, `--sin-python`; en la política de la
  empresa, `fuentes.python`. Con «Cerrar los programas y apps abiertos» se cierra lo que corre desde esa Python (un Jupyter abierto no
  deja reemplazar sus archivos).
- **Node.js de nodejs.org**: la última versión de la **misma rama** (24.x → la 24 más nueva), con el .msi oficial firmado por OpenJS
  Foundation y verificado con el SHA-256 que publica nodejs.org. Si winget ofrece otra rama (de la 24 a la 26, que puede romper lo que
  usa Node.js), no manda y se explica.
- **De GitHub no se actualiza nada** (pedido del usuario, 26/12/2026: «de GitHub no tiene que actualizar»): la fuente «github» queda
  apagada de fábrica. Ya no se compara lo que winget da al día con el proyecto de GitHub del programa (Double Commander 1.2.13 salía
  de ahí), ni se leen de GitHub Cura y Mullvad Browser (quedan con winget), ni el SHA-256 de 7-Zip (7-Zip se actualiza con winget, que
  baja de 7-zip.org). Las betas, que salían de GitHub, tampoco. La política de la empresa la puede prender (`"fuentes": {"github": true}`).
  Actualizador se sigue actualizando a sí mismo desde sus versiones publicadas, como antes.

Pruebas nuevas (Pruebas2072.cs).

## 2.0.71

Pedido del usuario (26/12/2026): «la opción de cerrar programa o app para actualizar tiene que aparecer siempre y no suele aparecer».

- **La opción aparece siempre** que se actualicen programas o apps: si ahora no hay nada abierto, dice «(ahora no hay ninguno abierto)»
  y queda marcada; antes de instalar cada uno se revisa otra vez y, si se abrió mientras tanto, se lo cierra.
- **Se ve abierto todo lo que se actualiza**: los navegadores (Chrome, Edge, Firefox, Brave y los demás), las apps de la Store (por la
  carpeta de su paquete), los programas instalados con MSI que no registran su carpeta (Double Commander: la carpeta sale de Windows
  Installer) y los de los fabricantes o de GitHub aunque el catálogo no diga el nombre de su proceso (por las carpetas del programa).
  Antes, winget miraba sólo la primera carpeta registrada y los navegadores y las apps no se miraban.
- Igual que antes: a los que tienen ventana se les pide cerrarse como con la ✕ (si preguntan si guardar, no se los fuerza), los servicios
  los maneja su instalador, nunca se cierra nada de Windows, de Program Files entero ni de otra sesión, y la actualización automática al
  iniciar Windows sigue sin cerrar nada.

Pruebas nuevas (Pruebas2071.cs).

## 2.0.70

Diagnóstico del usuario (26/12/2026 10:30): Double Commander 1.2.13 no se instalaba nunca («el instalador no tiene firma digital y no se
pudo comprobar que lo instalado tampoco la tenga»). Su instalador (.msi de GitHub) no tiene firma, como el programa instalado; para
aceptarlo, Actualizador comprueba que lo instalado tampoco la tenga, pero no encontraba su carpeta: la entrada de «Aplicaciones» no trae
InstallLocation, el desinstalador es MsiExec (carpeta de Windows) y el ícono está en el caché de Windows Installer.

- **La carpeta de lo instalado** se busca también en el ícono registrado (DisplayIcon) y, para lo que instaló Windows Installer, en dónde
  dejó sus ejecutables (del paquete guardado en C:\Windows\Installer). Con eso se encuentra C:\Program Files\Double Commander y se
  aplica la regla de siempre: SHA-256 igual al que publica GitHub, lo instalado sin firma, y el .msi de la misma familia de producto
  (UpgradeCode) y exactamente de la versión anunciada. Sirve igual para los instaladores sin firma de las páginas oficiales.

Pruebas nuevas (Pruebas2070.cs).

## 2.0.69

Pedido del usuario (26/12/2026): «inicié Windows y está ejecutado 2 veces». Los registros de su PC muestran que eran dos cosas distintas: la
actualización automática (al iniciar la sesión, 09:54) y la revisión programada diaria de las 7:00, que con el equipo apagado a esa hora
Windows corrió apenas pudo (09:56). Las dos buscaron, las dos dejaron su ícono junto al reloj y su aviso, y al tocar los dos íconos se
abrieron dos ventanas de Actualizador.

- **La revisión programada no repite lo que ya buscó la actualización automática**: si esta empezó en las últimas 12 horas, la revisión
  no busca ni avisa (queda anotado en el registro). Si la automática empieza mientras la revisión busca, la revisión no avisa: avisa la
  automática. Con la automática desactivada, la revisión sigue como siempre; si el equipo queda prendido varios días, también.
- **Una sola ventana de Actualizador por sesión**: si ya hay una abierta (por ejemplo, al tocar un segundo ícono o un aviso), se la trae al
  frente y no se abre otra.

Pruebas nuevas (Pruebas2069.cs).

## 2.0.68

Pedidos del usuario (25/12/2026): «7-Zip no hace falta, que diga Microsoft Office todas las versiones y que también lo actualice» y «en
modo oscuro no se lee bien las opciones; si podés, arreglá y agrandá un poquito más las letras».

- **Actualización automática: Microsoft Office (todas las versiones) en lugar de 7-Zip.** Microsoft 365 y Office 2016 a 2024 «Hacer clic
  y ejecutar» se actualizan con el actualizador de Office (firmado por Microsoft, sin preguntar y sin cerrar nada: si Word, Excel u Outlook
  están abiertos, Office termina de instalar al cerrarlos, y el aviso lo dice). Office 2007 a 2016 instalado con MSI, con sus parches de
  Microsoft Update; si Microsoft Update está desactivado, se activa (lo mismo que «Recibir actualizaciones de otros productos de Microsoft»).
  Office se instala al final, para que Windows Update no quede esperando. Los parches de Office ya no cuentan como «Windows»: si se
  desmarca Office, no se instalan solos. 7-Zip queda entre los demás programas (se recuerda y se actualiza desde la ventana).
- **Opciones en el tema oscuro**: las casillas deshabilitadas (las de la actualización automática mientras está desactivada) se dibujan con
  los colores del tema y un gris más claro; antes casi no se veían. El grupo «Actualización automática» ahora ocupa el ancho de los demás y
  no corta su última línea.
- **Letra un punto más grande** en todas las ventanas (la de Windows, Segoe UI, de 9 a 10 puntos). Los botones grandes nunca quedan más
  angostos que su texto, y la ventana de Opciones abre un poco más grande.

Pruebas nuevas (Pruebas2068.cs).

## 2.0.67

Pedido del usuario (25/12/2026): «cuando le pongo para que inicie cuando arranca Windows no arranca». Los registros de su PC muestran
que sí arrancaba solo al iniciar la sesión (14:44, 15:05 y 16:12, como administrador), pero no se veía: el ícono queda escondido junto al
reloj en Windows 11, sólo avisaba al terminar si había algo y, con la ventana de Actualizador abierta (dos de las tres veces), buscaba y
terminaba sin hacer nada.

- **Avisa al empezar**: «Actualizador está buscando actualizaciones» (o, con la ventana abierta, que espera a que se cierre). Tocar el
  aviso abre Actualizador.
- **Con la ventana abierta espera a que se cierre** y recién ahí busca e instala (antes no hacía nada). Si se abre mientras busca, espera
  y busca de nuevo. Nunca instala a la par de la ventana.
- **Al terminar avisa siempre cómo quedó**, también «todo al día».
- Arranca **un minuto** después de iniciar la sesión (eran dos). La tarea que dejó activada la 2.0.66 se actualiza sola al abrir la
  ventana; no hace falta desactivarla y volver a activarla.
- Si Actualizador está abierto como administrador con **otra cuenta** (una cuenta sin permisos a la que Windows le pidió la contraseña de
  un administrador), Opciones lo explica y no deja activarla: la tarea quedaría para esa otra cuenta y nunca correría en esta sesión.
- Sólo cuenta la ventana de Actualizador de esta sesión (la de otro usuario conectado no la hace esperar).

Pruebas nuevas (Pruebas2067.cs).

## 2.0.66

Pedido del usuario (25/12/2026): «que el programa se ejecute cuando inicia Windows, haga el escaneo solo y actualice automáticamente
todas las actualizaciones de Windows, navegadores web y 7-Zip, solo eso; en Opciones, para poder elegir si uno quiere o no; y que salga
una notificación cada 30 minutos recordando que hay otros programas por actualizar».

- **Actualización automática al iniciar Windows** (Opciones › Actualizaciones › «Actualización automática», desactivada de fábrica):
  dos minutos después de iniciar la sesión, Actualizador busca e instala solo lo elegido: Windows Update (lo recomendado, sin
  controladores ni versiones preliminares), navegadores web (Chrome, Edge, Firefox, Brave, Opera, Vivaldi y otros) y 7-Zip. Corre como
  administrador sin preguntar (lo deja programado la ventana), con prioridad baja, y avisa junto al reloj qué actualizó.
- **Recordatorio**: si quedan otros programas por actualizar, avisa cada 30 minutos (se elige de 10 a 480, o ninguno) hasta que se
  actualicen. Antes de cada aviso comprueba, sin buscar de nuevo, qué sigue pendiente (lo instalado desde la ventana o la consola sale
  solo). Con la ventana de Actualizador abierta no avisa. El ícono junto al reloj tiene «Abrir Actualizador», «No recordar más hasta el
  próximo inicio» y «Desactivar la actualización automática».
- Nunca reinicia el equipo (si hace falta, lo dice) ni cierra programas abiertos; con la ventana de Actualizador abierta no instala nada
  solo; no hace vueltas extra que pudieran traer otros programas. La versión portable no puede activarla (la tarea quedaría apuntando a
  una carpeta que puede no estar), y con la configuración fijada por la empresa la decide el administrador.

Pruebas nuevas (Pruebas2066.cs).

## 2.0.65

Auditoría completa pedida por el usuario (17/12/2026). Se revisó el código entero (interfaz, motor, base, consola, aviso y guiones), con
los analizadores de .NET con todas las reglas y con un mes de registros reales del usuario (11/11 al 16/12/2026). Detalle en
docs/AUDITORIA.md.

- **El catálogo de winget se actualiza de verdad antes de buscar.** «winget source update» se llamaba con `--accept-source-agreements`,
  que ese comando no acepta: terminó 138 veces con 0x8A150002 («argumentos no válidos») y nunca actualizó nada. Era el arreglo de la
  2.0.52 al pedido de no tener que buscar dos veces, y la reparación de orígenes dañados tenía el mismo problema. Ahora «source» se
  llama con `--disable-interactivity` y, si un winget tampoco lo acepta, sin opciones (se recuerda lo que anduvo).
- **Catálogo de Microsoft Update: límite de consultas.** El registro de la 2.0.62 mostró la causa de las páginas inválidas: «Too many
  search requests. Please wait a few minutes» después de unas 25 consultas seguidas. Ahora, con esa respuesta, se deja de consultar
  enseguida y la nota lo explica; lo consultado vale 24 horas, así que las búsquedas siguientes completan lo que faltó.
- **Un error repetido en la ventana ya no puede cerrar el programa.** Cada error mostraba su aviso aunque ya hubiera uno abierto; un error
  que se repite en algo que corre seguido (el temporizador de la ventana, el dibujo de la lista) abría avisos uno dentro de otro hasta
  agotar la pila y el programa se cerraba de golpe, sin registro. Ahora hay un solo aviso a la vez y el mismo error no se vuelve a mostrar
  durante un minuto (queda en el registro).
- El aviso junto al reloj y la consola anotan en el registro las excepciones no controladas.
- El aviso «Entorno: se quitaron variables…» salía en cada apertura por `__COMPAT_LAYER=RunAsAdmin`, que pone Windows al abrir como
  administrador desde el acceso directo: se sigue quitando, pero se anota como información (con su valor) y no tapa los avisos de verdad.

Pruebas nuevas (Pruebas2065.cs).

## 2.0.64

Pedido del usuario (17/12/2026): «fijate por qué después de un rato de uso el programa se cierra solo» (en otra computadora, no en la
que se pudo revisar: en esa, los registros del 8 al 16/12 no tienen ningún cierre por error). Hasta ahora el registro sólo anotaba
cuándo se abría Actualizador: un cierre del usuario, uno de Windows, una actualización propia y un proceso que se cayó se veían iguales.

- **Ahora queda anotado por qué se cerró.** Cada ventana deja una marca y la borra al cerrarse bien. Si al abrir hay una marca de una
  ventana que ya no existe, esa vez se cerró sola: se anota qué estaba haciendo (lo último que mostraba), el error si llegó a anotarlo
  y lo que Windows registró de Actualizador.exe desde entonces (errores de la aplicación y de .NET con la excepción, cuelgues, apagados
  inesperados y reinicios), y se avisa en la barra de estado. El diagnóstico (Más › Generar diagnóstico) lo incluye.
- El registro dice cómo se cerró cada ventana: el usuario, Windows al apagarse, el Administrador de tareas, o el programa para
  instalar su versión nueva, abrirse como administrador o desinstalarse.
- **La versión nueva que se baja sola ya no cierra la ventana mientras se usa.** Al abrir, si hay una versión nueva, se bajaba y la
  ventana se cerraba sola (y se volvía a abrir) aunque el usuario ya estuviera trabajando: con cuatro versiones publicadas en la
  semana, eso pasaba en cada equipo. Ahora, si mientras se baja el usuario tocó la ventana o hay otra abierta, queda lista y se
  instala cuando se cierra el programa (o ya, desde «Más»).
- Con otra ventana de Actualizador abierta no se instala sola: el instalador cierra a la fuerza todas las ventanas abiertas, y la
  otra se cerraba «sola».
- Ningún hilo en segundo plano de la ventana puede cerrar el programa con una excepción (buscar la versión nueva desde Opciones, bajarla
  y leer la página de un programa no la atrapaban).
- Opciones liberaba mal sus ayudas (cinco ventanas nuevas cada vez que se abría) y los diálogos sus fuentes: ahora se liberan al cerrarse.

Pruebas nuevas (Pruebas2064.cs).

## 2.0.63

Pedido del usuario (16/12/2026): «quiero que NO actualice firmware NI bios, eso que no busque, así de paso se acelera el proceso».

- **BIOS y firmware quedan fuera de fábrica.** No se consulta la herramienta del fabricante del equipo (Dell Command | Update, Lenovo
  System Update, HP), que es la búsqueda de la BIOS y del firmware y una de las más pesadas en esos equipos. Lo que Windows Update
  ofrece de BIOS o firmware (clase «Firmware», identificador «UEFI\…» o «Firmware», «BIOS» o «UEFI» en el título de un controlador)
  no se muestra ni se instala, y el dispositivo de la BIOS no se lista. El Catálogo de Microsoft Update ya no comparaba firmware.
  Las actualizaciones del sistema de Windows (Secure Boot incluido) no se tocan.
- Se puede volver a activar en Opciones («Buscar también BIOS y firmware», desmarcada) o en la consola con `--con-firmware`. Con la
  configuración fijada por la política de la empresa, siempre queda desactivado.
- Una nota en cada búsqueda lo recuerda; si Windows Update ofrecía algo de BIOS o firmware, su resumen dice cuántos no se muestran.

Pruebas nuevas (Pruebas2063.cs).

## 2.0.62

Pedido del usuario (16/12/2026): «tarda mucho en hacer el escaneo de programas». Los registros del 10/12/2026 lo explican: «Búsqueda
de actualizaciones: 4 min 56 s (inventario 4 s, winget 19 s, … Catálogo de Microsoft Update 4 min 50 s …)». Casi todo el tiempo era la
comparación de controladores con el Catálogo de Microsoft Update; con el catálogo respondiendo bien, la búsqueda tardaba de 16 a 45 s.

- **El catálogo con errores ya no demora la búsqueda.** Desde el 23/11 el catálogo contestaba en rachas páginas sin la lista ni «no hay
  resultados», y cada consulta se repetía dos veces más con 4 y 10 s de espera (41 dispositivos, hasta 3 consultas cada uno). En 14
  búsquedas, de 464 consultas repetidas sólo 1 respondió bien al repetirla. Ahora no se repite: si las primeras 3 consultas fallan (o 4
  seguidas en cualquier momento) se deja de consultar en esa búsqueda, y si falló hace menos de una hora, con la primera falla.
- **Lo que no se pudo consultar se compara con lo que el catálogo respondió en los últimos 14 días**, en vez de quedar sin comparar o
  esperar minutos. Una nota dice de cuándo es lo usado; en la búsqueda siguiente se vuelve a consultar.
- Lo consultado vale 24 horas (antes 12: el catálogo publica unas veces por semana); la comparación tiene un tope de 3 minutos (antes 8)
  y cada consulta espera 20 s como mucho (antes 45). La arquitectura de cada paquete se guarda y no se vuelve a pedir.
- El registro ahora dice qué respondió el catálogo (número de error 8DD…, texto visible y tamaño) en vez de los primeros 200 caracteres,
  que eran el encabezado de cualquier página.

Pruebas nuevas (Pruebas2062.cs): catálogo con errores (pocas consultas, sin esperas), comparación con lo guardado, falla suelta sin
cortar nada, consultas vencidas conservadas y página inválida legible.

## 2.0.61

Diagnóstico del usuario (10/12/2026 17:54, «0 correctas, 3 con error»): ninguna de las tres era un error de verdad del equipo.

- **Claude 18.35363.2.0 → 18.57950.2: «Falló la instalación: no cambió nada».** winget la instaló y dijo «Reinicie la aplicación
  para completar la actualización»: es un paquete de la Store (MSIX) que estaba abierto, y Windows aplica la versión nueva cuando se
  cierra. Ahora la fila queda **pendiente** («se instaló la 18.57950.2 y se aplica al cerrar el programa: cerralo y volvé a abrirlo»),
  no se esperan 20 s mirando el registro, y en la búsqueda siguiente sigue en «Disponibles» (como la ve Vigía) sin marcarse ni bajarse
  de nuevo. Si el equipo se reinició y sigue la versión vieja, se dice que no quedó.
- **Windows Update KB5143579: «Falló la instalación: En curso (0x00000000)».** Windows Update devolvió «en curso» sin ningún error:
  la acumulativa se sigue instalando en segundo plano. Ahora queda **pendiente** o, si Windows tiene un reinicio pendiente,
  **«requiere reiniciar»** (la termina al reiniciar), en vez de figurar como falla.
- **Epic Games Launcher: la fila aconsejaba «Desinstalalo… e instalalo de nuevo».** Desinstalar Epic Games Launcher borra todos los
  juegos instalados con él (lo advierte la ayuda de Epic); lo mismo con Steam. Ahora nunca se aconseja desinstalarlos: la fila explica
  que la versión nueva sólo se publica para todo el equipo (la instalada es de tu usuario), que el launcher se actualiza solo al abrirlo
  y que, si molesta, se puede ignorar esa versión. Además Actualizador nunca los desinstala solo (copias viejas, cambio de tecnología).

Pruebas nuevas (Pruebas2061.cs) con los textos reales del diagnóstico.

## 2.0.60

Auditoría completa de seguridad y robustez para uso empresarial (pedido del usuario, 10/12/2026: «que se pueda utilizar a nivel
empresarial, con todas las normas de seguridad informática»). Detalle en docs/AUDITORIA.md y docs/SEGURIDAD.md.

### Seguridad (escalada de privilegios desde un programa sin elevar)

La ventana corre siempre como administrador, pero leía de `%LOCALAPPDATA%\Actualizador` (que cualquier programa de la cuenta puede
escribir sin elevar) datos que deciden qué se ejecuta. Ahora:

- **Actualización sola, crítico.** `version_nueva.json` sólo sirve para avisar: antes de bajar nada se vuelve a consultar la fuente, y la
  entrega tiene que ser de `github.com/<el proyecto consultado>/releases/download/`. Antes, con una entrega de otro proyecto y su SHA-256
  escritos en ese archivo, Actualizador la bajaba e instalaba como administrador al abrir.
- **Opciones selladas.** Al guardar, `opciones.json` y `fuentes.json` quedan firmados con HMAC-SHA256 con una clave al azar que sólo leen
  SYSTEM y Administradores (`%ProgramData%\Actualizador\sello`). Sin sello válido, «Dónde se publican las versiones nuevas» y el catálogo
  de fuentes no se usan (lo dice la barra de estado: se vuelven a escribir en Opciones) y una página indicada a mano no sirve para instalar
  algo **sin firma digital** como administrador. Para las opciones de siempre (tema, casillas) no cambia nada.
- **Catálogo de fuentes sin sello:** sólo interruptores simples (`/S`, `/VERYSILENT`…); nunca `/LOADINF=`, `TRANSFORMS=` o rutas.
- **Consultas guardadas** (búsquedas de winget, Catálogo de Microsoft Update): elevado, en `C:\Windows\Temp\Actualizador-consultas`,
  que sólo escriben los administradores. La primera búsqueda después de actualizar tarda un poco más (no hay nada guardado todavía).
- **Entorno limpio.** Al arrancar elevado se quitan del propio proceso las variables que cargan una DLL ajena (`COR_PROFILER`,
  `DOTNET_…`, `__COMPAT_LAYER`) y las carpetas del sistema (Program Files, ProgramData) salen de HKLM: lo heredan el desinstalador, la
  actualización sola y los instaladores. .NET no carga ganchos de inicio (`StartupHookSupport=false`).
- **Instalar.cmd / Install-Actualizador.ps1:** Program Files, ProgramData y el Escritorio público salen de HKLM, no de `$env:`; la
  entrada de «Aplicaciones» se respalda en memoria (antes, un `.reg` en `%TEMP%` que se importaba como administrador si algo fallaba).
- La nota «ya se intentó instalar sola…» sólo lee el registro de la autoinstalación, no cualquier archivo que diga la memoria del equipo.
- **Política nueva:** `fuenteVersiones` (dónde se publican las versiones para la empresa) y `exigirFirmaVersiones` (actualizarse solo
  únicamente con la firma propia verificada). Ver docs/POLITICAS.md.
- Si el programa no trae claves de firma propia, queda anotado en el registro al abrir (y en el diagnóstico).

### Errores

- **La revisión programada nunca avisaba de una versión nueva de Actualizador** si no se había configurado otra fuente: consultaba la
  fuente «vacía» en vez de la de siempre (la ventana lo hace bien desde la 2.0.32).

Pruebas nuevas (Pruebas2060.cs): el sello (cambiado, copiado con otro nombre, de otra cuenta, de otro equipo, sin elevar), la política
nueva, la versión guardada que no se instala sin volver a consultar (y la entrega de otro proyecto), el catálogo y la página sin sello,
el entorno y los guiones de instalación.

## 2.0.59

Diagnósticos del usuario (08/12/2026 18:10 y 18:19, con la 2.0.58): «algunos da error y otros abre la página para descargar».

### Lo que abría la página

- **Telegram Desktop 7.5.2 (GitHub) se instala desde acá.** winget seguía en la 7.5.1 y el proyecto ya publicaba la 7.5.2, pero
  Actualizador había guardado (6 horas) la lista de versiones de cuando la 7.5.2 recién salía, todavía sin sus archivos: «no hay un
  instalador claro para x64» y se abría desktop.telegram.org. Ahora:
  - una versión guardada que no tiene su instalador se vuelve a consultar en GitHub en la misma búsqueda (y se borra lo guardado de
    hasta 30 minutos para esa consulta);
  - si en la búsqueda todavía no estaba, **al tocar «Actualizar» se vuelve a buscar el instalador en GitHub** y, si ya está, se instala
    verificado como cualquier otro (SHA-256 que publica GitHub y la misma firma que el Telegram instalado). Sólo si sigue sin estar se
    abre la página, como antes. Esas filas ya se marcan con lo demás;
  - los nombres nuevos de Telegram («td-setup-win-x64-7.5.2.exe», «td-setup-win-arm-7.5.2.exe») se reconocen bien: «arm» solo, entre
    separadores, es ARM. Antes contaba como «sin arquitectura» y en una PC x64 se podía llegar a elegir el instalador de ARM.
  - Lo mismo para los programas del catálogo que se leen de GitHub (Cura, Mullvad Browser): si la versión leída no trae su instalador,
    se vuelve a consultar una vez.
- **UltiMaker Cura se actualiza solo.** Cura instala cada versión en su propia carpeta («UltiMaker Cura 5.14.1» al lado de la 5.14.0) y
  por eso sólo se comparaba y se abría ultimaker.com. Ahora se baja su instalador oficial de github.com/Ultimaker/Cura (el .exe, o el
  .msi si se instaló con Windows Installer), se instala sólo si coincide el SHA-256 de GitHub y tiene la misma firma que el Cura
  instalado, y **confirmada la versión nueva se desinstala en silencio la vieja** con su propio desinstalador: queda una sola, como si se
  hubiera actualizado encima. La configuración, los perfiles y los complementos están en el perfil del usuario y la versión nueva los
  importa al abrirse. Si no se pudiera bajar o verificar el instalador, se abre su página como antes.

### Lo que daba error

- **balenaEtcher 2.1.9 → 2.1.12 decía «los archivos siguen en la 2.1.9» y se había instalado bien.** La 2.1.12 se registra como «Etcher»,
  en otra carpeta, y deja la entrada vieja «balenaEtcher» (con su carpeta «app-2.1.9»): Actualizador miraba los archivos de la vieja.
  Ahora, si la versión nueva quedó en una entrada NUEVA (creada por el instalador que se acaba de ejecutar) del mismo producto y del
  mismo editor, la actualización es correcta, se miran los archivos de esa entrada, y la copia vieja se desinstala en silencio (las
  apps de Electron con Squirrel, como Etcher: «Update.exe --uninstall -s», como el usuario si es sólo del usuario). Nunca se toca
  una copia que ya estaba antes al lado (otra arquitectura, otra serie, las versiones de Windows App Runtime). Si no se puede
  desinstalar, la fila dice que quedó y por qué.
- **Windows Update con 0x800F081F (KB5135566) se repara solo.** Antes la fila pedía ejecutar «DISM /Online /Cleanup-Image
  /RestoreHealth» a mano. Ahora, si una actualización falla porque faltan o están dañados archivos de componentes de Windows
  (0x800F081F, 0x800F0831, 0x80073712, 0x800F0984, 0x800F0986), al terminar la tanda Actualizador ejecuta esa reparación (muestra el
  avance; puede tardar de 10 a 30 minutos) y **vuelve a instalar lo que había fallado**. Una sola vez por tanda. Si DISM no puede (sin
  conexión con Windows Update) o vuelve a fallar, la fila lo dice y qué sigue (reiniciar; si se repite, «sfc /scannow»).

Pruebas nuevas (Pruebas2059.cs): los instaladores de Telegram 7.5.2 con los nombres y SHA-256 reales, la lista guardada sin
instalador, el reintento al actualizar, la copia que queda al lado (cuál es, cuál no y cómo se desinstala), Etcher con winget, Cura de
punta a punta y la reparación de Windows Update.

## 2.0.58

Pedido del usuario (07/12/2026, con la 2.0.57): «no funciona bien el tema de instalar varios a la vez, da error… o podés hacer que
descargue de a 4 y que sólo instale de a 1, o fijate qué combinación puede ser para que sea más rápido el proceso».

- **Se instala de a uno otra vez**, como hasta la 2.0.56. Varios instaladores juntos chocan entre sí aunque no sean de Windows Installer
  (comparten servicios, carpetas o reinicios del Explorador), y un error obliga a repetir: termina siendo más lento.
- **Lo que sí va de a 4 son las descargas** (de a 2 en modo liviano), hasta 8 programas adelante (4 en modo liviano). La 2.0.56 bajaba de
  a 2 y hasta 3 adelante: con eso, cuando le tocaba a un programa muchas veces su instalador todavía no estaba. Ahora, mientras se
  instala uno, ya se están bajando los que siguen, y winget instala sin esperar la descarga. Es la combinación más rápida sin errores:
  en una tanda grande el tiempo se iba sobre todo en bajar.
- Instalar varios a la vez queda sólo para probar: con la variable de entorno `ACTUALIZADOR_INSTALACIONES_A_LA_VEZ` (2 a 4) se usa el
  reparto de la 2.0.57. Sin ella, de a uno.

## 2.0.57

### De a 4 a la vez

Pedido del usuario (07/12/2026): «¿podés hacer que la descarga y la instalación sean de a 4 a la vez? como para acelerar el proceso».

- **Los programas de winget se instalan de a 4** (de a 2 en modo liviano: 4 procesadores o menos, o menos de 6 GB). No todo puede ir
  junto, y cada fila va por su carril (`InstallLane`, WingetProvider.Parallel.cs):
  - **Junto a las demás:** instaladores propios (Inno Setup, NSIS, EXE).
  - **De a una, pero al mismo tiempo que las otras:** lo que usa Windows Installer. Windows Installer hace una sola instalación por
    vez: con dos juntas, una termina con 1618. Entra el MSI, los paquetes de Microsoft (Visual C++, .NET, SDK: llevan MSI adentro),
    los «Package Cache» de WiX y los de InstallShield, la Microsoft Store y lo que no se sabe cómo se instaló (en la duda, de a una:
    más lento, nunca choca). Si igual choca con un MSI que lanza por dentro un instalador propio, el reintento de la 2.0.48 toma el
    turno de Windows Installer: no arranca otra de ésas hasta que termine.
  - **Solas, al final:** App Installer (winget mismo: al actualizarse deja a winget sin poder usarse un momento, sigue siendo la
    última), lo aprovisionado para todos los usuarios (tarea como SYSTEM), Roblox y los instaladores que se completan en su ventana.
  - El complemento después de su programa («LibreOffice.HelpPack» espera a «LibreOffice»), y dos filas del mismo paquete, de a una.
  - Con «Mostrar la ventana de cada instalador», de a una, como antes: hay que completarlas una por una.
- **Las descargas anticipadas (2.0.52), de a 4** (2 en modo liviano) y hasta 7 programas adelante, para que las 4 instalaciones tengan
  su instalador listo. Una que espera su turno de Windows Installer se sigue bajando mientras tanto.
- Cada instalación tiene su propio «mostrar la ventana» (`Interactive`, por hilo): una que abre la ventana de su instalador no se la
  abre a las demás. Al ejecutar sin elevar (Spotify), ya no se confunde con otro winget.exe abierto por Actualizador.
- En la lista, con varias instalándose, se muestra la primera (no salta de una a otra).
- Drivers, Windows Update (que ya bajaba mientras se instalaba lo demás), la Store y las páginas oficiales siguen como estaban.

Pruebas nuevas (Pruebas2057.cs): los carriles, el reparto (nunca más de 4, Windows Installer de a una, el complemento después) y dos
tandas simuladas (de a 4 con App Installer al final y solo; descargas de a 4 que winget usa).

### Más liviano

Pedido del usuario (07/12/2026): «que esté todo junto como estaba antes y que pese menos, es muy pesado el 7z, y optimizalo lo más que se
pueda». El programa no cambia; cambia lo que se entrega:

- **Sin lo que Actualizador nunca carga.** La entrega autónoma copiaba .NET de escritorio entero: WPF (Actualizador es WinForms: 30 MB),
  los archivos de depuración (`mscordaccore`, `mscordbi`, `createdump`, `DiaSymReader`, `clrgc`) y decenas de ensamblados de .NET que
  ningún ensamblado del programa referencia (`System.Text.Json`, `System.Data.Common`, `Microsoft.CSharp`, `Microsoft.VisualBasic`,
  `System.Windows.Forms.Design`…). La herramienta nueva `build\Recortar` calcula en cada compilación qué ensamblados puede cargar el
  programa siguiendo sus referencias, quita el resto, ajusta los `.deps.json` y al final controla que no falte ninguno (si falta, la
  entrega no se arma). Quedan siempre los que .NET carga por nombre o por ruta: `System.Diagnostics.StackTrace` (líneas en los errores),
  `System.Security.Cryptography.Pkcs` y `System.Diagnostics.EventLog.Messages` (los mensajes del Visor de eventos), y las fachadas.
  La instalada pasa de **148 a 74 MB**.
- **La portable, sin comprimir adentro.** El `.exe` de un solo archivo ya no se comprime por dentro: arranca sin descomprimir .NET en
  memoria, que en un equipo viejo es más rápido y usa menos memoria. Pesa 74 MB (antes 63 MB comprimido, más 8 MB de bibliotecas de WPF
  al lado que no usaba y que ya no van). El `.7z`/`.zip` de la entrega la comprime igual, y como la instalada y la portable llevan los
  mismos archivos, la entrega completa con las dos pesa **unos 26 MB en lugar de 105**.
- **Equipos viejos:** sin el hilo de recolección de memoria en segundo plano (`System.GC.Concurrent=false`): menos memoria e hilos.
- `Publish.ps1` recorta antes de firmar y de calcular `SHA256SUMS.txt`; `EmpaquetarPortable.ps1`, antes de firmar y de la prueba de
  arranque (`--comprobar-arranque`), así en GitHub se abre de verdad la ventana ya recortada.

Pruebas (Pruebas2057.cs): el orden de los pasos en los guiones y lo que queda siempre.

## 2.0.56

Grabación del usuario (06/12/2026 19:32, Windows 11 Pro 26H2, con la 2.0.55): pide un programa de nivel empresarial, confiable y amigable.
La grabación muestra cuatro cosas que no lo eran:

- **«AMD PCI» se contradecía.** Figuraba en «Disponibles (opcional)» (1.0.0.74 → 2.0.0.29) sin poder marcarse, y su detalle decía que Windows
  ya había instalado la 2.0.0.29, que se quedó con la 1.0.0.74 porque la considera mejor y que «no se vuelve a ofrecer»; abajo, «no se
  puede actualizar desde Actualizador». Chocaban dos reglas: la de la 2.0.24/2.0.31 (si Windows eligió el instalado, no se ofrece más) y la
  de la 2.0.49 (lo que falló sigue en «Disponibles» hasta que se actualice). Ahora una fila sabe cuándo es **Windows** el que eligió
  (`KeptByWindows`): eso no es una falla para reintentar, queda en «Al día y sin verificar» con el estado **«Al día (lo eligió Windows)»**
  y el motivo. Las fallas de verdad siguen en «Disponibles», como se pidió el 28/11.
- **Chipset de AMD:** los dispositivos del chipset de AMD (PCI, SMBus, PSP, GPIO, I2C…) dicen ahora que se actualizan con «AMD Chipset
  Software» de amd.com (que la 2.0.55 ya compara), que elige el controlador correcto para cada placa; el del catálogo suele ser de otro modelo.
- **«Compresor WinRAR» figuraba «Al día»** con la versión instalada «Desconocida» y la disponible «Unknown». Cuando el programa no registra
  su versión, winget no puede comparar y no muestra ninguna disponible; eso se tomaba como «coincide» y se copiaba «Unknown». Ahora queda
  «sin verificar» con el motivo, y se lee la versión de su ejecutable para que la página oficial pueda compararla.
- **Filas repetidas y «sin verificar» que tenían respuesta** (ListCleanup, al final de la búsqueda, sólo sobre filas «No verificable»):
  - «Copilot» 158.0.4370.61 aparecía «Al día» y también «No verificable» (otra entrada del registro con el mismo nombre y versión): el mismo
    programa con la misma versión ya comparado no se repite. Con otra versión son dos instalaciones y quedan las dos.
  - «Photos» es la app Fotos de Microsoft Store: si una app de la Store con la misma versión lo incluye en su nombre, queda sólo su fila de
    la Store («Todas las apps de Microsoft Store» la actualiza).
  - «Mozilla Maintenance Service» es el servicio con el que Firefox y Thunderbird se actualizan solos: va con su programa. Firefox al día
    → el servicio también; Firefox con actualización → se dice que se actualiza con él; sin Firefox ni Thunderbird → que quedó de más.

Pruebas nuevas (Pruebas2056.cs) con los casos de la grabación: AMD PCI con el historial del 21/11 y la decisión de Windows del 06/12 (y que
una falla de verdad sigue en «Disponibles»), la pista del chipset de AMD (y no para el video de AMD ni el chipset de Intel), WinRAR sin
versión, Copilot repetido (y una copia de otra versión que queda), Photos, y Mozilla Maintenance Service con Firefox al día, con
actualización y sin Firefox.

## 2.0.55

Captura del usuario (06/12/2026 13:19): AMD Install Manager ofrecía «Chipset Drivers» (78 MB) y Actualizador decía «Nada para actualizar
entre lo que se pudo comparar»: «tiene que ser un programa confiable que realmente busque todas las actualizaciones».

- **AMD Chipset Software se compara con amd.com.** Los controladores se buscaban sólo en Windows Update y en el Catálogo de Microsoft
  Update, y el paquete de chipset de AMD (PCI, SMBus, PSP, GPIO, planes de energía de Ryzen…) no se publica ahí entero: la entrada
  «AMD Chipset Software» quedaba sin comparar. Ahora la versión y el instalador salen de la página de controladores de chipset de amd.com
  (la misma para AM4, AM5 y notebooks; hoy la 8.11.26.148, del 03/12/2026), con otras dos páginas de AMD de respaldo. Se instala sólo
  con la firma de AMD; como AMD no documenta cómo instalarlo en silencio, se abre su instalador (ya verificado) y el resultado se confirma
  releyendo la versión instalada, como con el controlador de NVIDIA.
- **drivers.amd.com** sólo entrega los instaladores a quien viene de www.amd.com: se le manda ese Referer (sólo a ese servidor).
- **Páginas oficiales:** si la misma versión aparece primero sin enlace (el número) y después en el enlace del instalador, se toma el
  enlace (antes quedaba la versión sin instalador).
- AMD Software (Adrenalin) no se agrega: AMD publica una versión distinta según la placa (las Polaris y Vega siguen otra rama), y
  compararla con la última general daría «disponible» sin serlo. Esa la sigue actualizando AMD Install Manager.

Pruebas nuevas (Pruebas2055.cs): el catálogo de AMD Chipset Software (nombre, firma, dominios), la página con el número antes que el
enlace, sólo número, sólo enlace y otro paquete (RAID), y el Referer sólo para drivers.amd.com.

**No probado contra amd.com real desde Linux** (la red de la compilación no llega): si amd.com rechazara la consulta, la fila dice «No se
pudo consultar amd.com» con el motivo, nunca «al día».

## 2.0.54

Pedido del usuario (05/12/2026): auditoría completa como arquitecto: estructura, errores, vulnerabilidades y «mejorar al máximo el
rendimiento para que el procesado sea lo más rápido posible».

Rendimiento:

- **Una conexión por servidor, no una por pedido.** En .NET 8, `HttpWebRequest` arma un cliente HTTP nuevo —conexión TCP y negociación
  TLS nuevas— en cada pedido si hay una verificación de certificados global, si el pedido lleva cookies o si cambia su plazo, y las tres
  cosas pasaban. Medido: 20 pedidos al mismo servidor abrían 20 conexiones. Una búsqueda hace cientos de consultas a los mismos servidores
  (winget, GitHub, Catálogo de Microsoft Update, páginas de fabricantes): cada una pagaba ~100-300 ms de negociación (más en equipos viejos
  y redes lentas) y dejaba un socket esperando. Ahora todo pasa por un cliente compartido (`SocketsHttpHandler`) que reutiliza las
  conexiones (13 pedidos → 1 conexión, en las pruebas). Las reglas no cambian: HTTPS y dirección permitida en cada salto, redirecciones a
  mano, cookies sólo entre los saltos de ese pedido (Epic Online Services), el mismo User-Agent por servidor, el proxy de Windows con sus
  credenciales, el reintento sólo con TLS 1.2 si TLS 1.3 falla y los mismos mensajes de error.
- **Expresiones regulares guardadas ya armadas.** .NET guarda sólo las últimas 15 de `Regex.Match/IsMatch/Replace`; el programa usa unas
  70 distintas dentro de bucles (por programa instalado, por enlace de una página, por línea de winget) y las volvía a analizar en cada
  llamada. Ahora caben 256.
- **Comparaciones de texto exactas.** 131 `StartsWith`/`EndsWith`/`IndexOf` comparaban según el idioma (ICU), más lento y, con algunos
  caracteres invisibles, distinto de lo escrito. Ahora comparan exacto (`StringComparison.Ordinal`), que es lo que se quería en todos
  (direcciones, rutas, salida de winget, HTML). Una prueba revisa que no vuelva a aparecer ninguno.
- Medido y descartado: calcular el SHA-256 de los instaladores con lecturas de 1 MB en vez de las de .NET ganaba un 4 %: no se cambió.

Seguridad:

- **DLL plantada junto a la portable.** Las funciones nativas de Windows (msi.dll, wintrust.dll, advapi32.dll…) se buscaban también en la
  carpeta del programa; la portable corre como administrador desde donde se la deje (Descargas, un pendrive), y una DLL con ese nombre
  puesta ahí se ejecutaba elevada. Ahora se cargan sólo de System32 (en los cinco ensamblados).
- **Entrega de Actualizador:** además de las rutas que salen de su carpeta, se rechaza la que descomprimida pase de 1 GB (un ZIP de pocos
  KB puede inflarse hasta llenar el disco) o que traiga un nombre con «:» (en NTFS escribe un flujo escondido). El instalador interno de
  un ZIP de winget, hasta 4 GB.
- **Respuestas que se cuelgan:** una respuesta que deja de mandar datos se corta a los 90 s (descargas) o al plazo de la consulta, como
  antes; ahora con un vigilante propio, que también detecta el caso en que la conexión cerrada parecía el final del archivo.
- Encabezados de respuesta de hasta 64 KB, como antes (un servidor no puede mandar encabezados sin fin).
- Sin verificación de certificados global: el diagnóstico (por qué Windows rechazó un certificado) va en el cliente compartido. La
  decisión sigue siendo la de Windows, sin excepciones.

**Pendiente (lo tiene que hacer Fede en su PC):** `res\claves-de-firma.txt` sigue sin ninguna clave, así que la firma propia de las
versiones (2.0.46) todavía no está activa: los equipos se actualizan solos con el SHA-256 publicado en el mismo GitHub, que protege de
descargas dañadas pero no de alguien que entre a la cuenta de GitHub. Para activarla: doble clic en `Firmar.cmd` (la primera vez crea la
clave con contraseña, guarda el respaldo y sube la clave pública); desde la versión siguiente, los equipos sólo aceptan versiones firmadas.

Pruebas nuevas (Pruebas2054.cs), con un servidor de prueba que mantiene la conexión abierta: conexiones reutilizadas con plazos distintos
y un POST, cookies entre saltos (y que un pedido nuevo empieza sin ellas), cada salto validado, 404 y 407, una respuesta que se cuelga
(falla en segundos, con su reintento), pedazos de archivo con Range, TLS 1.2/1.3 y certificados, DLL sólo de System32, expresiones
guardadas, entrega con «:» o demasiado grande, y comparaciones exactas. Ajustadas las pruebas de la 1.7.0, la 2.0.18 y la 2.0.45 que
leían el código del transporte viejo.

**No probado en Windows:** compilado y con todas las pruebas pasando en Linux (.NET 8; la red, contra servidores locales). Lo que conviene
mirar en el primer equipo: una búsqueda completa y una tanda de instalaciones, con un proxy de empresa si lo hay.

## 2.0.53

Pedido del usuario (03/12/2026): «que tenga una opción de limpieza del registro de todos los programas y drivers que actualice, así
queda limpio el registro y con la versión última de cada programa y driver».

- **Limpiar el registro al terminar** (casilla nueva en la confirmación de «Actualizar», marcada de fábrica, se recuerda): cuando
  termina la tanda, se borran las entradas que dejaron las versiones anteriores de los programas que se actualizaron bien y los
  paquetes viejos de los controladores que entraron en esa tanda. El resultado queda en el resumen de arriba («Registro: se
  limpiaron 3 entradas viejas. Copia en …»).
- **Más › Limpiar el registro (versiones viejas)…**: lo mismo para todo el equipo (también lo que se actualizó solo o con otro
  programa). Muestra la lista antes: qué se borra, qué versión queda y por qué; lo marcado se borra, con punto de restauración si
  se elige.
- **Consola:** `Actualizador.Cli limpiar-registro [--simular]` y `Actualizador.Cli actualizar --limpiar-registro`.

Qué se considera «sobrante» (y nada más):

- **Programas:** de cada programa (mismo nombre sin la versión ni la arquitectura, mismo editor) queda la entrada de la versión
  más nueva que está instalada de verdad. De las de versiones anteriores se borran las que no tienen nada detrás (su desinstalador,
  su carpeta y su icono ya no existen, o Windows Installer ya no conoce el producto MSI) y las que usan el mismo desinstalador que
  la versión nueva (la actualización se instaló encima: ejecutar ese desinstalador borraría la versión nueva). Una copia vieja que
  sigue instalada con lo suyo (Kingston SSD Manager 1.1.2.6 junto a la 1.5.6.5, Python 3.11 junto a la 3.12) **no se borra**: se
  avisa para desinstalarla desde Configuración › Aplicaciones si ya no se usa. Visual C++ x86 y x64 no se mezclan. Nada en un
  pendrive o unidad de red (no se puede saber si falta).
- **Controladores:** paquetes del almacén de Windows (oemNN.inf) de una versión anterior —o repetidos de la misma— que ningún
  dispositivo usa. Los de pantalla de AMD, que cambian el nombre del .inf en cada versión, se reconocen por el proveedor. Nunca los
  que vienen con Windows, los necesarios para arrancar ni los de impresoras. Se quitan con pnputil **sin forzar**: si un
  dispositivo lo usa, Windows se niega y queda. Después ya no se puede «Revertir al controlador anterior» a esa versión.

Seguridad:

- Sólo claves `…\CurrentVersion\Uninstall\<clave>` (HKLM, HKCU o de una cuenta en HKU); nunca otra parte del registro.
- Justo antes de borrar se relee cada entrada y se vuelve a comprobar todo (si cambió, no se toca). Se guarda una copia con
  `reg export` en la carpeta de datos (`respaldos-registro\<fecha>`, con un LEEME): doble clic en el .reg la vuelve a poner. Sin
  copia, no se borra.
- Política nueva `permitirLimpiarRegistro` / `PermitirLimpiarRegistro` (de fábrica, sí). Cada elemento va al registro de cambios
  y el resumen al Visor de eventos (evento 1104).

- Pruebas nuevas (Pruebas2053.cs). La prueba de la 2.0.52 que buscaba la llamada a la confirmación se ajustó a los dos argumentos
  nuevos.

**No probado en Windows:** se compiló y pasó las pruebas en Linux, con el registro, Windows Installer, `reg export`, pnputil y
`Get-WindowsDriver` simulados. Recomendado la primera vez: «Más › Limpiar el registro…» para revisar la lista antes de borrar.

## 2.0.52

Pedido del usuario (01/12/2026, con la captura de AIMP 5.40.2714 —el propio buscador de AIMP fallaba con «12045 … certificate issue»—):
«varias veces no me detectó ese programa y sí hay actualizaciones; siempre hay que hacer 2 veces la búsqueda porque no reconoce todo la
primera vez; tendría que hacer todo de una sola vez; optimizá las instalaciones: con 40 actualizaciones pendientes tardó casi 2 horas».

Que la primera búsqueda encuentre todo:

- **winget comparaba con un catálogo viejo.** winget actualiza su catálogo solo, en medio de la consulta, cuando tiene más de 5 minutos;
  si esa actualización falla (la red ocupada al empezar, un corte) sólo avisa («Error al intentar actualizar el origen: winget») y compara
  igual con el viejo: faltaban las versiones nuevas, que aparecían en la búsqueda siguiente. Además «winget list» y «winget upgrade»
  corren a la vez y las dos intentaban actualizarlo. Ahora se actualiza UNA vez antes de comparar (`winget source update`, con un
  reintento; no se repite dentro de los 10 minutos), y si igual winget avisa que un origen falló (en castellano, inglés o portugués),
  se actualiza y se repite la consulta. Si ni así, la búsqueda lo dice en sus detalles.
- **Fabricantes: lo que falló por la red se reintenta en la misma búsqueda.** Si la página de un fabricante no respondió a tiempo o se
  cortó, al terminar con los demás se consulta una vez más. Lo que falló por otra cosa (certificado, la página cambió) no se repite.
- **Páginas oficiales: lo mismo.** La que no respondió o se cortó, y la que no se llegó a leer porque se venció el plazo de la etapa, se
  leen de nuevo al final (con lo que queda del plazo y hasta 60 s más).
- **Servidores que no responden (2.0.47):** con UNA búsqueda sin respuesta quedaban 7 días con una sola consulta de 5 s, y un servidor
  lejano (aimp.ru) fallaba así una y otra vez. Ahora la espera corta empieza recién cuando no respondió en búsquedas de 2 días distintos,
  y nunca para la fuente oficial de un fabricante del catálogo.

AIMP:

- Se lee también de la misma página sin «www» (aimp.ru), por si www.aimp.ru no responde. Comprobado con la página de hoy: estable
  5.40.2731 (12/11/2026) con su SHA-256; la 6.00.3098 RC 1 no se ofrece.
- **Sin la página oficial ya no figura «Al día».** Si no se pudo leer la página de un fabricante, quedaba lo que dice winget, que puede ir
  atrasado: AIMP figuraba al día. Ahora esa fila queda «sin verificar» con el motivo («No se pudo leer la página oficial de AIMP
  (aimp.ru): … winget la da al día, pero su catálogo puede ir atrasado»). Lo que winget ofrece para actualizar sigue igual.

Instalaciones más rápidas:

- **winget: mientras se instala un programa, se bajan los siguientes.** Antes era bajar, instalar, bajar, instalar… Ahora, con
  `winget download` de la misma versión, 2 a la vez (1 en modo liviano) y hasta 3 adelante. Cada instalador se deja donde winget busca
  una descarga anterior (%TEMP%\WinGet\<Id>.<Versión>\<sha256>): winget calcula su SHA-256 y lo compara con su catálogo antes de
  usarlo (si no coincide, lo baja él). Si la descarga anticipada falla, winget lo baja en su turno, como antes. Lo que no se usó se borra
  al terminar. No se aplica a la Store, a lo aprovisionado para todos, a Roblox ni a App Installer.
- **Windows Update: las comunes, juntas.** Controladores, definiciones, .NET, la herramienta de software malintencionado… se descargan
  e instalan en una sola sesión de Windows Update (como Configuración › Windows Update), con el resultado de cada una en su fila. Las
  acumulativas (la más nueva primero) y las que Windows pide instalar solas siguen de a una. Si la tanda conjunta falla, de a una.

Todo de una vez:

- **Casilla «Todo de una vez» en la confirmación** (marcada de fábrica, se recuerda): al terminar se busca de nuevo y se instala lo
  recomendado que apareció RECIÉN (una dependencia, lo que destraba una actualización de Windows), hasta 3 vueltas. Lo que estaba en la
  lista y dejaste sin marcar nunca se instala solo (se mantiene lo de la 2.0.8). Las vueltas sólo vuelven a consultar las fuentes donde
  se instaló algo (2.0.25).

- Pruebas nuevas (Pruebas2052.cs). La prueba de la 2.0.8 que exigía que la ventana no repitiera vueltas ahora exige la casilla.

**No probado en Windows:** se compiló y pasó las pruebas en Linux, con winget, Windows Update y la red simulados. La reutilización de la
descarga por winget está tomada de su código fuente (DownloadFlow.cpp, «CheckForExistingInstaller»); si en algún equipo winget no la
reutilizara, lo baja de nuevo y no se pierde nada salvo el tiempo ahorrado. El registro dice «winget usó la descarga anticipada» o «volvió
a bajar el instalador» en cada programa.

## 2.0.51

Diagnóstico del usuario (28/11/2026, 21:58, Pc1, con la 2.0.50): «seguimos con lo mismo» con Logi Options+.

- **Logi Options+: se comprobaba la versión antes de que terminara la instalación.** La 2.0.50 ya lo actualizaba encima con su
  instalador oficial verificado, pero logioptionsplus_installer.exe arranca la instalación y termina enseguida (2,4 s, código 0): la
  instalación sigue en segundo plano con otros procesos, fuera de la carpeta de la descarga. Actualizador miraba el registro en ese
  momento («terminó sin error, pero no cambió nada») y, al volver a intentar, el instalador nuevo chocaba con el que seguía trabajando
  (código 32). Ahora, cuando el instalador termina bien y la versión todavía no cambió, se espera mientras sigan corriendo procesos de
  instalación (el mismo instalador en otra carpeta, o un «…installer/setup/updater…» que arrancó después; no el programa en sí ni los
  procesos de Windows) y hasta un minuto más sin ninguno, con un tope de 15 minutos. Antes de lanzar un instalador también se espera si
  sigue trabajando uno anterior con el mismo nombre, en vez de lanzarlo encima. No se aplica a msiexec (ya espera a Windows Installer).
- Al instalador de Logi se le pide su propio registro (/log, documentado por Logitech) y se guarda en la carpeta de registros
  (instalador-Logitech.OptionsPlus.log), así que entra en el diagnóstico si vuelve a fallar.
- Pruebas nuevas (Pruebas2051.cs).

## 2.0.50

Diagnóstico del usuario (28/11/2026, 21:21, Pc1, con la 2.0.49) y pedido de relevamiento y auditoría completos.

- **Logi Options+ 2.9 → 3.0, la causa real.** El manifiesto de winget de la 3.0.1024647 dice «portable», pero publica el instalador
  oficial (logioptionsplus_installer.exe) con «Silent: /quiet»: un portable no tiene interruptores de instalación. Por eso winget dice
  «otro tipo de instalador» y no lo actualiza, y la reinstalación de Actualizador se cortaba («el instalador es de tipo portable, que sólo
  puede instalar winget»). Ahora un «portable» .exe con interruptores de instalación se trata como el instalador que es. Si además
  registra el programa con la misma clave (ProductCode) que la copia instalada, se actualiza encima con su instalador oficial verificado
  (SHA-256 del catálogo, /quiet), sin desinstalar nada, como lo haría el propio fabricante; si no, sigue la reinstalación verificada.
  (Roblox tiene el mismo error en su manifiesto; ya tenía su propio camino desde la 2.0.20.)
- **GitHub limitó las consultas otra vez** (8 búsquedas en hora y media en dos equipos de la misma red; GitHub admite 60 por hora sin
  cuenta, por dirección IP): UltiMaker Cura quedaba sin comparar y 7-Zip sin su SHA-256. Las consultas de versiones a GitHub
  (releases/latest y la lista de versiones) se guardan en la carpeta del equipo: dentro de los 30 minutos se usa lo guardado sin consultar,
  y si GitHub responde que se pasó el límite se usa lo guardado de hasta 3 días. Lo que sirve para VERIFICAR una descarga (el SHA-256 que
  publica cada versión) y el catálogo de winget no se guardan nunca. Auditoría: elevado, se guardan sólo en una carpeta que únicamente
  pueden escribir SYSTEM y Administradores (C:\Windows\Temp\Actualizador-github), para que un proceso sin elevar no pueda cambiar de
  dónde se bajan los instaladores; si esa carpeta existe con otro dueño o permisos, no se usa.
- La fila de Actualizador decía que una versión nueva «se instala con el Instalar.cmd de esa versión»: desde la 2.0.32 se actualiza solo.
- Mensaje: cuando falla la descarga del instalador oficial al actualizar encima ya no dice «winget no pudo descargarlo».
- Relevamiento del resto del diagnóstico: sin otras actualizaciones con error; las 52 filas sin verificar tienen su motivo (componentes,
  juegos, programas sin fuente de versiones), sin errores del programa. Detalle en docs/AUDITORIA.md.
- Pruebas nuevas (Pruebas2050.cs).

## 2.0.49

Usuario (28/11/2026, 21:01): «cuando algo da falla no tiene que salir de los disponibles; de la única forma que tiene que salir es cuando
se actualiza, si no tiene que estar siempre».

- **Lo que falló no sale de «Disponibles» hasta que se actualiza.** Hasta ahora sólo se cuidaba lo que la búsqueda siguiente dejaba «sin
  verificar» o con error (2.0.41); si la fuente lo daba «Al día» (winget deja de ofrecerlo, una copia vieja que convive con otra, una
  página que no se pudo leer), se iba a «Al día y sin verificar» con la versión vieja. Ahora, en cada búsqueda, con el historial de este
  equipo: si lo último que pasó al actualizar un programa fue una falla y ninguna copia instalada llegó a la versión que se intentó, la
  fila vuelve a «Disponibles» con esa versión y el motivo de la falla. Sale cuando la instalada llega a esa versión (por Actualizador, por
  el propio programa o a mano), cuando se desinstala o si lo ignorás a propósito.
- Pruebas nuevas (Pruebas2049.cs).

## 2.0.48

Diagnósticos del usuario (28/11/2026, 20:16 y 20:23, equipo Pc1).

- **GridCraft, PdfCraft y WordCraft** (Learning Machines): «Falló la instalación con Windows Installer (MSI), 1603 … This app is already
  installed for everyone … pass ALLUSERS=1 to msiexec». Su MSI se instala por defecto para el usuario y la copia instalada es para todos.
  Ahora, si el registro del instalador pide ALLUSERS=1 y lo instalado es para el equipo, se repite con `--custom "ALLUSERS=1"`.
- **Logi Options+** 2.9 → 3.0 (otro tipo de instalador): la reinstalación se cortaba porque el programa no registra cómo desinstalarse en
  silencio. Se usa la forma que documenta Logitech (`logioptionsplus_installer.exe /quiet /uninstall`); y para cualquier programa cuyo
  desinstalador no tenga forma silenciosa, con alguien frente a la pantalla se abre la ventana del desinstalador (sólo la de él: el
  instalador nuevo sigue en silencio), como ya se hacía con el instalador desde la 2.0.44.
- **«Hay otra instalación en curso» (1618):** Microsoft GameInput y los dos Visual C++ fallaron así justo después del SDK de .NET (que
  sigue instalando unos segundos después de terminar), y en la búsqueda siguiente se instalaron sin problema. Ahora se espera a que
  Windows Installer quede libre (hasta 10 minutos) y se repite una vez.
- **Outlook y Teams para todos los usuarios:** al aprovisionarlos Windows respondió «Acceso denegado», pero en la búsqueda siguiente ya no
  figuraban como pendientes. Antes de dar la falla se pregunta a winget qué versión quedó; si ya está la nueva, se da por actualizada y se
  explica el aviso de Windows.
- Visto sin cambios: OneDrive y WindowsAppRuntime.2 «sin actualización aplicable» se actualizaron solos (OneDrive) y por la Store en esa
  misma tanda; en la búsqueda siguiente ya figuraban al día.
- Pruebas nuevas (Pruebas2048.cs).

## 2.0.47

Pedido del usuario (28/11/2026): control y corrección de errores, y que «Acerca de» diga quién hizo el programa. Relevamiento sobre los
registros del diagnóstico (06/11 al 26/11/2026).

- **«Herramienta creada por Federico Bangher»** en «Acerca de» (debajo de la versión) y en `Actualizador.Cli --version`. También en los
  datos del ejecutable (Propiedades › Detalles: compañía, autor, «© 2026 Federico Bangher») y como editor en «Aplicaciones instaladas»
  (antes «Fede»; se sigue reconociendo a sí mismo con los dos).
- **Búsquedas más rápidas: servidores que no responden.** go.acdsystems.com no respondió en NINGUNA de las 57 búsquedas de los registros;
  stellarium.org (19 veces) y pawnio.eu (8) tampoco algunas. Cada vez eran 12 s de espera, una pausa y 12 s más del reintento: la etapa de
  las páginas de cada programa tardaba ~30 s (60 s una vez) por un solo servidor. Ahora el que no respondió dos veces seguidas se
  recuerda 7 días: se consulta una sola vez, con 5 s de espera, y en cuanto vuelve a responder se olvida. El programa de ese servidor
  queda como antes cuando no responde (sin verificar, con el motivo).
- **Tiempos de la búsqueda:** el detalle decía «páginas oficiales» dos veces (el proveedor, casi siempre 0 s, y la etapa que lee la versión
  en la página de cada programa y contrasta con GitHub). La segunda ahora se llama «versión en la página de cada programa y en GitHub».
- Revisado sin cambios: la fila opcional de Microsoft Store termina «sin cambios» cuando la Store no tiene nada (2 veces, correcto); el
  aviso «COM … DISP_E_TYPEMISMATCH» no aparece desde el 21/11; ninguna actualización con error en los registros del 24/11 y 26/11 salvo Epic
  Online Services (2.0.44 y 2.0.45).
- Pruebas nuevas (Pruebas2047.cs).

## 2.0.46

Pedido del usuario (26/11/2026), sobre lo pendiente de la auditoría de la 2.0.44: que alguien que entre a la cuenta de GitHub no pueda
colar una versión falsa. Eligió la firma propia, gratis (el servicio de Microsoft no está disponible para personas de Argentina; un
certificado comercial cuesta y pide licencia de código abierto).

- **Las versiones se firman en tu PC, con una clave que nunca sube a GitHub.** `Firmar.cmd` (doble clic): la primera vez crea la clave
  (RSA de 3072 bits, en el almacén de certificados de Windows, con contraseña), guarda un respaldo `.pfx` con contraseña para un pendrive y
  sube la clave PÚBLICA al proyecto (`res/claves-de-firma.txt`). En cada versión muestra cuál es y quién la publicó, pregunta, baja las
  entregas, comprueba su SHA-256, las firma, verifica cada firma y sube `<entrega>.firma` al lado de cada una.
- **Los equipos sólo se actualizan solos con versiones firmadas**, en cuanto el programa trae una clave pública (compilada adentro, no un
  archivo que se pueda cambiar). La firma se verifica al buscar la versión nueva y otra vez justo antes de instalar, contra lo bajado.
  Sin firma válida, la versión nueva sólo se avisa y el aviso dice por qué. Esta 2.0.46 todavía no trae ninguna clave: funciona como
  antes hasta la primera versión que traiga la tuya.
- `Instalar.cmd` sin el SDK (2.0.44) también exige la firma si el código trae claves.
- GitHub prueba la firma en cada publicación con una clave de prueba (que borra al terminar): lo que firma Windows PowerShell 5.1 tiene
  que aceptarlo el programa.
- Pruebas nuevas (Pruebas2046.cs).

## 2.0.45

Captura del usuario (26/11/2026, 20:55), con la 2.0.44: Epic Online Services 5.4.0 → 5.8.0 «Falló la instalación: Reinstalación cancelada
(no se desinstaló nada): demasiadas redirecciones». La 2.0.44 ya no se frenaba por el modo silencioso, pero no podía bajar el paquete.

- **Redirecciones con cookies.** La dirección de descarga de Epic (onlineservices.epicgames.com/api/cosmos/sdk/download) redirige poniendo
  una cookie y espera recibirla en el salto siguiente; Actualizador sigue cada salto a mano (para validar HTTPS y dominio) pero no guardaba
  las cookies, así que volvía a redirigir hasta agotar los 8 saltos. Ahora cada pedido guarda sus cookies entre sus saltos (sólo para ese
  pedido), se permiten 12 y, si igual se agotan, el error y el registro dicen por qué dominios pasó. Vale para todas las descargas.
- **Si la descarga directa falla, la baja winget.** Antes de desinstalar nada, `winget download` de esa versión exacta (winget es quien baja
  ese paquete cuando instala) en una carpeta privada; el archivo se usa sólo si coincide con el SHA-256 del catálogo, y sigue la misma
  verificación de siempre. Si tampoco se puede, no se toca nada y la fila dice las dos causas.
- Pruebas nuevas (Pruebas2045.cs).

## 2.0.44

Diagnóstico del usuario (26/11/2026, 20:10), con la 2.0.43: «Epic Online Services 5.4.0 → 5.8.0 · Falló la instalación: la versión nueva usa
otro tipo de instalador… No se pudo reinstalar automáticamente: el manifiesto no indica cómo instalarlo en silencio». Y foto de `Instalar.cmd`
del código fuente en otro equipo: «Falta el SDK de .NET 8… Instalá el SDK de .NET 8 x64… y volvé a ejecutar». Más relevamiento y auditoría.

- **Epic Online Services se actualiza.** Su paquete nuevo en winget es un ZIP con un .exe adentro y ningún interruptor: en silencio no se
  puede, y la reinstalación se cortaba ahí. Ahora, como con Npcap (2.0.40), si el instalador del manifiesto no tiene modo silencioso se
  usa su ventana: se baja, se verifica igual (SHA-256 del catálogo, tipo de archivo, firma no revocada), la versión anterior se desinstala
  en silencio como siempre (y con el programa abierto no se toca nada) y el instalador nuevo se abre para completarlo con unos clics. Vale
  para cualquier programa en ese caso, no sólo Epic. Sin nadie frente a la pantalla (revisión programada) o si la política de la empresa no
  permite instaladores con ventana, no se abre nada y la fila dice por qué.
- **`Instalar.cmd` del código fuente ya no exige el SDK de .NET 8.** Desde la 2.0.36 GitHub compila, prueba y publica cada versión: en un
  equipo sin el SDK se baja ESA MISMA versión ya publicada (github.com/federicobangher/actualizador, por HTTPS), se verifica con el SHA-256
  publicado a su lado, se rechaza si trae rutas que salen de su carpeta, el Actualizador.exe de adentro tiene que ser de esa versión y cada
  archivo tiene que coincidir con su SHA256SUMS.txt; después se instala como siempre. Si no se puede bajar, ofrece instalar el SDK como antes.
- **winget fuera del PATH:** en la ventana elevada de `Instalar.cmd` «winget» puede no estar en el PATH (es un alias de la cuenta) y ni se
  ofrecía instalar el SDK. Ahora se busca también en `%LOCALAPPDATA%\Microsoft\WindowsApps` y en el paquete de App Installer.
- **Relevamiento — dos copias del mismo paquete de winget.** «Kingston SSD Manager version 1.1.2.6» y «Kingston SSD Manager x64 1.5.6.5»
  (las dos Kingston.SSDManager) aparecían «Al día» con «Coincide con la última versión publicada en winget», y la 1.1.2.6 no es la última.
  Sigue en «Al día» (ni winget ni Vigía la ofrecen), pero ahora dice con qué copia más nueva convive y que se puede desinstalar si no se usa.
- **Auditoría — aprovisionamiento para todos los usuarios (2.0.42):** se tomaba cualquier copia instalada en una cuenta con ese nombre de
  paquete. Una registrada en modo desarrollador, o firmada por quien la instaló, se habría aprovisionado para todas las cuentas desde el
  Actualizador elevado. Ahora sólo una copia de la Store o de Windows (firma «Store» o «System», nunca en modo desarrollador).
- **Auditoría — GitHub Actions:** las acciones (`checkout`, `setup-dotnet`) se fijan por commit y no por la etiqueta «v4», que se puede
  mover (el trabajo tiene permiso para publicar versiones), y el token no queda guardado en la copia del repositorio. Antes de publicar se
  revisa la sintaxis de todos los guiones con Windows PowerShell 5.1 y se prueba de verdad la descarga verificada de la última versión.
- Pruebas nuevas (Pruebas2044.cs). Detalle en docs/AUDITORIA.md.

## 2.0.43

Grabación del usuario (24/11/2026, 18:43), con la 2.0.42: «Hay 1 actualización disponible» y en «Disponibles» una sola fila, «Microsoft
Visual C++ 2012 Redistributable (x64) - 11.0.50727» (11.0.50727.1 → 11.0.61030), con estado «Al día» y sin casilla para marcar.

- **Arreglado (lo había roto la 2.0.42):** la red de seguridad nueva («lo que tiene una versión más nueva no va a "Al día"») también
  tomaba las filas que quien compara declaró «Al día» a propósito. Esa entrada de Visual C++ 2012 está al día: convive con la 11.0.61030,
  que es la que usan los programas, y queda por compatibilidad. Ahora la red de seguridad sólo mira lo «No verificable» o con «Error»;
  un «Al día» se respeta. Lo de Outlook (lo que falla no pasa a «Al día») sigue igual.
- Prueba nueva con esa fila exacta.

## 2.0.42

Capturas del usuario (24/11/2026): a las 18:14 «Microsoft.OutlookForWindows (para todos los usuarios) 1.2026.922.300 → 1.2026.1026.100: Falló
la instalación»; a las 18:21, otra búsqueda: «Disponibles (0)» y Outlook en «Al día y sin verificar», mientras Vigía la seguía listando.
«Los programas que dan error, después vuelvo a buscar y aparecen donde dice todo al día por más que no esté actualizado».

- **Lo que no se pudo actualizar ya no pasa a «Al día».** Desde la 2.0.29, una app «para todos los usuarios» sin paquete con el cual
  actualizarse se mandaba a propósito a «Al día y sin verificar» y no contaba como pendiente. Ahora sigue en «Disponibles», contada
  como pendiente (igual que en Vigía), con el motivo («Sigue desactualizada: …»); no se marca sola ni con «Marcar todo» (daría el mismo
  error), pero se puede marcar a mano para reintentar.
- **Red de seguridad general:** cualquier fila que diga una versión disponible más nueva que la instalada (las dos comparables) está
  desactualizada, venga de donde venga su estado («Al día», «No verificable» o «Error»): va a «Disponibles» y cuenta como pendiente.
  Lo que el usuario ignoró a propósito no cambia.
- **Outlook, Office Hub y otras apps de la Store «para todos los usuarios» ahora se pueden actualizar** aunque winget no pueda y su
  manifiesto no publique un paquete: si alguna cuenta del equipo ya tiene esa versión (la Store la actualiza en cada cuenta), Windows la
  aprovisiona para todos a partir de esa copia (PackageManager.ProvisionPackageForAllUsersAsync). No se baja nada: es el paquete firmado
  por Microsoft que ya está instalado. Si ninguna cuenta la tiene todavía, la fila lo dice.
- Pruebas nuevas (Pruebas2042.cs).

## 2.0.41

Captura del usuario (24/11/2026): Tor Browser 16.0.1 → 16.0.3 «Pendiente: Se abrió su página (www.torproject.org)»; «ese navegador no
actualiza, me abre la página para descargar, no es la idea, quiero que actualice». Y relevamiento de errores y vulnerabilidades.

- **Tor Browser se actualiza solo.** Antes sólo se comparaba la versión y «Actualizar» abría www.torproject.org. Ahora:
  - la versión y el instalador salen del archivo que consulta la página de descargas de The Tor Project para la arquitectura instalada
    (download-windows-x86_64.json o el de 32 bits; si no responde, el anterior downloads.json);
  - el instalador se baja sólo de torproject.org por HTTPS, tiene que tener el nombre oficial de ESA versión y arquitectura, su SHA-256
    tiene que coincidir con el que publica The Tor Project al lado (sha256sums-signed-build.txt) y su firma digital tiene que ser
    válida, no revocada y de The Tor Project. Sin cualquiera de esas cosas no se ejecuta nada;
  - con Tor Browser cerrado (se ofrece cerrar SÓLO lo que corre desde su carpeta, nunca el Firefox del equipo), su carpeta se aparta
    («Tor Browser (anterior)»), la versión nueva se instala en silencio en la misma carpeta y se comprueba con tbb_version.json;
  - se copian los marcadores, la configuración, los puentes y el estado de Tor (Browser\TorBrowser\Data, sin los archivos de fábrica
    nuevos: torrc-defaults, geoip) y recién entonces se borra la carpeta anterior;
  - si la versión nueva no quedó o no se pudieron copiar los datos, se vuelve todo atrás: la carpeta anterior vuelve a su lugar;
  - en el Escritorio (o cualquier carpeta del usuario) todo eso lo hace un guion que corre como el usuario, sin privilegios de
    administrador; en Program Files, como administrador.
  Deja de ser opcional (violeta): se marca con «Marcar todo» como cualquier actualización verificable.
- **Relevamiento: rutas tomadas de %SystemRoot% en procesos elevados.** Un usuario puede redefinir esa variable en su cuenta y un
  proceso elevado la hereda. Se corrigió en: la entrada de «Aplicaciones» que arma el instalador (quedaba apuntando al powershell.exe de
  esa carpeta, que después ejecutaba un administrador al desinstalar), el borrado al reiniciar del desinstalador (RunOnce, como
  administrador), «Desinstalar Actualizador» de la ventana, y los guiones de la actualización sola (chcp y la carpeta de trabajo).
  Ahora todo usa la carpeta de sistema real de Windows.
- **Relevamiento: «Abrir la carpeta» (Opciones) abría «explorer.exe» por nombre suelto desde la ventana elevada.** Windows lo busca
  primero en la carpeta del programa (en la portable la puede escribir un usuario común) y el Explorador quedaba como administrador.
  Ahora se abre como las demás carpetas: el Explorador de Windows por ruta completa, en la sesión normal del usuario.
- Pruebas nuevas (Pruebas2041.cs).

## 2.0.40

Captura del usuario (23/11/2026), «seguimos con los errores»: Npcap 1.82 → 1.90 «Falló la instalación»: «El instalador verificado
devolvió el código 2; suele significar que no acepta instalarse en silencio…».

- **Npcap se actualiza con la ventana de su instalador.** La edición gratuita de Npcap no se instala en silencio: con /S muestra «Silent
  installation is only supported in Npcap OEM» y termina con el código 2 sin hacer nada (sólo Npcap OEM, que es paga, acepta /S). Ahora
  Actualizador lo baja y verifica como siempre (página oficial, firma de Insecure.Com LLC) y abre directamente su instalador para
  completarlo con unos clics, sin el intento en silencio que fallaba. Por winget, igual (--interactive sólo para esa fila). El resultado
  se confirma por la versión que quedó instalada, como pide Npcap.
- **Un instalador que en silencio se niega (NSIS, código 2) se abre una vez con su ventana** en lugar de dejar la fila en error y pedir
  que se marque «Mostrar la ventana de cada instalador» y se vuelva a empezar.
- Sin nadie frente a la pantalla (consola, revisión programada) o si la política no permite instaladores con ventana, no se abre: la fila
  dice por qué y cómo hacerlo. Si se cancela en la ventana, la fila dice «cancelado en su ventana» y la versión que sigue.
- El código 2 de NSIS se explica en la fila («el propio instalador interrumpió la instalación…»).
- Pruebas nuevas (Pruebas2040.cs).

## 2.0.39

Pedido del usuario (23/11/2026, con captura de la carpeta de la portable): «para qué sirven esos 2 .exe, la idea es que pese lo menos
posible es el portable».

- **La portable pesa casi la mitad: unos 63 MB en lugar de 106.** No trae la consola (Actualizador.Cli.exe, 35 MB: la ventana no la usa;
  sigue en la versión que se instala) ni las bibliotecas nativas de WPF que agregaba .NET (wpfgfx, PresentationNative, PenImc,
  D3DCompiler_47 y vcruntime140 «_cor3», 8 MB: Actualizador es WinForms y no las carga). Se quitan al publicar, antes de armar el
  .deps.json, así .NET no las espera. La actualización sola también baja menos.
- **Al abrir, la portable borra lo que trajeron las anteriores y ya no usa** (la consola y esas bibliotecas): la actualización sola copia
  encima sin borrar. Sólo esos nombres, y sólo si su SHA256SUMS.txt no los lista; «Datos» y cualquier otro archivo no se tocan.
- Antes de entregar la portable se abre de verdad su ventana (Actualizador.exe --comprobar-arranque: carga .NET y WinForms, crea una
  ventana sin mostrarla y dice su versión y dónde guarda los datos). Antes se probaba la consola.
- Pruebas nuevas (Pruebas2039.cs).

## 2.0.38

Relevamiento pedido por el usuario (23/11/2026) antes de presentar Actualizador en el trabajo, y primera prueba de la portable que se
actualiza sola (2.0.37 → 2.0.38).

- **Después de actualizarse, la búsqueda de versión nueva se hace enseguida.** La última consulta (se reusa una hora) la podía haber
  guardado la versión anterior: la portable 2.0.35 guardaba la entrega de la instalada y, pasada a la 2.0.37 a mano, durante una hora
  habría intentado instalarse con esa y fallado. Ahora la consulta guardada por otra versión, o por la otra clase (instalada o portable),
  no se reusa.
- **Lo bajado para actualizarse se borra.** Los guiones abrían Actualizador parados en la carpeta bajada: la nueva arrancaba con esa
  carpeta como carpeta de trabajo y «rd /s /q» no podía borrarla (quedaban unos 60 a 90 MB en C:\Windows\Temp por actualización).
  Ahora salen de ella antes de abrir y de borrar.
- LEEME de la portable y README: la portable se actualiza sola; las versiones se publican solas desde GitHub.
- Pruebas nuevas (Pruebas2038.cs).

## 2.0.37

Pedido del usuario (23/11/2026, con captura): «en el portable se puede hacer que se actualice solo sin que se abra la página».

- **La portable también se actualiza sola.** Antes avisaba y ofrecía abrir la página de GitHub. Ahora baja su propia entrega
  (Actualizador-x.y.z-portable.zip, verificada con su SHA-256), se cierra, copia los archivos nuevos encima de los de su carpeta y se
  vuelve a abrir. La carpeta «Datos» (opciones, historial y registros de cada equipo) no se toca y no se borra nada. Si la carpeta no se
  puede escribir (un pendrive protegido, por ejemplo), sigue avisando como antes.
- Cada versión publicada trae también la portable: el .zip con su .sha256 para la actualización sola y el .7z para usarla a mano.
- El guion de la actualización sola se escribe en UTF-8: las carpetas con acentos funcionan.
- Pruebas nuevas (Pruebas2037.cs).

## 2.0.36

Pedido del usuario (23/11/2026): «que no tenga que descargar nada, como Virtual Pet».

- **Las versiones nuevas se publican solas desde GitHub.** El código está en github.com/federicobangher/actualizador; cuando llega una versión
  que todavía no está publicada, GitHub arma Actualizador en Windows, corre las pruebas y publica la versión (la misma entrega que Publicar.cmd). Los
  equipos la instalan solos al abrir. Publicar.cmd sigue sirviendo para publicar desde una PC.
- **Publicar.cmd decía «No se inició sesión en GitHub» después de «Authentication complete».** Al iniciar sesión, gh configura Git y, si
  Git no está instalado, termina con error aunque la sesión quedó iniciada. Ahora se comprueba la sesión, no el código de salida.
- Sin versiones publicadas, el aviso dice «todavía no hay versiones publicadas» y cómo publicarlas.
- Pruebas nuevas (Pruebas2036.cs).

## 2.0.35

Relevamiento pedido por el usuario (23/11/2026) antes de probar la actualización automática, sobre todo de lo que todavía no corrió en
Windows.

- **«Marcar todo» volvía a marcar lo que ya falló o no quedó.** Las protecciones de hoy (lo que ya se instaló y vuelve a aparecer, lo que
  falla siempre igual, lo «para todos los usuarios» que ya falló) dejaban esas filas sin marcar, pero «Marcar todo» marca también lo
  opcional: con un clic volvían a repetirse. Ahora se marcan sólo a mano (el detalle lo dice); lo que falló una sola vez sí se reintenta.
- **Actualización automática: si la instalación sola no quedó, no se repite en cada apertura.** El guion anota el código del instalador; si
  al volver a abrir sigue la versión anterior (Smart App Control, un archivo en uso, el equipo se apagó), Actualizador dice por qué y
  dónde está el registro, y no vuelve a bajarla e intentarla sola (se puede reintentar desde «Más»).
- **Publicar.ps1 se cortaba en Windows PowerShell 5.1** antes de empezar: con ErrorActionPreference «Stop», redirigir lo que gh escribe en
  stderr («gh auth status» lo hace aun cuando sale bien) es un error que corta el guion. Las consultas a gh y la publicación corren con
  «Continue».
- El .sha256 de la entrega se pide como cualquier archivo («*/*»).
- Pruebas nuevas (Pruebas2035.cs).

## 2.0.34

Al crear el proyecto federicobangher/actualizador (23/11/2026), GitHub respondió «API rate limit exceeded» para la conexión del usuario.

- **La versión nueva de Actualizador se busca sin la API de GitHub.** La API permite 60 consultas por hora sin clave por conexión a internet,
  y todos los equipos de una red comparten la misma: la búsqueda de versión nueva podía fallar justo donde hay más equipos. Ahora se
  usa la dirección común «github.com/…/releases/latest» (GitHub redirige a la última versión) y la entrega y su .sha256 se bajan por
  «…/releases/download/…», que no tienen ese límite.

## 2.0.33

Pedido del usuario (23/11/2026): «en la parte de opciones, una opción de buscar actualización del programa».

- **Opciones › «Buscar actualización de Actualizador»** (antes «Comprobar ahora»): consulta ya y, si hay una versión nueva que se puede
  instalar sola, ofrece instalarla (guarda las opciones, Actualizador se cierra y se vuelve a abrir solo).
- **Más › «Buscar actualización de Actualizador…»**, siempre a mano: dice si está al día o, si hay una nueva, ofrece instalarla.
  Sin esperar la consulta automática de cada hora.

## 2.0.32

Pedido del usuario (23/11/2026): «¿podemos hacer que tenga actualización algo así como hicimos con Virtual Pet? es cansador estar borrando
e instalando cada vez que hay un error». Elegido: GitHub, como Virtual Pet.

- **Actualizador se actualiza solo.** Al abrir (como mucho una consulta por hora) mira la última versión publicada en GitHub
  (federicobangher/actualizador, o lo que diga Opciones). Si es más nueva: baja «Actualizador-x.y.z.zip», la acepta sólo con el SHA-256
  publicado y sólo desde github.com, la descomprime en una carpeta privada (sin rutas que se salgan), comprueba que traiga la versión
  anunciada y la instala en silencio con el instalador de siempre (verifica SHA256SUMS.txt, quita la anterior, comprueba que abra y, si no,
  vuelve atrás). Actualizador se cierra y se vuelve a abrir solo, en menos de un minuto. Si está buscando o instalando, espera: queda en
  «Más › Instalar la versión nueva…». La portable sólo avisa.
- **Publicar.cmd**: publica la versión de la carpeta en GitHub en un solo paso (arma la entrega .7z y la .zip con su SHA-256, instala
  GitHub CLI si falta, pide iniciar sesión la primera vez, crea el proyecto si no existe y sube la versión con las notas de este archivo).
- Opciones › «Versiones nuevas de Actualizador»: vacío ahora es el proyecto de GitHub de siempre (antes, no consultar nada).
- Pruebas nuevas (Pruebas2032.cs).

## 2.0.31

Grabación del usuario (23/11/2026, 12:57, con la 2.0.30): «High Definition Audio Device» seguía en «Disponible (opcional)», 10.0.26100.1 →
10.0.1.42, con «No se instaló: sólo se aplica forzado y no se marcó "Instalar forzados"». El 22/11 se había instalado el controlador del
fabricante y Windows siguió con el genérico incluido con Windows.

- **Ya no se ofrece nada para instalar forzado.** Era el último caso: el controlador del fabricante en lugar del genérico de Windows, cuando
  Windows ya lo rechazó una vez. Sin «forzar» no hacía nada, y forzado Windows suele volver al suyo. Ahora queda «Al día» con el motivo
  (Windows lo considera mejor para ese dispositivo, y funciona) y no se vuelve a ofrecer; la ventana de confirmación ya no muestra
  «Instalar forzados». Tampoco se guarda el paquete para forzarlo después.
- Las fechas de «se instaló el …» se muestran como dd/mm/aaaa.
- 5 comprobaciones nuevas (Pruebas2030.cs).

## 2.0.30

Captura del usuario (23/11/2026, 12:38, con la 2.0.29): winget como servicio ya anda (el origen dice «como servicio, lo mismo que ve
Vigía»), pero «Microsoft.MicrosoftOfficeHub (para todos los usuarios)» quedó «No verificable» con un detalle falso («No figura en winget
ni está en el catálogo de fabricantes…») y Vigía la sigue listando.

- **El detalle de una fila «para todos los usuarios» ya no se reemplaza** por la explicación genérica de lo que no figura en winget.
- **La falla anotada se recuerda por vía** (como servicio o «--scope machine»). La de Office Hub era de la vía de respaldo, de cuando winget
  como servicio no arrancaba en ese equipo; ahora que anda, se intenta una vez como servicio, que es como lo actualizaría el agente de Vigía.
  Si tampoco se puede, queda «sin verificar» con el motivo real y no se reintenta.
- 7 comprobaciones nuevas (Pruebas2030.cs).

## 2.0.29

Grabación y captura del usuario (23/11/2026, 12:21, con la 2.0.28): «en Vigía dice 2 programas, el Actualizador sólo detecta 1 y encima da
error». Vigía: **Microsoft.MicrosoftOfficeHub** (Microsoft.365Copilot) 19.2506.56051.0 → 19.2609.33020.0 y **Microsoft.WindowsAppRuntime.1.6**
1.6.6 → 1.6.9. El Actualizador: sólo Office Hub, con origen «winget (winget, todo el equipo)», y «Falló la instalación»: «winget no tiene una
actualización aplicable… y su manifiesto no publica un paquete MSIX para x64; tampoco un instalador que se pueda ejecutar en silencio».

- **winget como servicio no arrancaba en ese equipo** (el origen lo delata: «todo el equipo» es la vía de respaldo). winget.exe ejecutado
  como SYSTEM, fuera de su paquete, necesita las bibliotecas de Visual C++ (msvcp140.dll, vcruntime140.dll) y las busca en System32: sin
  el «Visual C++ 2015-2022 Redistributable» no arranca (0xC0000135). Ahora el guion pone primero en el PATH la carpeta del paquete de
  Microsoft que las trae (Microsoft.VCLibs.140.00.UWPDesktop, en Program Files\WindowsApps, sólo si está ahí) y se ubica en la carpeta de
  winget.
- **Si igual no anda, se dice** en los detalles de la búsqueda, con el motivo (antes quedaba sólo en el registro).
- **Windows App Runtime 1.6 de todo el equipo no aparecía con la vía de respaldo («--scope machine»)**: se la tomaba por la misma copia que
  la del usuario. Un paquete de Microsoft con una copia por cuenta ahora tiene su fila aparte también ahí.
- **Office Hub para todos los usuarios no tiene con qué actualizarse**: winget no tiene una actualización aplicable y su manifiesto no trae
  ni un MSIX ni un instalador silencioso. Después de comprobarlo una vez, la fila pasa a «Al día y sin verificar» con la explicación
  (es la copia que reciben las cuentas nuevas; la de cada usuario la actualiza la Store; el agente de Vigía la sigue listando porque su
  «winget upgrade --all» tampoco puede) y no se reintenta en rojo.
- 29 comprobaciones nuevas (Pruebas2029.cs).

## 2.0.28

Relevamiento pedido por el usuario (23/11/2026), después de 4 fallas en un día: «espero que mañana no tenga ningún problema en el trabajo».
Las cuatro tenían la misma forma: algo se «instalaba correctamente» (o fallaba siempre igual) y en la búsqueda siguiente volvía a aparecer
igual, marcado, o se descartaba sin decir nada. Cada caso ya tenía su arreglo (2.0.25 a 2.0.27); esto ataja el patrón en todas las fuentes.

- **Red de seguridad con el historial de este equipo, para todas las fuentes** (programas, controladores, Windows Update, Store): si lo
  ofrecido (mismo tipo, nombre y versión) ya se instaló bien en los últimos 30 días y vuelve a aparecer, la fila sigue pero no se marca
  sola y dice cuándo se instaló y qué suele pasar; si quedó «requiere reiniciar» y el equipo todavía no se reinició, queda «requiere
  reinicio» y no se reinstala. Si ya falló 2 veces con esa versión, no se marca sola y muestra el último error; si falló una, se reintenta
  y lo dice. Lo más reciente manda (falló y después se instaló bien: cuenta lo bien instalado).
- **Nada termina la tanda sin resultado**: lo que su fuente no llegó a procesar (quedaba «En cola» o «Instalando») queda «Falló» con el
  motivo.
- **Sin administrador, los controladores y Windows Update que se sacan de la tanda lo dicen** en la fila y en la barra de estado (antes,
  si era lo único marcado, no pasaba nada).
- El archivo de lo que se recuerda de este equipo (controladores no aplicados, pendientes de reinicio, fallas para todos los usuarios) lo
  escriben varias partes: ahora con un candado, para que dos a la vez no se pisen.
- 23 comprobaciones nuevas (Pruebas2028.cs).

## 2.0.27

Grabación del usuario (23/11/2026, 11:50, con la 2.0.26): en cada pasada aparecían las mismas tres filas, se «instalaban» y volvían a
aparecer.

- **Dos «HP Printer (BIDI)» iguales** (Windows Update, `usb\vid_03f0&pid_5a2a&rev_0100&mi_05`, 1.0.0.237): Windows Update publica a veces el
  mismo controlador dos veces. Se muestra una fila.
- **«Instalada correctamente» y en la búsqueda siguiente otra vez «Sin controlador»**: era un controlador para un dispositivo que no tiene
  ninguno (casi siempre una impresora o un escáner USB desconectado o apagado, o una función suya que no se usa). Windows Update lo instala
  en el equipo pero ningún dispositivo lo toma, y lo sigue ofreciendo. Ahora se anota: si vuelve a aparecer, queda «Al día» con la
  explicación (al conectar el dispositivo, Windows lo toma solo) y no se reinstala en cada pasada.
- **«Microsoft.MicrosoftOfficeHub (para todos los usuarios)» fallaba igual en cada pasada.** Si una versión ya no se pudo actualizar para
  todos los usuarios en este equipo, la fila sigue (es lo que lista Vigía) pero no se marca sola y dice por qué falló la vez anterior; se
  puede marcar a mano. Cuando se publica otra versión, se vuelve a intentar sola. La app de cada usuario la sigue actualizando la Store.
- 15 comprobaciones nuevas (Pruebas2027.cs).

## 2.0.26

Grabación del usuario (23/11/2026, 11:20, con la 2.0.25): «mejoró la velocidad pero sigo con el mismo error». **AMD Radeon(TM) Vega 3
Graphics**: instalada la 31.0.21924.61 (del 11/12/2025, la del fabricante del equipo para ese modelo); el catálogo ofrecía la
31.0.21925.3004 (el genérico de AMD, encontrado sólo por el chip). Al tocar «Actualizar», la ventana preguntaba «Instalar forzados»; sin
marcarlo se cerraba y no pasaba nada: la fila seguía «Disponible», sin resultado, búsqueda tras búsqueda.

- **Ya no se pregunta si forzar un controlador del fabricante del equipo: se comprueba solo.** Windows elige primero por cuán exacto es el
  identificador: el del fabricante del equipo (…&SUBSYS_86F1103C) le gana siempre a uno genérico del chip, aunque sea más viejo; y forzado,
  Windows Update vuelve a poner el del fabricante al reiniciar («dice que instala y cuando reinicio sigue igual»). Ahora, al actualizar, se
  baja el paquete y se mira si también es para este modelo: si lo es, se instala normal; si no, no se instala, la fila queda «Al día» con
  la explicación y no se vuelve a ofrecer.
- **Lo que se saca de la tanda ya no desaparece en silencio**: si algo sólo se aplica forzado y no se marcó «Instalar forzados», la fila
  y la barra de estado lo dicen. (Ese caso queda sólo para el controlador del fabricante del dispositivo en lugar del genérico de Windows,
  cuando Windows ya no lo aplicó una vez.)
- **Si un controlador del catálogo se instaló bien y después de reiniciar volvió el de antes** (Windows Update lo reemplazó), la búsqueda
  siguiente lo dice y no lo ofrece de nuevo.
- 9 comprobaciones nuevas (Pruebas2025.cs).

## 2.0.25

Pedido del usuario (23/11/2026): «los drivers de AMD (ATI, Vega…) no instalan bien en algunos equipos: dan errores, o dicen que instala y
cuando reinicio la PC sigue como que no se actualizó».

- **«Dice que instala y al reiniciar sigue igual».** Una instalación que quedaba «requiere reiniciar» no se recordaba: después de
  reiniciar, si Windows seguía con el controlador de antes, la búsqueda siguiente lo volvía a ofrecer y se instalaba otra vez, sin
  resultado. Ahora se anota (catálogo y Windows Update): mientras el equipo no se reinicia, la fila queda «requiere reinicio» y no se
  reinstala; si ya se reinició y el dispositivo sigue con la versión de antes, queda «Al día» con el motivo (Windows prefiere el que tiene)
  y no se vuelve a ofrecer. Se mira el arranque real del equipo: con el inicio rápido de Windows, «Apagar» y prender no aplica los
  controladores, y la fila lo aclara («Reiniciar», no «Apagar»).
- **La extensión no es el controlador.** AMD (y también Intel) publican en el catálogo, para el mismo identificador de la placa de video,
  el controlador («- Display -») y sus extensiones («- Extension -», «- SoftwareComponent -»), a veces con un número más alto. Se elegía
  la extensión: se instalaba «en el dispositivo», el controlador seguía siendo el mismo y la fila decía «se usa después de reiniciar».
  Ahora los complementos no se comparan con el controlador del dispositivo.
- **pnputil 3010 («reiniciar») es del paquete**, que en AMD trae varios INF (chipset, audio, video): si la salida nombra a este dispositivo
  sólo como «está actualizado», no se le instaló nada y la fila ya no dice «se usa después de reiniciar».
- **Antes de instalar se comprueba que el paquete sea para ESTE dispositivo**, con sus identificadores de hardware y compatibles (del
  registro). Un paquete encontrado por el chip puede ser de otro fabricante de equipos y declarar sólo sus modelos: pnputil lo agregaba al
  almacén, ningún dispositivo lo tomaba y la fila daba error (después de bajar cientos de MB en el caso del video de AMD). Ahora queda
  «Al día» con la explicación, no se instala y no se vuelve a ofrecer. Igual si el paquete sólo trae complementos.
- **AMD y ATI declaran sus placas con la revisión** («PCI\VEN_1002&DEV_15D8&REV_C1», Vega 8): forzar un controlador fallaba con «el paquete
  no declara este dispositivo». Ahora se reconoce el chip con su revisión.
- **Video de AMD instalado con AMD Software (Adrenalin, Radeon Software, Radeon Settings).** AMD Software instala el controlador y sus
  componentes (audio por HDMI, Crash Defender, Controller Emulation) como un conjunto y avisa «no es compatible con el controlador
  instalado» si se reemplaza sólo el controlador. Con AMD Software instalado, el catálogo ya no lo ofrece suelto (queda «Al día» con el
  motivo y cómo se actualiza) y la oferta de Windows Update se muestra sin marcar, con la advertencia. Sin AMD Software, como antes.
- **2.0.24 decía que un controlador que Windows no aplicó «no se vuelve a ofrecer», y sólo se cumplía con los genéricos de Windows**: con
  uno de terceros (la captura de «AMD PCI») volvía a aparecer. Ahora se cumple con todos. Y el paquete ya no se guarda en disco cuando no
  se va a ofrecer forzado (un paquete de video de AMD ocupaba cientos de MB por nada).

Pedido del usuario (23/11/2026, 11:00): «tarda mucho en buscar y en instalar, y consume bastantes recursos en equipos viejos».

- **Catálogo de Microsoft Update: cada página se lee de una pasada.** Cada celda de cada fila se buscaba con una expresión nueva sobre
  la página ENTERA (unas 175 pasadas por página de 25 filas, y una búsqueda lee cientos de páginas). Ahora cada fila se lee dentro de
  su propio `<tr>`: con una página de 208 KB, de 33,8 ms a 0,9 ms (37 veces menos procesador). Con eso, en modo liviano el catálogo
  hace 2 consultas a la vez en vez de 1 (es casi todo espera de la red): con una sola, 160 dispositivos llegaban al límite de 8 minutos.
- **«Todo de una vez» ya no repite toda la búsqueda en cada vuelta.** Después de instalar se vuelve a consultar sólo lo que pudo
  cambiar: los programas siempre; Windows Update y el catálogo si se instaló algo de Windows Update, del catálogo o de la herramienta del
  fabricante; esa herramienta (Dell Command | Update tarda minutos) sólo si se instaló algo con ella; la Store si se instaló algo de la
  Store o de winget. Lo demás se muestra como estaba («… (de la búsqueda anterior)» en el resumen de tiempos).
- **Las páginas oficiales y las versiones de los navegadores leídas en los últimos 20 minutos no se bajan de nuevo** (en memoria, con
  tope de 16 MB; un error se vuelve a intentar). Las vueltas de «todo de una vez» y una segunda búsqueda ya no repiten decenas de pedidos.
- **Windows Update descarga mientras se instala lo demás.** Va último en la tanda y recién ahí empezaba a descargar, una por una. Ahora
  las elegidas se descargan juntas en segundo plano desde que arranca la tanda; al llegar su turno sólo se instalan.
- **Después de instalar un programa con winget, si el registro ya muestra la versión nueva no se le pregunta a winget**
  («winget list», un proceso de varios segundos por programa).
- **Controladores del catálogo:** si pnputil no dice que lo instaló en el dispositivo, ya no se esperan 12 segundos mirando el registro.
- 78 comprobaciones nuevas en total (Pruebas2025.cs).

## 2.0.24

Capturas del usuario (21/11/2026) en pc2, pc3 y pc4: «en Vigía sale una cosa y en el Actualizador otra… ya no sé a quién hacerle
caso». Por ejemplo en pc4 Vigía listaba 5 (Outlook, VCLibs 14, Windows App Runtime 1.5 y 1.6, Teams) y el Actualizador sólo Outlook y
Teams, como opcionales.

**La regla desde esta versión: todo lo que lista Vigía aparece en el Actualizador, con el mismo nombre y marcado.** El Actualizador
muestra además lo que Vigía no revisa (controladores, Windows Update, las apps de tu usuario).

- **Se quitó la regla de la 2.0.22** que daba «al día» la copia vieja de un marco (VCLibs, Windows App Runtime) cuando tu usuario ya tenía
  la nueva. Era cierto para tu usuario, pero Vigía cuenta la copia que ve winget como servicio, y esa se puede actualizar: en la
  captura de pc2, después de que el Actualizador instaló Teams como servicio, Vigía dejó de listar VCLibs y Windows App Runtime 1.4/1.5.
- **Un paquete de Microsoft de la Store tiene una copia por cuenta** (la tuya y la que ve el servicio). Antes, si tu usuario también tenía
  una actualización para el mismo paquete, la fila del servicio no se mostraba (en pc4, Windows App Runtime 1.6). Ahora aparecen las dos:
  la tuya y «… (para todos los usuarios)». Un programa común (del registro: Edge, Chrome, PDF24) es una sola instalación y sigue en una
  sola fila.
- **Mismo nombre que Vigía**: «Microsoft.WindowsAppRuntime.1.6 (para todos los usuarios)», «MSTeams (para todos los usuarios)».
- **Marcadas**: lo que ve winget como servicio entra en «Marcar todo» (antes Outlook y Teams quedaban opcionales si tu usuario no los tenía).
- **Controladores que Windows no aplica** (captura de pc3: «AMD PCI · Falló la instalación · Windows no lo aplicó»): no es un error. Windows
  se queda con el que tiene porque lo considera mejor; ahora la fila queda «Al día» con esa explicación, sin rojo, y no se vuelve a ofrecer.
- 22 comprobaciones nuevas (Pruebas2024.cs), con las listas de las capturas.

## 2.0.23

Pedido del usuario (21/11/2026): relevamiento y auditoría completa, corregir todos los errores y optimizar.

- **Error grave en «winget como servicio» (2.0.21 y 2.0.22): un resultado correcto se leía como falla.** El guion que corre como SYSTEM
  guardaba el código de winget con `echo %ERRORLEVEL%> archivo`. Cuando winget termina bien el código es 0, y la línea queda
  `echo 0> archivo`: cmd lee `0>` como redirección de la entrada, el archivo queda vacío y el código se leía como -1. Con eso:
  - toda actualización como servicio que salía bien se tomaba como fallida, y se repetía con `--scope machine` (que respondía «winget no
    encontró el paquete instalado») y después por la vía directa: así salían en rojo las filas de Windows App Runtime en pc7;
  - una consulta sin novedades (sin tabla) se descartaba y se repetía con `--scope machine`: un proceso de winget de más en cada
    búsqueda.
  Ahora la redirección va adelante (`>archivo echo %ERRORLEVEL%`), y una prueba revisa cada línea del guion como la leería cmd con los
  códigos 0 a 9.
- **Si winget terminó bien, la fila queda «Actualizada»** aunque winget todavía liste la versión vieja (un marco convive en varias
  versiones; la fila lo explica). Antes se volvía a instalar por la vía directa, y con un programa común (PDF24) eso repetía su instalador
  sin necesidad. «Reiniciar para terminar» (0x8A150109/0x8A15010B) también cuenta como actualizada, «requiere reiniciar».
- **Revisión con los analizadores de código de .NET** (todas las reglas) sobre el motor y la base: sin fugas de procesos ni de
  respuestas HTTP, sin esperas sin plazo, sin comparaciones dependientes del idioma en lo que importa. Lo que marcaron y no son
  errores (SHA-1 para verificar lo que publica TLauncher, TLS 1.2/1.3 fijados a propósito en Windows viejos) queda documentado en
  docs/AUDITORIA.md.
- 64 comprobaciones nuevas (Pruebas2023.cs).

## 2.0.22

Captura del usuario (21/11/2026, pc7, con la 2.0.21): «Hay 6 actualizaciones · 4 con error»: **WindowsAppRuntime.1.4/1.5/1.6
(para todos los usuarios) · winget no encontró el paquete instalado; y su manifiesto no publica un paquete MSIX para x64**, y **Roblox
«terminó (código 0) pero sigue la 0.740.0.7400927»**.

- **Windows App Runtime (y cualquier paquete que ve winget como servicio).**
  - Se instalaba con `--scope machine`, que busca entre los paquetes aprovisionados; pero como servicio el paquete está en lo que ve
    SYSTEM, así que winget respondía «no encontró el paquete instalado» (0x8A150014). Ahora se actualiza primero tal cual se vio (como
    servicio, sin `--scope`, lo mismo que el `winget upgrade --all` del agente de Vigía) y recién si no anda, con `--scope machine`.
  - El respaldo sólo sabía aprovisionar un `.msix`, y Windows App Runtime se publica con su instalador oficial
    (`WindowsAppRuntimeInstall-x64.exe --quiet`, que como administrador instala y aprovisiona para todo el equipo). Ahora, si el
    manifiesto no trae un `.msix`, se usa ese instalador: bajado por HTTPS, aceptado sólo con el SHA-256 del catálogo (lo mismo que
    exige winget) y con los interruptores del manifiesto.
  - Un marco de ejecución (VCLibs, Windows App Runtime, UI.Xaml) convive en varias versiones y las apps usan siempre la más nueva. Si tu
    usuario ya tiene la publicada, la copia vieja que ve winget como servicio queda **«Al día»**, con la explicación (Windows la quita
    sola cuando ninguna app la usa), en vez de una actualización que no hace falta. Si después de instalar winget como servicio todavía
    lista la vieja, la fila queda «Actualizada» y lo explica, sin rojo.
- **Roblox (pc7).**
  - Se busca en todas sus carpetas: la de su entrada en «Aplicaciones», la del usuario y las de Program Files. Si Roblox se instaló
    alguna vez como administrador vive en Program Files, y el instalador ejecutado como usuario dejaba la versión nueva en otra carpeta:
    la vieja seguía igual. Ahora, si está en Program Files, el instalador corre como administrador.
  - Si en silencio no deja la versión nueva, se ejecuta otra vez **con su ventana** (la del propio instalador de Roblox, que baja la
    versión y se cierra sola). No se abre ninguna página.
  - Si ni así, la fila dice el último paso que anotó el instalador (`InstallerInfo.log`) y qué hacer.
- 16 comprobaciones nuevas (Pruebas2022.cs), con el manifiesto real de Windows App Runtime 1.4.7.

## 2.0.21

Capturas del usuario (21/11/2026, con la 2.0.20): en **pc6** Vigía decía «3 programas con versión nueva» (Microsoft.Outlook
1.2025.829.200 → 1.2026.812.100, Microsoft.Teams 25255.703.3978.7153 → 26288.2004.5269.3420 y PDF24 11.34.0 → 11.35.0) y el
Actualizador «Nada para actualizar»; en **pc7**, «Roblox Player 0.740.0.7400927 → 0.747 · Falló la instalación · El instalador oficial
de Roblox terminó…». Además: que consuma menos, para usarlo en equipos más viejos.

- **Lo que ve Vigía, ahora también acá.** El agente de Vigía corre `winget upgrade` como servicio (cuenta SYSTEM), y winget ve ahí
  otra lista que la de tu usuario y que la de `--scope machine` (lo que probó la 2.0.20, que en pc6 no mostró nada). Ahora el
  Actualizador ejecuta exactamente esa misma consulta como SYSTEM, con una tarea programada que se crea, se ejecuta una vez y se borra
  (sólo si la ventana corre como administrador). Lo que difiere de lo tuyo aparece como «… (para todos los usuarios)» y se actualiza en
  ese mismo contexto: con `--scope machine` (un paquete MSIX se aprovisiona para todo el equipo) o, si winget no tiene instalador para
  todo el equipo (un programa común como PDF24), sin él. Se confirma volviendo a preguntar como servicio. Si no se puede (sin el
  Programador de tareas), se usa `--scope machine` como antes.
  - Seguridad: el guion que corre como SYSTEM está en una carpeta privada (sólo Administradores y SYSTEM) y el winget.exe tiene que ser
    el de App Installer en `Program Files\WindowsApps` (sólo lo escribe Windows); nunca el alias de la carpeta del usuario.
- **Roblox (pc7).** El instalador de Roblox se vuelve a abrir a sí mismo (en su `InstallerInfo.log`: «Installer started» y enseguida
  «Restarted» con otro proceso): el primero termina con código 0 al instante y el segundo recién empieza a bajar la versión. La 2.0.20
  confirmaba ahí y veía la 0.740. Ahora espera a que termine de verdad (hasta 10 minutos): cuando aparece la versión nueva, cuando su
  registro dice «SUCCESS» o un error (que pasa a la fila), o cuando ya no queda ningún instalador de Roblox abierto.
- **Equipos viejos (modo liviano).** Con 4 procesadores lógicos o menos, o menos de 6 GB de memoria, la búsqueda hace lo mismo con menos
  cosas a la vez:
  - winget de a un proceso (antes tres juntos: la lista, las actualizaciones y la de todo el equipo) y una búsqueda por nombre a la vez
    (antes cuatro procesos de winget);
  - dos páginas oficiales y dos consultas a GitHub a la vez (antes seis), una al Catálogo de Microsoft Update (antes tres);
  - winget, Windows Update y la herramienta del fabricante, de a uno.
  - `ACTUALIZADOR_LIVIANO=1` (o `0`) lo fuerza. El registro dice al empezar qué equipo es y si usa el modo liviano.
- **En todos los equipos:**
  - las búsquedas por nombre en el catálogo de winget se guardan 3 días (antes 12 horas): en pc6 eran 35 procesos de winget en cada
    búsqueda;
  - las búsquedas corren con prioridad baja (debajo de la ventana y de lo que estés usando);
  - sin nada en curso, la ventana se refresca una vez por segundo (antes cuatro, siempre).
- 39 comprobaciones nuevas (Pruebas2021.cs), con las tablas de las capturas.

**Pendiente de comprobar en Windows:** winget como SYSTEM con la tarea programada (es lo mismo que hace el agente de Vigía en pc6; si
no anduviera, el registro dice «winget como servicio no respondió» y se usa `--scope machine`). Lo que vio queda en
`logs\winget-upgrade-servicio.txt`.

## 2.0.20

Capturas del usuario (21/11/2026, con la 2.0.19): el agente de Vigía listaba **5 paquetes con versión nueva que el Actualizador no
mostraba** (Microsoft.VCLibs.Desktop.14, Microsoft.WindowsAppRuntime.1.4/1.5/1.6 y Microsoft.Teams.Free), y **Roblox Player
«Desconocida → 0.747 · Falló la instalación · winget no tiene una actualización aplicable»**. El pedido: controlar todo, auditoría
completa y corregir todos los errores. Se revisaron también los registros y el diagnóstico reales de un equipo (Windows 11 26H2).

- **Los controladores no se revisaban nunca (el error más grave).** Todas las consultas a WMI fallaban con 0x80020005 («Los tipos no
  coinciden»): a los parámetros opcionales se les pasaba `null` (VT_EMPTY), que WMI no acepta donde espera un objeto. En los registros
  aparece en cada búsqueda (32 veces) y el historial no tiene ni una fila de controladores. Se pasan como «omitidos» (lo mismo que hace
  VBScript), y si WMI por COM fallara igual, la consulta se repite con `Get-CimInstance` de PowerShell. Si aun así no se pueden leer los
  controladores, ahora la búsqueda lo dice (antes la lista salía sin ninguno, como si estuvieran todos al día). Esto arregla también
  «Fabricante del equipo» (Dell/HP/Lenovo), el Centro de seguridad y el punto de restauración.
- **Apps de Windows para todos los usuarios (la captura de Vigía).** El agente de Vigía corre winget como servicio y ve las copias de
  Windows «aprovisionadas» (las que reciben las cuentas nuevas y las que todavía no se actualizaron). `winget upgrade` sin más sólo mira
  las del usuario. Ahora se consulta también `winget upgrade --scope machine` (al mismo tiempo que lo demás) y aparecen como
  «… (para todos los usuarios)». Se actualizan con `--scope machine`, que aprovisiona la versión nueva para todo el equipo; en Windows
  anteriores a 24H2, donde winget no puede (0x8A150113), se aprovisiona directamente el paquete oficial del mismo manifiesto, verificado
  con su SHA-256. Los marcos (VCLibs, Windows App Runtime, UI.Xaml) se marcan solos; una app que tu usuario no tiene (Teams) no, porque
  al aprovisionarla también se te instala.
- **Roblox.** El paquete de winget pasó de «exe» a «portable» (desde la 0.70x): winget ya no puede actualizar un Roblox instalado con su
  instalador y responde 0x8A15002B siempre. Además Roblox no registra su versión. Ahora la versión sale de `RobloxPlayerBeta.exe` de su
  carpeta de versiones (si ya está al día, no se ofrece), y se actualiza con su instalador oficial (`RobloxPlayerInstaller.exe` de
  setup.rbxcdn.com, SHA-256 del catálogo y firma de Roblox Corporation) ejecutado como tu usuario, en silencio.
- **Claude «Falló: no cambió nada» estando en la última.** Claude (y otras apps de Electron que se actualizan con Squirrel: Discord,
  Slack…) guarda cada versión en una carpeta «app-6.28899.2» y su entrada en «Aplicaciones» quedaba en la 6.6395.0.0: winget la ofrecía
  en cada búsqueda. Ahora esa carpeta dice la versión real y la fila queda «Al día» con la explicación.
- **Programas instalados sólo para tu usuario (Ollama 0.40.16 → 0.40.17 abría ollama.com).** Con la ventana como administrador no se
  instalaban «por seguridad». Ahora el instalador verificado (SHA-256 y la misma firma que lo instalado) se ejecuta **como tu usuario, sin
  elevar**: así no hay nada que aprovechar y el programa se actualiza en vez de abrir la página.
- **Windows Update:**
  - «Descarga de hasta 90,5 GB» en la acumulativa: desde 24H2 Windows informa la suma de todos sus archivos. Por encima de 10 GB se muestra
    el mínimo que informa Windows o «según lo que le falte a este equipo».
  - Con dos acumulativas de la misma compilación marcadas (la de seguridad 26300.9974 y la preliminar 26300.10075), se instala primero la
    más nueva; la anterior queda «incluida» (la de seguridad había fallado con 0x800F081F y la preliminar, que la incluye, se instaló bien).
  - Los errores más comunes dicen qué hacer: 0x800F081F/0x800F0831/0x80073712 (archivos de componentes dañados: `DISM /Online
    /Cleanup-Image /RestoreHealth` y `sfc /scannow`), 0x800F0922, disco lleno, descarga incompleta.
- 99 comprobaciones nuevas (Pruebas2020.cs) con los datos reales: los manifiestos de winget-pkgs de Roblox 0.747, VCLibs 14.0.33728.0 y
  Teams 26149.701.4759.8860, y la tabla de la captura de Vigía.

**Pendiente de comprobar en Windows** (desde donde se compiló no hay Windows):
- La lectura de WMI con los parámetros omitidos (si no anduviera, la vía de PowerShell la reemplaza y el registro lo dice con
  «la consulta se hizo con PowerShell»). Es la primera versión 2.0 en la que los controladores se comparan de verdad.
- `winget upgrade --scope machine` sobre los paquetes aprovisionados (el procedimiento sale del código de winget-cli:
  `FindProvisionedPackages` y `AddPackageMachineScope`).
- Que el instalador de Roblox termine solo con `-install -silent` (son los interruptores que usó el manifiesto oficial de winget mientras fue
  de tipo «exe»). Si no deja la versión nueva, la fila lo dice; Roblox igual se actualiza solo al abrirlo.
- Claude: la carpeta «app-…» se supone por el instalador de Squirrel (`ProductCode: AnthropicClaude`); si la instalación fuera otra, la
  fila sigue como antes.

## 2.0.19

Captura del usuario (17/11/2026, con la 2.0.18): **TLauncher 2.9381 → 2.9382 «Pendiente: Se abrió su página (tlauncher.org): descargá e
instalá la 2.9382 desde ahí»**, igual que pasaba con CrystalDiskInfo. El pedido: que todo se actualice sin abrir la página.

- **TLauncher se actualiza desde acá, sin abrir tlauncher.org ni su ventana de actualización.** TLauncher usa el arranque de código
  abierto starter4j: lo que hace su botón «Actualizar» es anotar la versión nueva en `%APPDATA%\.tlauncher\starter\starter.json`; al
  abrirse, el arranque baja los archivos de esa versión verificando el SHA-1 que publica `appConfig.json`. Actualizador hace exactamente
  eso: lee `appConfig.json` de repo.tlauncher.org (o del alternativo, repo.fastrepo.org), baja los archivos que faltan (el programa y
  sus dependencias), **sólo los guarda si el tamaño y el SHA-1 coinciden** y, recién con el programa verificado en su lugar, anota la
  versión en `starter.json` (deja una copia del anterior). La próxima vez que lo abrís ya está en la versión nueva y no pregunta nada.
  - Sin la «oferta opcional» de programas de terceros que trae la ventana de TLauncher (la de la captura de la 2.0.16 ofrecía Avast
    Secure Browser).
  - La fila entra en «Marcar todo» (antes era opcional, en violeta) y no pide ejecutar como administrador: se escribe en el perfil del
    usuario.
  - Si TLauncher está abierto, la ventana de confirmación ofrece cerrarlo (también su Java, que corre desde la carpeta del arranque):
    abierto, al cerrarse volvería a anotar la versión vieja.
  - Si ningún servidor da el archivo del programa con el SHA-1 publicado, no se cambia nada y la fila dice el motivo. Lo que no se pudo
    bajar de las dependencias lo completa el propio TLauncher al abrirse (verificándolo igual) y la fila lo dice.
  - Si TLauncher nunca se abrió en el equipo (no hay `starter.json`), la fila lo dice: en ese caso, al abrirlo baja directamente la
    última versión.
- Seguridad (detalle en docs/SEGURIDAD.md): sólo HTTPS de tlauncher.org y fastrepo.org (el tercer servidor que lista TLauncher es HTTP y
  se descarta); todo dentro de la carpeta del arranque (rutas con `..`, absolutas, `starter.json` o nombres reservados se rechazan) y
  nada se escribe si hay un enlace (unión o enlace simbólico) en el camino, porque Actualizador corre como administrador.

**Pendiente de comprobar en Windows:** la actualización real de TLauncher 2.9381 → 2.9382. Desde el entorno donde se compiló no se puede
llegar a repo.tlauncher.org; el procedimiento sale del código fuente de starter4j (github.com/gdevby/starter4j) y de un registro real de
TLauncher (que confirma la carpeta `.tlauncher/starter` y los servidores). Si fallara, la fila dice el motivo exacto y TLauncher queda
como estaba.

## 2.0.18

Captura del usuario (15/11/2026, con la 2.0.17): **CrystalDiskInfo 9.9.4 → 9.9.5 seguía «Pendiente: Se abrió su página (crystalmark.info)»**.
La 2.0.17 decía resolverlo y no lo hacía: sus pruebas simulaban que crystalmark.info y SourceForge redirigen al archivo, y nunca se
comprobó contra los servidores reales. Lo que hacen de verdad:

- **SourceForge**, a todo lo que se presenta como navegador, responde una página («Your download will start shortly…») que baja el
  archivo con JavaScript. Su soporte lo indica: hay que seguir las redirecciones y **no** usar un User-Agent de navegador. Actualizador se
  presentaba como «Mozilla/5.0 (compatible; Actualizador…)», así que recibía siempre esa página, por winget-pkgs y por la página oficial.
- **crystalmark.info/redirect.php** no redirige: responde «Redirecting… Please wait…» con un botón «Download Now» a SourceForge
  («…/CrystalDiskInfo9_9_5.exe/download»), un enlace que no termina en .exe y no se reconocía.

Arreglos:

- **SourceForge con User-Agent de herramienta de descargas** («Actualizador/2.0.18 (Windows; descargas)», como winget, wget o curl):
  responde la redirección al servidor espejo, en la búsqueda y en la descarga. Los demás sitios siguen con el de siempre.
- **Páginas intermedias**: el botón de «Redirecting…» (enlaces «archivo.exe/download»), la redirección por JavaScript y, si SourceForge
  igual respondiera su página de espera, el espejo que nombra esa página («https://ESPEJO.dl.sourceforge.net/project/…»). Hasta 3 saltos,
  sin volver sobre una página ya vista; cada salto por HTTPS.
- **Segunda oportunidad al tocar «Actualizar»**: lo que en la búsqueda quedó para abrir su página vuelve a buscar su instalador antes de
  abrirla; si aparece, se instala verificado como cualquier otro. El programa abierto se ofrece cerrar en la ventana de confirmación
  (también lo que corre desde su carpeta: CrystalDiskInfo queda en el área de notificación).
- **Si igual hay que abrir la página, la fila dice por qué** («No se pudo bajar el instalador solo (motivo). Se abrió su página…»).
  Con la 2.0.17 sólo decía «Se abrió su página» y no había forma de saber qué había fallado.
- Las pruebas nuevas simulan los servidores como responden de verdad (según el User-Agent, con la página «Redirecting…» y la de
  espera de SourceForge), no como se suponía.

Auditoría (detalle en docs/AUDITORIA.md):

- **Tiempo máximo de 2 s para todas las expresiones regulares del proceso**: se aplican a páginas de internet de hasta 4 MB; un texto
  armado a propósito podía trabar una búsqueda indefinidamente (ReDoS). Todas las pruebas corren con ese tope.
- **El lector de manifiestos YAML** rechaza archivos de más de 2 MB o con más de 64 niveles: antes, uno con miles de niveles agotaba la
  pila y cerraba el programa sin aviso.

**Pendiente de comprobar en Windows:** la instalación real de CrystalDiskInfo 9.9.5. Desde el entorno donde se compiló no se puede
llegar a crystalmark.info ni a SourceForge; su comportamiento se comprobó leyendo las páginas reales y la documentación del soporte de
SourceForge. Si fallara, la fila ahora dice el motivo exacto.

## 2.0.17

Captura del usuario (15/11/2026): **CrystalDiskInfo 9.9.4 «Pendiente: Se abrió su página (crystalmark.info): descargá e instalá la 9.9.5
desde ahí»** y la fila de Microsoft Store «Instalando…» durante minutos. El pedido: «varios programas no se actualizan, sólo abren la
página para descargar la actualización; la idea es que sea más fácil y rápido, no más lento», y revisar por qué las instalaciones
tardan tanto.

Programas que abrían su página: ahora se instalan desde acá.

- **Cuando la página oficial publica una versión que winget todavía no tiene, se busca su instalador** (antes la fila quedaba
  «opcional» y «Actualizar» abría la página). Era el caso de la captura: la 9.9.5 salió ese mismo día y el catálogo de winget seguía
  en la 9.9.4. Se busca, en este orden:
  1. **El manifiesto de esa versión en winget-pkgs**, por si el repositorio ya la tiene y el catálogo de este equipo todavía no:
     mismo instalador y misma comprobación (su SHA-256) que usaría winget.
  2. **La dirección del instalador de la versión anterior con la versión nueva en su lugar**
     («…/9.9.4/CrystalDiskInfo9_9_4.exe» → «…/9.9.5/CrystalDiskInfo9_9_5.exe»; también «npp.8.6.8» → «npp.8.6.9» y
     «winrar-x64-701» → «710»), comprobando que el archivo exista y sea un instalador (se piden sólo sus primeros bytes). Se instala con
     los interruptores del manifiesto de winget.
  3. **Los enlaces de la página oficial**, también los de su página de descargas y los que pasan por una redirección
     («redirect.php?product=CrystalDiskInfoInstaller») o por una página de espera (SourceForge). Nunca un portable, el código fuente,
     una beta ni **otra edición** del programa: en crystalmark.info, «CDI» de la portada es la edición con publicidad y no se toma; se
     toma «Installer» de la edición estándar (o el de Shizuku, si la instalada es ésa).
- **La verificación no se afloja:** se descarga por HTTPS y sólo se ejecuta con firma digital válida, no revocada y del mismo fabricante
  que el programa instalado (o con el SHA-256 del catálogo de winget), que diga ser de este programa y nunca de una versión anterior
  a la instalada. La fila entra en «Marcar todo» sólo si el archivo es, comprobado, el de esa versión.
- **Si el autor no firma** (ni lo instalado ni el instalador tienen firma): se instala sólo si lo instalado tampoco está firmado
  (comprobado en sus ejecutables), la página se leyó por HTTPS, y el archivo dice ser de este producto y **exactamente** de la versión
  publicada (un .msi, además, de la misma familia que lo instalado). Es el mismo archivo que bajarías a mano de esa página. Se
  puede prohibir con la política `permitirInstaladoresSinFirma`.
- **Un instalador que no tiene modo silencioso** (ni Inno Setup, ni NSIS, ni MSI), ya verificado, **se abre con su ventana** en vez
  de mandarte a la página a bajarlo. No desde la consola ni la revisión programada, ni si la política no permite ventanas.
- **La página se abre sólo si no se pudo**: no se encontró el archivo, no se pudo verificar o la descarga falló. La fila dice el
  motivo («No se pudo instalar sola (está firmado por «X» y el programa instalado por «Y»). Se abrió su página…»). Si el instalador
  llegó a ejecutarse y falló (el programa estaba abierto), queda ese error y no se abre nada.

Por qué tardaba:

- **Microsoft Store: se esperaban siempre 4 minutos cuando no había nada para actualizar** (lo más común: la fila se marca sola cada
  12 horas). Ahora se le pregunta a la propia Store qué tiene en su cola de descargas e instalaciones (sólo lectura): con la cola
  vacía dos veces seguidas y sin versiones que cambien, termina en **menos de un minuto**. Mientras tiene algo en curso, la fila
  dice cuántas apps. Si no se puede consultar la cola, 2 minutos en vez de 4.
- **La Store se actualiza mientras se instala lo demás.** Va después de winget (winget es una app de la Store: si la Store la
  actualiza mientras winget trabaja, lo corta) y en paralelo con navegadores, fabricantes, controladores y Windows Update. Antes todo
  eso esperaba a que la Store terminara.
- **Instalador oficial: hasta 90 segundos «Instalando» para terminar en error.** Después de ejecutar el instalador se releía la
  versión 30 veces cada 3 segundos; cuando el instalador no había hecho nada (el programa abierto) se esperaba todo ese tiempo. Ahora
  20 segundos como mucho, mirando cada segundo: el instalador y los procesos que deja ya terminaron para entonces.
- **winget: más de un minuto por programa cuando la versión no llegaba.** Se le preguntaba a winget hasta 8 veces («winget list» tarda
  varios segundos cada vez) con 4 segundos de pausa. Ahora se mira el registro (milisegundos) hasta 20 segundos y a winget una sola
  vez más.

Sin cambios: lo que abre su página a propósito (TLauncher, FortiClient administrado, DAEMON Tools, juegos) sigue igual, y una copia
portable no se pisa con un instalador.

**No probado en Windows:** esta versión se compiló y pasó las pruebas en Linux (3.675), con la red y los instaladores simulados. La
consulta a la cola de la Store (PowerShell) y la instalación real de CrystalDiskInfo 9.9.5 no se pudieron ejecutar acá; si la consulta
no funcionara en un equipo, se sigue midiendo por tiempo (2 minutos).

## 2.0.16

Captura del usuario (13/11/2026): **TLauncher 2.9323 «No verificable» mientras el propio TLauncher avisaba «¡Nueva actualización
encontrada! 2.9381»**, y el pedido de una auditoría completa de la versión que se instala y de la portable.

- **TLauncher: se compara con la misma fuente que consulta el propio TLauncher.** winget no lo tiene y la portada de tlauncher.org
  nombra una versión vieja (2.9307). Su arranque (starter4j, de código abierto) baja `appConfig.json` de repo.tlauncher.org y compara
  `appVersion` con la versión que anota en `%APPDATA%\.tlauncher\starter\starter.json`: Actualizador hace lo mismo. Con la captura:
  «Actualización disponible: 2.9323 → 2.9381». Si repo.tlauncher.org no responde, se lee de repo.fastrepo.org (el servidor
  alternativo que usa TLauncher).
- **La versión instalada de TLauncher es la real.** TLauncher se actualiza solo dentro del perfil y «Aplicaciones» se queda con la
  versión del día que se instaló: después de actualizarlo seguía figurando desactualizado para siempre. Ahora manda `starter.json`
  (del perfil donde está instalado, del usuario actual o de las demás cuentas); sin ese archivo, se compara con el registro.
- **No se instala desde acá:** «Actualizar» abre tlauncher.org y la fila explica cómo hacerlo desde TLauncher y que **la ventana
  de actualización trae una «oferta opcional» de programas de terceros** (la de la captura ofrecía Avast Secure Browser): rechazala.
- **MSI Afterburner** (también «No verificable» en la captura): se compara con la versión «Final» que publica msi.com. La página pone
  «4.6.7 (Beta)» al lado, y el filtro de betas por cercanía descartaba también la final: ahora una fuente que identifica la versión
  estable por sí misma (`ExactVersion`) no se descarta por eso.
- **Betas escritas con espacio** («4.6.7 Beta 3», «2.1_rc1»): antes valían lo mismo que la final; con la beta instalada, la 4.6.7
  final publicada se daba por «al día». Ahora la final es más nueva y entre betas se compara por etapa y número.
- **Juegos fuera de una tienda** («Street FighterTM 6», «Juego Prototype(TM)»): por el editor (CAPCOM, BANDAI NAMCO, SEGA…) o por estar
  en una carpeta de juegos, la fila dice que el juego lo actualiza la tienda donde se compró, en vez de «no figura en winget».
- **Tus programas** (carpeta de versiones): un programa con «Windows», «Portable», «Final» o «Setup» en el nombre («Windows Monitor»)
  no coincidía nunca con su archivo, porque al archivo se le sacaban esas palabras y al nombre no.

Versión portable:

- **Los controladores que Windows no quiso aplicar se recordaban en la carpeta de consultas compartidas** (`Datos\cache`): la portable
  los llevaba al equipo siguiente y ahí no ofrecía ese controlador por 30 días. Ahora van con los datos de cada equipo
  (`Datos\equipos\NOMBRE`); en la instalada, junto a los demás datos. Además, «Olvidar las consultas guardadas» los borraba y
  volvían a ofrecerse: ya no. Lo que había guardado la 2.0.15 se conserva.

Versión que se instala:

- **`Instalar.cmd` podía instalar una publicación vieja.** Si había una carpeta `publish\Actualizador` de una compilación anterior, no
  volvía a compilar e instalaba esos archivos sin avisar. Ahora `Publish.ps1 -SiHaceFalta` publica de nuevo si lo publicado es de otra
  versión o anterior al código.
- **La entrega para instalar sale en .7z** (con 7-Zip instalado; si no, .zip), como la portable.

Detalles: fechas de los registros con el calendario de siempre aunque Windows use otro; mayúsculas de los mensajes sin depender del
idioma de Windows.

## 2.0.15

Pedido del usuario (11/11/2026): **«https://www.fortinet.com/lat/support/product-downloads no detecta ningún programa de esa
página», y no actualizaba ni con la versión instalada ni con la portable.** La página de Fortinet no publica el número de
versión (dice «FortiClient 7.4»): sus botones llevan a direcciones fijas de links.fortinet.com que redirigen al instalador de
la última versión en filestore.fortinet.com. Leer la página no podía dar nunca la versión, y winget no reconoce lo instalado.

- **FortiClient VPN (Solo VPN, el gratuito): se compara y se actualiza con el instalador oficial de esa página.** La versión
  sale del propio instalador (FortiClientVPNInstaller.exe): de sus recursos, que es lo que Fortinet indica revisar
  (Propiedades › Detalles). Se leen sólo los pedazos del archivo que hacen falta (encabezado, secciones y recursos: unos KB),
  sin ejecutarlo. Si hay una más nueva se instala ese mismo archivo en silencio (`/quiet /norestart`), sólo por HTTPS desde
  fortinet.com, con firma válida de Fortinet Technologies y nunca una versión más vieja que la instalada; el resultado se
  confirma por la versión que queda instalada. x64 y ARM64, cada uno con su instalador. Si la conexión de la VPN está en uso,
  se corta mientras se actualiza (lo dice la fila).
- **FortiClient (ZTNA / EPP): se compara** con el instalador de la misma página (la versión está en su nombre:
  FortiClientOnlineInstaller_7.4.8.2066.M.exe). No se instala desde acá: lo administra el FortiClient EMS de la organización,
  con la versión que aprobó. La fila lo dice.
- **«Indicar la página oficial…» no reemplaza una fuente incorporada:** en un programa que ya se compara con la fuente oficial
  del fabricante, avisa contra qué se compara en vez de leer otra página (la de Fortinet tiene números de otros productos,
  como FortiConverter 7.4.0).
- Los demás productos de esa página no se instalan como programas de Windows comparables: FortiConverter, FortiFone y
  FortiCentral se publican como .zip, FortiExplorer sólo para celulares y FortiGate-VM/FortiWeb en las nubes.

## 2.0.14

Captura del usuario (08/11/2026): **Double Commander 1.2.11 «Falló la instalación: el instalador no tiene una firma digital
válida (0x800B0100)».** El autor de Double Commander no firma sus instaladores, y Actualizador exigía siempre «la misma firma
que lo instalado» para lo que baja de GitHub.

- **Instaladores sin firma de GitHub, sólo con todas estas condiciones:** el repositorio es el que figura en el manifiesto de
  winget (no uno que registra el propio programa); el instalador no tiene NINGUNA firma (una firma inválida o revocada sigue
  rechazándose); lo instalado tampoco está firmado (comprobado en sus ejecutables: si no se puede saber, no se instala); el
  SHA-256 coincide con el que publica GitHub; y el paquete es de este producto: un .msi con el mismo UpgradeCode que lo
  instalado (Windows Installer lo confirma) y exactamente la versión anunciada; un .exe que diga ser de este programa. El .msi
  se lee sin ejecutarlo (tabla Property, sólo lectura).
- **Compilar: «Instalá el SDK de .NET 8» con el SDK ya instalado** (captura del 08/11/2026: winget decía «No hay versiones
  más recientes»). El «dotnet» que aparecía primero en el PATH no listaba ese SDK (típico: el de 32 bits, en
  C:\Program Files (x86)\dotnet, delante del de 64 bits). Ahora los scripts buscan el SDK 8 donde está instalado (registro
  del instalador de .NET, C:\Program Files\dotnet, la carpeta del usuario y todos los «dotnet» del PATH) y usan ese para
  compilar. Si winget lo da por instalado pero no aparece, lo reinstala para repararlo; si aun así falta, muestra cada
  dotnet.exe encontrado con los SDK que lista.
- **Sin azul ni amarillo** (pedido del usuario): el color de acento, los enlaces, las filas opcionales, la fila elegida y el
  icono pasan a violeta; los avisos siguen en naranja.

## 2.0.13

Captura del usuario (07/11/2026): **22 programas quedaban «No verificable»** y varios no eran juegos. Se revisó la página
oficial de cada uno:

- **Controlador de gráficos de NVIDIA: se compara con NVIDIA para la placa instalada.** La versión sale del mismo servicio
  que usa la página de descargas de NVIDIA (nvidia.com/Download): se identifica la placa por su nombre en el Administrador
  de dispositivos (escritorio o portátil), y se pide el controlador estable (WHQL, sin betas, Game Ready) para la versión
  de Windows del equipo y el tipo instalado (DCH o estándar). Con una GeForce GTX 760 y la 475.14: «Al día» («Coincide
  con la última versión que publica NVIDIA para la GeForce GTX 760 (GeForce Security Update Driver, del 2024-07-09). NVIDIA
  no publicó versiones más nuevas para esta placa desde entonces.»). Cuando haya una nueva, se baja de download.nvidia.com,
  se ejecuta sólo con la firma de NVIDIA Corporation y **se abre el instalador de NVIDIA** para completarlo (un controlador
  de video conviene instalarlo viendo lo que pasa); el resultado se confirma por la versión instalada, aunque Windows
  registre la entrada con otro nombre («… 621.14»).
- **Avast One:** si el Centro de seguridad no contesta por WMI durante la búsqueda, se lee del registro (sólo para confirmar
  que está activado y al día; nunca para alarmar).
- **Los que no publican una versión que se pueda leer** ahora dicen por qué y qué hacer, en vez de un texto genérico:
  Device Detector (componente de ACDSee), DWAgent (DWService se actualiza solo y no publica versión), EZVIZ Studio (su sitio
  rechaza las consultas automáticas), Logi Plugin Service (se actualiza con Logi Options+), Logi Download Assistant,
  USB Disk Security (zbshareware.com ahora lleva a privatedlp.com, otro producto), los archivos de controlador de monitor
  ViewSonic (no son un programa) y µTorrent (utorrent.com no publica versión y su instalador ofrece programas de terceros).
- Lo que sigue sin verificar y **sin versión en el registro** («Desconocida») muestra la de su ejecutable principal.
- Si un fabricante publica una versión pero no se pudo leer la instalada y no se instala desde acá, la fila queda «No
  verificable» con la versión publicada, en vez de «Disponible».

Video del usuario (07/11/2026): **«Actualizar (1)» con «Disponibles (0)», y la lista vacía al actualizar.** «Marcar todo»,
con la lista «Al día y sin verificar» a la vista, marcaba la fila «Todas las apps de Microsoft Store → Sin novedades» (que se
puede marcar a mano para que la Store busque de nuevo). Al instalarla pasaba a «Disponibles (1)», pero la lista no se
rearmaba y quedaba vacía.

- «Marcar todo» marca sólo lo que tiene algo para instalar; en «Al día y sin verificar» queda desactivado. La fila de la
  Store se sigue pudiendo marcar a mano.
- Si lo marcado está en la otra lista, el encabezado lo dice («1 marcada en «Al día y sin verificar»: «Actualizar» hace sólo
  eso»).
- Cuando una fila cambia de lista mientras se instala, la lista que se está viendo se rearma: lo que figura en
  «Disponibles (N)» se ve.

## 2.0.12

Captura del usuario (07/11/2026): **7-Zip 26.05 quedaba «Pendiente» y «Actualizar» abría una página de GitHub.** En
github.com/ip7z/7zip había aparecido una 26.06 que la página oficial, www.7-zip.org, todavía no publicaba (sigue en la 26.05);
el contraste con GitHub (2.0.4) la ofrecía igual y, como el nombre «7-Zip 26.05 (x64)» lleva la versión, creía que se instala
una al lado de la otra y mandaba a GitHub en vez de instalar. Ahora **manda siempre la página oficial**:

- **7-Zip se compara con www.7-zip.org** (catálogo de fuentes oficiales): la versión es la que publica su página de descargas
  («Download 7-Zip 26.05 (2026-10-21)»), no la del catálogo de winget ni la de GitHub. Hoy: «Al día».
- Cuando 7-zip.org publique una nueva, **se instala desde acá, sin abrir ninguna página**: el instalador que enlaza 7-zip.org
  para lo instalado (x64, 32 bits, ARM64; el .msi si se instaló con el .msi), en silencio, encima del anterior y en su misma
  carpeta. Igor Pavlov no firma sus instaladores: se ejecuta sólo si no tiene ninguna firma (una inválida o revocada se
  rechaza), su SHA-256 coincide con el que publica el autor para ese mismo archivo y dice ser 7-Zip. Sin ese SHA-256 no se
  instala y la fila lo explica.
- **winget ya no le gana a la página oficial**: la fila del fabricante reemplaza a la de winget y winget se usa sólo si ofrece
  exactamente la versión que publica el fabricante (como antes: trae el hash de su catálogo). Si winget ofrece una más vieja,
  se instala la del fabricante; si ofrece una que el fabricante todavía no publica, no se ofrece y el detalle lo dice.
- **GitHub no manda sobre la página oficial**, para todos los programas: si en la búsqueda se leyó la versión que publica la
  página oficial del programa y es anterior a la de GitHub, la de GitHub no se ofrece hasta que la página oficial la publique
  (lo dicen el detalle de la fila y el resumen). Y cuando una versión de GitHub no se puede instalar desde acá, «Actualizar»
  abre la página oficial que registra el programa, no la de GitHub.
- «Se instala una al lado de la otra» se decide también por la carpeta: «7-Zip 26.05 (x64)» en `C:\Program Files\7-Zip` se
  reemplaza; «UltiMaker Cura 5.13.0» en `C:\Program Files\UltiMaker Cura 5.13.0` sigue yendo al lado.
- Los controladores no cambian: ya salían sólo de Windows Update, del Catálogo de Microsoft Update y de las herramientas del
  fabricante del equipo (ninguno de GitHub).

## 2.0.11

- **Ahora se llama Actualizador** (antes SuperProgram), con un **icono nuevo**: un círculo de flechas de actualización con
  una «A» en el centro, en azul y verde. Los ejecutables son `Actualizador.exe`, `Actualizador.Cli.exe` y
  `Actualizador.Aviso.exe`; se instala en `C:\Program Files\Actualizador` y la entrega es `Actualizador-2.0.11.7z`.
- **Instalar encima de SuperProgram** pasa todo al nombre nuevo, recién cuando comprobó que Actualizador abre bien:
  - quita SuperProgram entero (carpeta del programa, accesos directos de todos los usuarios y su entrada en «Aplicaciones
    instaladas»);
  - las opciones, el historial y las ignoradas de cada usuario pasan de `%LOCALAPPDATA%\SuperProgram` a
    `%LOCALAPPDATA%\Actualizador`, y la política y el registro de cambios, de `%ProgramData%\SuperProgram` a
    `%ProgramData%\Actualizador`;
  - las revisiones programadas se vuelven a crear con el nombre nuevo y el mismo horario (si alguna no se puede, lo dice y
    se activa otra vez en Opciones › Actualizaciones).
- Lo viejo se sigue reconociendo: la directiva de grupo en `HKLM\SOFTWARE\Policies\SuperProgram` vale si no está la de
  `...\Actualizador`, y en la carpeta de versiones nuevas también cuentan las entregas `SuperProgram-x.y.z.7z`.
- **Avast ya no lo corta (IDP.Generic, «Escudo de comportamiento»).** Al terminar cada búsqueda se anotaba en el registro
  de cambios descifrando su clave con DPAPI (`CryptUnprotectData`), lo mismo que hacen los programas que roban contraseñas
  del navegador. La clave ahora está en `clave.key`, protegida sólo por el permiso de la carpeta (que ya era lo que la
  protegía: con DPAPI de la máquina cualquier proceso del equipo la descifraba). El registro de antes se guarda entero,
  sin descifrar, en `auditoria\anterior-AAAAMMDD-HHMMSS`, y empieza una cadena nueva.
- Se sacó el código que quedaba de la época del auditor y ya no se usaba: cuentas y grupos locales, política de
  contraseñas, perfiles Wi-Fi y puertos abiertos. Una prueba controla que no vuelva nada de eso.
- Portable: si venías usando la de SuperProgram, copiá su carpeta `Datos` junto a `Actualizador.exe` para seguir con tus
  opciones e historial.

## 2.0.10

- **Versión portable**, además de la que se instala: `Portable.cmd` (o `build\EmpaquetarPortable.ps1`) arma
  `dist\SuperProgram-2.0.10-portable.7z` (un .zip si no está 7-Zip). Se descomprime donde sea (un pendrive) y se usa sin
  instalar nada:
  - `SuperProgram.exe` y `SuperProgram.Cli.exe` como un solo archivo cada uno, con .NET 8 adentro. Las bibliotecas nativas
    que hubiera quedan al lado y no se extraen a `%TEMP%` (el programa corre como administrador). El catálogo
    `fuentes-oficiales.json` también queda al lado, editable.
  - Lo que la hace portable es `SuperProgram.portable` junto al .exe. Guarda todo en `Datos\` al lado: las opciones del
    técnico (valen en todos los equipos) y, en `Datos\equipos\NOMBRE-DEL-EQUIPO\`, lo de cada equipo: historial,
    ignoradas, registros, diagnósticos y el estado de la Store. Si ahí no se puede escribir, usa la carpeta del usuario y lo
    dice en «Acerca de» y en el registro.
  - Elevada, antes de escribir en `Datos` se controla que no haya enlaces (junction/symlink) desde la carpeta del programa.
    De paso, una carpeta de datos fuera de `%LOCALAPPDATA%` ahora se controla entera (antes no se controlaba).
  - Sin revisión programada (la tarea quedaría apuntando a un pendrive) ni «Desinstalar»; el título dice «(portable)».
  - El aviso de versiones nuevas reconoce las entregas portables y, para la portable, dice que se reemplaza la carpeta.
  - Antes de comprimir se prueba: la consola armada tiene que arrancar y decir «portable» con su carpeta `Datos`, y la
    ventana tiene que pedir administrador en su manifiesto. Con `-CertificadoHuella` / `-Pfx` se firma como la otra.
  - El instalador quita un `SuperProgram.portable` que se haya colado en Program Files.
- Instalada: el historial, las ignoradas y los registros siguen en `%LOCALAPPDATA%\SuperProgram`, como siempre.

## 2.0.9

Los programas que quedaban «No verificable» (captura del usuario, 06/11/2026), uno por uno:

- **Tor Browser**: se compara con la versión que publica The Tor Project (el mismo archivo que usa su página de descargas). La
  instalada se lee de `tbb_version.json`: el registro y el ejecutable dicen la de Firefox ESR (140.17.0), que no sirve para
  comparar. También la copia descomprimida en el Escritorio (sin entrada en el registro). «Actualizar» abre su página de
  descarga; Tor Browser también se actualiza solo al abrirlo. Si no se encuentra `tbb_version.json`, no se compara (antes
  140 contra 16 habría dado cualquier cosa).
- **Samsung USB Driver for Mobile Phones**: se compara con la página de Samsung para desarrolladores (hoy publica la 1.9.5.0;
  la de la captura era la 1.9.0.0). «Actualizar» abre esa página.
- **LaunchBox y LaunchBox Big Box**: se comparan con el registro de cambios oficial (hoy 14.1; la de la captura era la 13.26),
  sin contar las betas. «Actualizar» abre su página de descarga (el instalador se pide con un formulario).
- **Juegos de Steam** (Counter-Strike 2, Quake Enhanced…): Steam guarda en `appmanifest_N.acf` si el juego está al día o tiene
  una actualización pendiente; ahora se lee. Al día: «Según Steam está al día (compilación N)». Pendiente: se puede marcar y
  «Actualizar» le pide a Steam que verifique el juego y baje lo que falta (`steam://validate/N`).
- **Componentes de Windows** (Internet Explorer, «Sistema operativo Microsoft® Windows®», Application Compatibility Fix
  Database): pasan a «Al día»: no tienen actualizaciones propias, van con el sistema y lo pendiente aparece en Windows Update.
- **Tus propios programas** (Reloj Monitor, Virtual Pet, Ríos y Clima del Chaco…): Opciones › «Tus programas» › la carpeta
  donde dejás sus versiones. Se reconocen por el nombre del archivo, sin importar espacios, guiones ni acentos
  («RelojMonitor_1.9.0.7z», «Virtual Pet 2.0.2 Setup.exe», «Rios_y_Clima_del_Chaco-1.1.zip»), también en subcarpetas. Si hay
  una más nueva, «Actualizar» abre la carpeta con ese archivo marcado (no se ejecutan instaladores sin firma). La revisión
  programada también la usa.
- **Mejor explicados** los que no tienen ninguna fuente de versiones: las copias reempaquetadas de juegos (ElAmigos, FitGirl,
  DODI…), Counter-Strike 1.6 fuera de Steam, ACDSync (va con ACDSee) y PCHelpSoft Driver Updater (actualizador de
  controladores de terceros que varios antivirus marcan como no deseado: conviene desinstalarlo).
- Política de la empresa: nueva fuente `externo` (Steam y la carpeta de versiones) para apagarla.

## 2.0.8

- **Siempre como administrador.** La ventana pide `requireAdministrator`: se abre siempre elevada (aviso de UAC; un usuario
  común escribe la contraseña de un administrador). Controladores, Windows Update y los programas instalados para todo el
  equipo ya no fallan por falta de permisos. La consola y el aviso de la revisión programada siguen sin elevar (scripts y
  Programador de tareas); el aviso abre la ventana con el UAC.
- **No busca al abrir.** Arranca con «Tocá «Buscar actualizaciones» para empezar» y sólo busca con ese botón (F5). La
  excepción es abrirla desde el aviso de la revisión programada («Revisar en SuperProgram»), que es pedirlo. Se quitó la
  opción «Buscar actualizaciones apenas se abre».
- **«Actualizar» instala sólo lo marcado.** Nada aparece marcado solo después de buscar; «Actualizar (N)» se habilita con
  algo marcado y N es exactamente lo que se va a instalar. Antes «Actualizar todo» marcaba lo recomendado si no había nada
  marcado y, al terminar, volvía a buscar e instalaba solo lo que apareciera («todo de una vez»): se instalaban cosas que no
  se habían elegido. Se quitó esa opción de la ventana (la consola la conserva). Al terminar, todo queda desmarcado.
- **«Marcar todo» / «Desmarcar todo».** Un solo botón (antes «Marcar «Para actualizar»» y «Desmarcar todo»): marca todo lo
  que se puede actualizar en la lista que se está viendo (con el tipo y el filtro elegidos), incluidas las opcionales; si ya
  está todo marcado, desmarca todo. También Ctrl+A en la lista. En la confirmación, las opcionales dicen «(opcional)».
- **Tema claro / oscuro.** Botón en la barra y Opciones › Tema: «Según Windows» (de fábrica, sigue el cambio con la ventana
  abierta), «Claro» u «Oscuro». Se aplica a todas las ventanas (opciones, confirmación, historial, página oficial), a los
  menús, a la barra de título y a las barras de desplazamiento.
- **Más simple.** Arriba tres botones (Buscar actualizaciones · Actualizar · Marcar todo), el tema y «Más» (historial,
  registro, opciones, exportar, diagnóstico, política, acerca de, desinstalar). El estado en una frase, las dos listas como
  pestañas («Disponibles» y «Al día y sin verificar»), menos columnas (Origen y Detalle en el recuadro de abajo) y el nombre
  primero. «Buscar actualizaciones» pasa a «Detener» mientras busca o instala. El historial se abre en su propia ventana.
- **Arreglos**
  - Una fila marcada que se estaba instalando aparecía con la casilla vacía (captura del usuario: la Store «Instalando…» sin
    marcar): parecía que se instalaba algo que no se había elegido. Ahora sigue marcada (en gris) hasta que termina.
  - La lista volvía a la primera fila cada vez que se rearmaba (al filtrar, al ignorar, al cambiar de tipo); ahora conserva
    la fila elegida y el desplazamiento.
  - Cada archivo cuya firma se verificaba dejaba un certificado sin liberar (8 lugares: instaladores de winget, navegadores,
    fabricantes, Office, Catálogo de Microsoft Update, herramientas del fabricante y el diagnóstico de HTTPS). Ahora se
    libera siempre (`Native.SignerSubject`).
  - Opciones: la hora de la revisión programada en dos campos (el selector de hora de Windows no respeta el tema oscuro).

## 2.0.7

- **El desinstalador no funcionaba.** Configuración › Aplicaciones abre los desinstaladores sin permiso de administrador;
  el script decía «Hace falta ejecutarlo como administrador» y la ventana se cerraba sola, sin quitar nada. Además la
  pregunta era «[s/N]»: Enter cancelaba. Rehecho:
  - pide el permiso (UAC) él mismo y se vuelve a abrir con las mismas opciones;
  - Enter confirma, y al final espera Enter para que se pueda leer qué hizo (salvo con `-Silencioso`);
  - cierra todos los procesos de SuperProgram (también los de otras sesiones) y espera a que suelten los archivos;
  - borra la carpeta con reintentos; si algo sigue bloqueado, se termina de borrar al reiniciar Windows;
  - quita las carpetas `SuperProgram.anterior-*` que dejan las instalaciones que no terminaron, y los accesos directos de
    **todos** los usuarios (antes sólo los comunes);
  - la entrada de «Aplicaciones instaladas» se quita **al final**: antes era lo primero, y si fallaba el borrado de la
    carpeta quedaba medio desinstalado y sin forma de volver a desinstalarlo. Antes de borrar la carpeta deja una copia del
    desinstalador en `%ProgramData%\SuperProgram` y la entrada apunta a ella;
  - deja registro en `%ProgramData%\SuperProgram\desinstalacion.log`.
- **Más › Desinstalar SuperProgram…** en la ventana.
- **Instalador**: registra el desinstalador con la ruta completa de PowerShell (no se busca en el PATH), comprueba que el
  script quede junto al programa y cancela un borrado pendiente de una desinstalación anterior (al reiniciar habría
  borrado la instalación nueva).
- **Instalar.cmd**: la elevación ya no se rompe con una comilla simple en la ruta (`C:\Users\O'Brien`); `/quitar` no
  pregunta dos veces.
- **Una sola instalación a la vez en el equipo** (ventana, consola u otra ventana abierta, también en otra sesión): dos a la
  vez se hacían fallar entre sí («hay otra instalación en curso») y parecía que no actualizaba.
- **Opciones, ignorados, historial, páginas oficiales indicadas a mano y revisión programada se guardan enteros o nada**:
  se escribían directo y un corte de luz o un cierre forzado dejaba el archivo cortado (se perdían sin aviso).

## 2.0.6

- **Dos listas en vez de cuatro tarjetas.** «Para actualizar · N opcionales» muestra arriba lo que instala «Actualizar todo»
  (ya marcado) y debajo las opcionales, en azul y con el estado «Disponible (opcional)», para marcar a mano. «Al día · N sin
  verificar» muestra todo lo demás que se revisó: primero lo que quedó sin verificar y después lo que está al día, con cuántos
  programas, controladores y apps se revisaron. Con cuatro tarjetas, lo opcional y lo no verificado quedaban fuera de la vista
  y parecía que el programa no los había detectado. El número grande sigue siendo el mismo del título y del botón.
- **Más programas comparados con el catálogo de winget** (los que winget no reconoce como instalados):
  - el nombre se limpia también del **idioma del instalador** («Mozilla Thunderbird (x64 es-AR)», «Microsoft 365 - es-es»),
    de «(User)», «(Machine)» y de versiones como «128.3.1esr»;
  - si `winget search` no trae nada, se busca **sin la última palabra** («Opera Stable» → «Opera»);
  - se acepta un **nombre parecido** (uno empieza con el otro) sólo con el **mismo editor**, un único paquete posible y sin
    que la diferencia sea otra edición (Viewer, CLI, Server, Beta, Portable, SDK…). Queda entre las opcionales;
  - los programas **con actualizador propio** (Opera, Zoom, Discord, Telegram, Spotify…) también se buscan: antes
    quedaban «sin verificar» siempre. Siguen afuera los juegos, los antivirus, los paquetes de controladores y Office MSI;
  - las **copias portables** (VLC o GOM copiados a una carpeta, encontradas por su acceso directo) se comparan con el
    catálogo; si hay una versión nueva queda opcional y, si la marcás, se instala la oficial (la copia vieja no se toca).
- **Lo encontrado por nombre se instala con el mismo alcance** (`--scope user` o `machine`): elevado, un programa que estaba
  instalado sólo para el usuario se instalaba «para todo el equipo» y quedaban dos copias. Si el manifiesto no declara ese
  alcance, se repite sin `--scope`.
- **Acentos rotos en .NET 8**: .NET 8 no trae las páginas de códigos de Windows (850, 1252) y `Encoding.Default` pasó a ser
  UTF-8. La salida de pnputil y expand.exe, los INF y registros de Windows Installer «ANSI» y las rutas ANSI de los accesos
  directos se leían mal (una ruta con «ó» o «ñ» no se encontraba). Ahora se registran al arrancar y se usan las del sistema.

## 2.0.5

- **UltiMaker Cura se compara siempre con UltiMaker** (catálogo de fabricantes, github.com/Ultimaker/Cura), aunque winget no
  lo reconozca: su instalador registra cada versión con otro nombre («UltiMaker Cura 5.13.0») y en otra carpeta. Una versión
  vieja aparece «Para actualizar» con la última estable y abre su página; la copia vieja que quedó al lado de la nueva se
  marca «Al día» con «podés desinstalarla».
- **Betas a pedido**: Opciones › «Ofrecer también las versiones beta que publica el fabricante» (consola: `--betas`). Con la
  opción, la beta (Cura 5.14.0-beta) aparece en «Opcionales»: nunca se marca sola ni entra en «Actualizar todo», y abre su
  página. Sin la opción, el detalle del programa dice que existe y dónde activarla. La política con la configuración fijada,
  o sin la fuente `github`, la apaga.
- **Error en «Acerca de» y Opciones**: «Revisión programada: No se pudo consultar el Programador de tareas: El sistema no
  puede encontrar el archivo especificado (0x80070002)» cuando no hay revisión programada. .NET convierte algunos errores
  de Windows en otras excepciones (0x80070002 → FileNotFoundException, 0x80070005 → UnauthorizedAccessException) y el
  programa sólo reconocía COMException. Ahora dice «Desactivada.». El mismo arreglo en los mensajes de Windows Update
  (acceso denegado se mostraba con el texto crudo).

## 2.0.4

- **Lo que winget da «Al día» se contrasta con el fabricante.** «Al día» quería decir «igual al catálogo de winget», y el
  catálogo puede ir atrasado días o semanas. Para cada paquete cuyo instalador oficial sale de GitHub (lo dice su propio
  manifiesto en winget-pkgs) se consulta la lista de versiones del proyecto:
  - si hay una versión **estable** más nueva, la fila pasa a «Para actualizar» y se instala con el archivo de GitHub,
    verificado con el SHA-256 que publica GitHub y la misma firma digital que el programa instalado (si no se puede
    verificar, abre su página);
  - si lo único más nuevo es una **beta o RC**, la fila sigue «Al día» y lo dice. Es el caso de **UltiMaker Cura**: la
    última estable es la 5.13.0 y Cura avisa «¡Está disponible Ultimaker Cura 5.14.0-beta.1!»; SuperProgram nunca instala
    versiones preliminares, pero ahora explica de dónde sale ese aviso.
  - Sólo si la numeración del proyecto es la del programa, sin cruzar de serie (Python 3.13 ≠ 3.14). Los manifiestos se
    guardan 14 días y las versiones 6 horas (GitHub admite 60 consultas por hora sin cuenta); se apaga con la política
    (`"fuentes": { "github": false }`) o con Opciones › no consultar a los fabricantes.
- Programas que se instalan uno al lado del otro (el nombre lleva la versión, como «UltiMaker Cura 5.13.0»): la versión
  nueva no se instala encima (dejaría dos copias); se abre su página.
- **Programas sin editor registrado** también se buscan en el catálogo de winget (antes quedaban «Sin verificar» para
  siempre): sólo con el nombre exacto, de al menos 6 letras, y un único paquete con ese nombre. Como no hay editor con qué
  confirmarlo, quedan entre las opcionales.

## 2.0.3

- `Publish.ps1` fallaba con NETSDK1129 («El destino Publish no se admite sin especificar una plataforma de destino»):
  ahora publica con `-f net8.0-windows`.

## 2.0.2

- **Instalación desde cero, siempre.** `Instalar.cmd` quita la versión anterior entera, sea 1.x o 2.x: cierra el
  programa, aparta su carpeta, quita los accesos directos de todos los usuarios, las revisiones programadas viejas y la
  entrada de «Aplicaciones instaladas». Los datos de usuario de las 1.x (auditorías y sus opciones) se borran; con
  `-Limpio` también el historial, los ignorados y las opciones de 2.x.
- **Comprueba que el programa abre** antes de dar la instalación por buena. Si Windows lo bloquea (Smart App Control o
  Control de aplicaciones), muestra el bloqueo del Visor de eventos y **vuelve a dejar la versión anterior** como estaba.
- La desinstalación con `-BorrarDatos` no deja nada de SuperProgram en el equipo.
- Código y pruebas sin las marcas de versiones viejas.

## 2.0.1

- **Smart App Control (Windows 11)**: con Smart App Control activado, Windows bloquea cualquier .exe o .dll recién
  compilado sin firma de código de confianza («Una directiva de control de aplicaciones bloqueó este archivo»,
  0x800711CD). Ahora `Instalar.cmd`, `Build.ps1` y `Publish.ps1` lo detectan **antes** de compilar y explican qué hacer,
  en vez de compilar y fallar al final; el instalador tampoco copia una entrega sin firma que Windows no dejaría abrir.
- `Instalar.cmd` ya no corre las pruebas (son para quien desarrolla: `build\Build.ps1`). Instalar es mucho más rápido.
- Las pruebas leen la salida completa aunque el programa escriba errores (Windows PowerShell 5.1 cortaba en la primera).

## 2.0.0 — reestructuración para uso empresarial

**Actualizador puro.** Se quitó la auditoría del equipo (hardware, red, cuentas, eventos, hallazgos, comparaciones e
informes HTML): SuperProgram hace una sola cosa, mantener al día programas, controladores, Windows y apps de Microsoft
Store. La ventana abre directo en Actualizaciones; el Historial está en la barra (Ctrl+H).

**.NET 8 (LTS).** Reescrito sobre .NET 8 en cinco proyectos con dependencias en un solo sentido:
`Core` (base y seguridad) → `Engine` (motor) → `App` (ventana), `Cli` (consola) y `Aviso` (revisión programada).
Sin paquetes NuGet de terceros. WMI por COM, Visor de eventos por `ReportEventW`, DPAPI por `CryptProtectData`.

### Nuevo
- **Política de la empresa** por GPO (`HKLM\SOFTWARE\Policies\SuperProgram`) o `politica.json` protegido: fuentes
  permitidas, bloqueos con comodines, editores aprobados, punto de restauración obligatorio, sólo administradores,
  opciones bloqueadas, catálogo de fuentes de la empresa. Se comprueba al buscar y otra vez al instalar.
- **Registro de cambios a prueba de alteraciones**: JSONL con HMAC-SHA256 encadenado y clave protegida con DPAPI;
  `SuperProgram.Cli verificar-registro` y «Más › Verificar el registro de cambios».
- **Visor de eventos**: búsquedas, instalaciones, fallas, bloqueos de la política y alteraciones del registro
  (ids 1000–1300) para SIEM y reenvío de eventos.
- **Consola nueva** con comandos (`buscar`, `actualizar`, `historial`, `ignorar`, `programar`, `politica`,
  `verificar-registro`, `diagnostico`), salida `--json`/`--csv` y códigos de salida para automatizar (10 = hay
  pendientes). Ya no pide elevación por su cuenta (`asInvoker`).
- **Exportar la lista** de actualizaciones a CSV (sin inyección de fórmulas) o JSON.
- **Instalación verificada**: `Instalar.cmd` / `Install-SuperProgram.ps1` verifican el SHA-256 de cada archivo (y la firma
  con `-ExigirFirma`), vuelven a la versión anterior si la copia falla, registran el origen del Visor de eventos, crean
  `%ProgramData%\SuperProgram` con permisos de administradores y aceptan `-Silencioso` para Intune/SCCM/RMM.
- **Compilación**: `build\Build.ps1`, `Publish.ps1` (con .NET adentro o dependiente del runtime), `Sign.ps1`
  (Authenticode SHA-256 con sello de tiempo) y `Empaquetar.ps1`.
- Los registros de la aplicación ocultan secretos (contraseñas, tokens, credenciales en direcciones).

### Corregido
- En .NET 8 las fallas de red llegaban como «error de red (UnknownError)»: ahora se distingue sin conexión, servidor
  inexistente, tiempo agotado y certificado inválido.
- Lo bloqueado por la política no se puede «ignorar» ni destrabar desde la lista de ignorados.
- Se mantienen todas las correcciones de 1.7.5–1.7.7 (AIMP con la página nueva, controladores que Windows no aplicaba,
  conteo durante la instalación, el mismo número en título, tarjeta y botón).

### Quitado
- Auditoría, hallazgos, comparaciones, informes HTML/TXT y sus opciones. Los archivos `.bat` (reemplazados por los
  scripts de PowerShell y `Instalar.cmd`).
