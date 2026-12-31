// Infraestructura de las pruebas (Main, Run, Check, Eq). Las pruebas están por área en los demás archivos Pruebas*.cs; se compilan junto con las fuentes: ver build.bat (objetivo «pruebas») o tests/run_tests.sh.
using System.Collections.Generic;
using System.Collections;
using System.Diagnostics;
using System.IO.Compression;
using System.IO;
using System.Net.Sockets;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System;
using Actualizador.Core;
using Actualizador.Inventory;
using Actualizador.Updates;

namespace Actualizador.Tests
{
    public static partial class Program
    {
        static int passed, failed;
        static string samples;

        static void Check(bool condition, string name)
        {
            if (condition) passed++;
            else { failed++; Console.WriteLine("  FALLÓ: " + name); }
        }

        static void Eq(object expected, object actual, string name)
        {
            bool ok = Equals(expected, actual) || (expected != null && actual != null && expected.ToString() == actual.ToString());
            if (ok) passed++;
            else { failed++; Console.WriteLine("  FALLÓ: " + name + " — esperado «" + expected + "», obtenido «" + actual + "»"); }
        }

        public static int Main(string[] args)
        {
            AppInfo.HardenProcess();   // 2.0.18: como los ejecutables; así todas las pruebas corren con el tiempo máximo de las expresiones regulares
            try { Console.OutputEncoding = new UTF8Encoding(false); } catch { }
            samples = args.Length > 0 ? args[0] : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "samples");
            Performance.Light = false;   // 2.0.21: las pruebas, iguales en cualquier equipo (el modo liviano tiene su prueba)
            // 2.0.47: los servidores que no responden se recuerdan en un archivo aparte, no en la carpeta de datos de quien prueba.
            UnresponsiveHosts.PathForTests = Path.Combine(Path.GetTempPath(), "act-hosts-" + Guid.NewGuid().ToString("N") + ".txt");
            // 2.0.72: GitHub quedó apagado de fábrica; las pruebas de lo de GitHub (anteriores) lo prenden como antes. Pruebas2072 mira el de fábrica.
            Actualizador.Core.Security.Policy.GitHubByDefaultForTests = true;
            // --- Núcleo: versiones, formato, JSON, argumentos y procesos (PruebasNucleo.cs)
            Run("VersionUtil", TestVersions);
            Run("Fmt", TestFmt);
            Run("Sobrecargas (canario del compilador)", TestSobrecargas);
            Run("Json", TestJson);
            Run("Argumentos de procesos", TestQuoteArg);
            Run("Procesos que dejan hijos con la salida abierta", TestProcesosSinColgarse);
            Run("fallas silenciosas anotadas en el registro", TestRegistroDeFallasSilenciosas168);
            // --- Windows: ciclo de vida, versiones, manifiestos, scripts y TLS (PruebasWindows.cs)
            Run("Lifecycle", TestLifecycle);
            Run("TLS 1.3 sólo en Windows 11 / Server 2022 o posteriores", TestTls13);
            Run("ciclo de vida (Server 2025, Office 2021)", TestCicloDeVida161);
            Run("Windows 11 26H2 y 26H1 (soporte y controladores)", TestWindows11Recientes);
            Run("nombres de Windows 11 recientes en los mensajes", TestNombresDeWindows167);
            Run("tabla única de versiones de Windows, versiones futuras y ESU", TestVersionesDeWindows168);
            // --- winget: tablas, errores, manifiestos, vía directa e instalación (PruebasWinget.cs)
            Run("winget en inglés", TestWingetEnglish);
            Run("winget en español / CJK", TestWingetSpanish);
            Run("winget list", TestWingetList);
            Run("Programas que faltaban (AnyDesk, claves con espacios)", TestProgramasQueFaltaban);
            Run("Errores de winget", TestWingetErrors);
            Run("Manifiestos de winget (lector YAML y datos reales)", TestManifiestosWinget);
            Run("Elección de instalador, interruptores y códigos de salida", TestInstaladorDirecto);
            Run("Firmantes para el hash viejo del catálogo", TestFirmantes);
            Run("Mensajes de winget, red y plurales", TestMensajes139);
            Run("Líneas de comando del registro", TestLineasDeComando);
            Run("Double Commander: otra tecnología de instalación (0x8A15008E)", TestDoubleCommander);
            Run("GOM Player: la empresa cambió de nombre", TestGomPlayer);
            Run("TeamViewer: arquitectura instalada (código 2)", TestTeamViewer);
            Run("Códigos de winget (AppInstallerErrors.h)", TestCodigosWinget150);
            Run("Flujo de instalación con winget simulado", TestFlujoDeInstalacion);
            Run("Mensajes de instalación", TestMensajes150);
            Run("WinRAR: nunca una versión más vieja que la ofrecida", TestGuardiaDeVersion);
            Run("Flujo simulado: WinRAR de 32 bits y Epic Games Launcher abierto", TestFlujoWinRarYEpic);
            Run("Confirmación con winget list después de instalar", TestConfirmacionDespuesDeInstalar);
            Run("Versión instalada que winget no conoce", TestVersionDesconocida);
            Run("Arquitectura y mensajes", TestArquitecturaYMensajes153);
            Run("Reiniciar la aplicación no es reiniciar el equipo", TestReinicioDeLaAplicacion);
            Run("App Installer se actualiza al final de la tanda", TestAppInstallerAlFinal);
            Run("tablas de winget, versiones recortadas y programa correcto", TestAuditoriaWinget);
            Run("winget pide reiniciar ANTES de instalar (0x8A15010A) no es «Actualizada»", TestReinicioAntesDeInstalar);
            Run("identificadores recortados por winget (LibreOffice)", TestIdentificadoresRecortados);
            Run("Microsoft Store (msstore) que no responde: sólo el repositorio winget", TestMsstoreQueNoResponde);
            Run("el programa antes que sus complementos (paquete de ayuda de LibreOffice)", TestOrdenComplementos);
            Run("alcance equipo/usuario y Windows mínimo del instalador (TeraBox, LibreOffice)", TestAlcanceDelInstalador);
            Run("«no hay actualización aplicable»: sin --version, la causa y el instalador oficial", TestFlujoNoAplicable);
            Run("winget elevado (alias verificado) y sin administrador", TestWingetElevadoYSinAdministrador);
            Run("versión real de los archivos (TeraBox, Mullvad Browser)", TestVersionDeLosArchivos);
            Run("búsqueda con el registro atrasado (se actualizó solo)", TestBusquedaConRegistroAtrasado);
            Run("instalación que no cambia nada / archivos en uso", TestInstalacionQueNoCambiaNada);
            Run("descarga directa que no cambia nada", TestDescargaDirectaQueNoCambiaNada);
            // --- Descargas: reanudación, servidores que cambian el archivo y carpetas temporales (PruebasDescargas.cs)
            Run("Descarga reanudable contra un servidor local", TestDescargaReanudable);
            Run("Carpetas temporales de los instaladores", TestLimpiezaDeTemporales);
            Run("descargas que cambian, 416 y POST redirigido", TestAuditoriaDescargas);
            // --- Fabricantes: navegadores, catálogo de fuentes oficiales, GitHub, Office, Adobe y fabricante del equipo (PruebasFabricantes.cs)
            Run("Navegadores (Chrome, Edge, Firefox)", TestNavegadores);
            Run("Fabricante (AIMP) y reintentos de winget", TestFabricanteYReintentos);
            Run("Catálogo de fabricantes", TestCatalogoFabricantes);
            Run("Fuentes oficiales: Office, Vivaldi, Adobe, Samsung, DAEMON Tools, versiones finales", TestFuentesFabricantes);
            Run("GitHub, tipo de instalador y firmante esperado", TestGitHubEInstaladores);
            Run("Pistas, sitio del fabricante, deduplicación e informes", TestPistasYDeduplicacion);
            Run("Adobe Reader de 64 bits: el parche correcto primero", TestAcrobatReader64);
            Run("GitHub y fabricantes con la arquitectura real del programa", TestArquitecturaDeFabricantes);
            Run("Office 2021 (canal, red de Microsoft, actualizaciones desactivadas, Skype Empresarial)", TestOffice2021);
            Run("Office 2021, instalación con el actualizador simulado", TestOffice2021Instalacion);
            Run("Office MSI y Microsoft Update", TestOfficeMsi);
            Run("Adobe Acrobat, notas de versión de Windows (no el manifiesto de Mac)", TestAdobeNotasDeVersion);
            Run("Adobe Acrobat, búsqueda con la fuente simulada", TestAdobeBusquedaWindows);
            Run("Mullvad Browser en el catálogo de fabricantes (GitHub, firmante fijo)", TestMullvadEnElCatalogo);
            Run("aviso de versión nueva de Actualizador", TestVersionNueva168);
            Run("herramientas del fabricante del equipo (Dell, Lenovo, HP)", TestFabricanteDelEquipo168);
            // --- Controladores: Catálogo de Microsoft Update, pnputil y controladores del fabricante (PruebasControladores.cs)
            Run("Selección y controladores", TestSeleccionYControladores);
            Run("Catálogo de Microsoft Update: páginas reales y diálogo de descarga", TestCatalogoLector);
            Run("Catálogo de Microsoft Update: búsquedas, versiones de Windows y huellas", TestCatalogoReglas);
            Run("Catálogo de Microsoft Update: flujo con el catálogo simulado", TestCatalogoFlujo);
            Run("Catálogo de Microsoft Update: POST del diálogo de descarga contra un servidor local", TestCatalogoPost);
            Run("pnputil: lo que dijo en el equipo del usuario", TestPnpUtilResultados);
            Run("Fecha del controlador y registro de Windows", TestFechaDelControlador);
            Run("pnputil 259 con un INF instalado en el dispositivo (Synaptics)", TestPnpUtilSynaptics);
            Run("controlador del fabricante del equipo (Intel UHD Graphics 630)", TestControladorDelFabricante);
            Run("se anticipa en la búsqueda y se pregunta antes de forzar", TestControladorDelFabricanteEnLaBusqueda);
            Run("controladores en todas las versiones de Windows 10 y 11", TestControladores163);
            Run("catálogo y los identificadores con llaves", TestCatalogoLlaves);
            // --- Microsoft Store y Windows Update (PruebasStoreYWindowsUpdate.cs)
            Run("Store y Windows Update", TestStoreYWindowsUpdate);
            Run("Microsoft Store: sin filas repetidas", TestStoreSinDuplicados);
            Run("Microsoft Store: lo que actualizó deja de figurar pendiente en winget", TestStoreActualizoLoDeWinget);
            Run("runtimes, GitHub, Windows Update y versiones", TestAuditoriaActualizaciones);
            // --- Seguridad: rutas, secretos, firmas, antivirus (PruebasSeguridad.cs)
            Run("Seguridad", TestSeguridad);
            Run("Avast en la lista: el Centro de seguridad de Windows", TestAntivirusCentroDeSeguridad);
            // --- Instalación: programas abiertos, Windows Installer y resumen de la tanda (PruebasInstalacion.cs)
            Run("Registro de Windows Installer: la causa del 1603", TestRegistroMsi);
            Run("Carpetas de programas y procesos abiertos", TestCarpetasYProcesos);
            Run("el resumen de la instalación cuenta todo", TestResumenDeInstalacion);
            Run("plurales y registros de Windows Installer", TestDetalles161);
            // --- Informes, hallazgos de actualizaciones, diagnóstico y comparación de auditorías (PruebasInformes.cs)
            Run("paquete de diagnóstico", TestPaqueteDeDiagnostico);
            // --- Ignorados, historial y revisión programada (PruebasGestion.cs)
            Run("actualizaciones ignoradas", TestIgnorados168);
            Run("historial de actualizaciones", TestHistorial168);
            Run("revisión programada (tarea y aviso)", TestRevisionProgramada168);
            // --- 1.6.9: robustez, consumo y programas que no se actualizaban (PruebasRobustez.cs)
            Run("WMI con plazo real y sin reintentos inútiles", TestWmiConPlazo169);
            Run("procesos y servicios sin WMI", TestProcesosSinWmi169);
            Run("salida de los procesos acotada", TestSalidaAcotada169);
            Run("búsqueda de actualizaciones con plazo, prioridad baja y de a una en equipos chicos", TestBusquedaConPlazo169);
            Run("Windows Update y punto de restauración con plazo", TestWindowsUpdateConPlazo169);
            Run("Microsoft Store sin abrir PowerShell cada 15 segundos", TestStoreSinPowerShell169);
            Run("identificadores de winget con letras de otros idiomas", TestIdentificadoresWinget169);
            Run("instaladores que no admiten administrador (Spotify)", TestSinElevar169);
            Run("firmas, proxy con usuario, registro", TestDetalles169);
            Run("orígenes de winget dañados", TestOrigenesDanados169);
            // --- 1.7.0: red que se corta al instalar controladores y HTTPS (PruebasDescargas.cs)
            Run("la red se corta en medio de la tanda (controlador del puerto PCI Express)", TestRedQueSeCorta170);
            Run("controladores del catálogo: todo descargado antes de instalar, los de red al final", TestOrdenControladores170);
            Run("HTTPS que falla: sin el consejo de Windows 7 en Windows 11, y el motivo del certificado", TestHttps170);
            // --- 1.7.1: actualizar todo de una vez (Pruebas171.cs)
            Run("Visual C++ 2008–2013 se instalan desde Microsoft (antes no se podían marcar)", TestVisualCpp171);
            Run("winget se instala solo si falta (Windows sin Microsoft Store)", TestWingetSeInstalaSolo171);
            Run("todo de una vez: vuelve a buscar e instala lo que aparece", TestTodoDeUnaVez171);
            Run("programas sin registro (portables, otra cuenta) por sus accesos directos", TestProgramasSinRegistro171);
            Run("todos los controladores, también los incluidos con Windows", TestTodosLosControladores171);
            // --- 1.7.2: confiable: lo que no se compara, se dice (Pruebas172.cs)
            Run("GOM Player con la fuente del fabricante (el catálogo de winget va atrasado)", TestGomPlayer172);
            Run("programas que winget no reconoce, buscados en su catálogo por nombre y editor", TestWingetNoReconoce172);
            // --- 1.7.3: la versión en la página oficial de cada programa (Pruebas173.cs)
            Run("páginas oficiales de los programas que winget no cubre", TestPaginasOficiales173);
            // --- 1.7.4: auditoría después de la grabación (Pruebas174.cs)
            Run("AMD Ryzen Master «4.1», filas que no se podían marcar, instaladores de la página y catálogo saturado", TestAuditoria174);
            // --- 1.7.5: catálogo de fuentes oficiales en un archivo (Pruebas175.cs)
            Run("catálogo de fuentes oficiales (fuentes-oficiales.json)", TestCatalogoFuentes175);
            // --- 1.7.6: un solo número, series de Python, caché (Pruebas176.cs)
            Run("el mismo número en el título, la tarjeta y el botón", TestUnSoloNumero176);
            Run("Python 3.13 no se «actualiza» a la 3.14; el catálogo no consulta el reloj del sistema", TestSeriesYPaginas176);
            Run("consultas guardadas (winget y catálogo) y tiempos", TestCacheDeConsultas176);
            Run("grabación — AIMP con la página nueva y el controlador de audio que no se aplicaba", TestGrabacion176);
            Run("política de la empresa (JSON)", TestPoliticaJson20);
            Run("política — patrones, bloqueos y editores aprobados", TestPoliticaPatrones20);
            Run("política — archivo y directiva de grupo", TestPoliticaArchivoYRegistro20);
            Run("política aplicada por el motor (búsqueda e instalación)", TestPoliticaEnElMotor20);
            Run("registro de cambios con HMAC encadenado (detección de alteraciones)", TestRegistroDeCambios20);
            Run("clave del registro (sin DPAPI desde la 2.0.11; el registro viejo se guarda aparte)", TestRegistroConClaveDpapi20);
            Run("exportación CSV/JSON sin inyección de fórmulas ni secretos", TestExportacion20);
            Run("estados de red reales en .NET 8", TestEstadosDeRed20);
            Run("WMI por COM (fechas y propiedades)", TestWmiFechas20);
            Run("sesión de actualización", TestSesion20);
            Run("estructura del proyecto, scripts y documentación", TestEstructura20);
            Run("consola (comandos y opciones)", TestConsola20);
            // --- 2.0.4: Cura y las betas, catálogo de winget atrasado, programas sin editor (Pruebas204.cs)
            Run("Cura: beta que anuncia el programa y catálogo de winget atrasado (GitHub)", TestCuraYBetas204);
            Run("programas sin editor registrado buscados en el catálogo de winget", TestSinEditor204);
            // --- 2.0.5 (Pruebas205.cs)
            Run("errores de COM que .NET convierte (Programador de tareas, Windows Update)", TestErroresCom205);
            Run("Cura comparado siempre con UltiMaker; betas sólo a pedido", TestCuraFabricante205);
            // --- 2.0.6 (Pruebas206.cs)
            Run("dos listas: «Para actualizar · opcionales» y «Al día · sin verificar»", TestDosListas206);
            Run("nombres para buscar en winget: idiomas, paréntesis y una palabra menos", TestNombresParaBuscar206);
            Run("programas encontrados por un nombre parecido del mismo editor", TestNombresParecidos206);
            Run("búsqueda completa: Thunderbird en español, Opera Stable y VLC portable", TestBusquedaCompleta206);
            Run("lo encontrado por nombre se instala con el mismo alcance (usuario o equipo)", TestAlcanceAlInstalar206);
            Run("páginas de códigos de Windows en .NET 8 (pnputil, INF, accesos directos)", TestPaginasDeCodigos206);
            // --- 2.0.7 (Pruebas207.cs)
            Run("desinstalador: se eleva solo, orden seguro, todos los usuarios, menú de la ventana", TestDesinstalador207);
            Run("una sola instalación a la vez en el equipo", TestUnaInstalacionALaVez207);
            Run("opciones, ignorados, historial y páginas oficiales: se guardan enteros o nada", TestEscrituraAtomica207);
            // --- 2.0.8 (Pruebas208.cs)
            Run("ventana: siempre administrador, busca al pedirlo, instala sólo lo marcado, «Marcar todo» y tema", TestVentana208);
            Run("firmantes: el certificado se libera", TestCertificados208);
            Run("los «No verificable» de la captura: Tor, Samsung USB, LaunchBox, Windows, Steam y programas propios", TestNoVerificables208);
            // --- 2.0.10 (Pruebas2010.cs)
            Run("versión portable: datos al lado y por equipo, sin tareas programadas, versiones nuevas", TestPortable2010);
            Run("versión portable: empaquetado (un solo .exe, prueba antes de entregar, .7z)", TestEmpaquetadoPortable2010);
            // --- 2.0.11 (Pruebas2011.cs)
            Run("nombre nuevo: Actualizador (antes SuperProgram), lo viejo se sigue reconociendo", TestNombre2011);
            Run("nombre nuevo: archivos, instalador que pasa de SuperProgram a Actualizador, icono", TestRenombrado2011);
            Run("antivirus: nada de lo que vigila la protección de identidad (Avast IDP.Generic)", TestAntivirus2011);
            // --- 2.0.12 (Pruebas2012.cs)
            Run("7-Zip con su página oficial (7-zip.org): versión, instalador por arquitectura y SHA-256 del autor", TestSieteZipPaginaOficial2012);
            Run("la captura: 7-Zip 26.05 al día según 7-zip.org aunque GitHub tenga la 26.06; se instala, no abre GitHub", TestSieteZipCaptura2012);
            Run("GitHub no manda sobre la página oficial; si no se instala, se abre la página oficial", TestGitHubNoMandaSobreLaOficial2012);
            // --- 2.0.13 (Pruebas2013.cs)
            Run("controlador de gráficos de NVIDIA comparado con NVIDIA para la placa instalada", TestNvidia2013);
            Run("los «No verificable» de la captura del 07/11: cada uno dice por qué y qué hacer", TestNoVerificablesCaptura2013);
            Run("«Marcar todo» no marca la Store «Sin novedades»; la lista se rearma si una fila cambia de lista", TestMarcarTodoYListas2013);
            Run("instalador sin firma de GitHub (Double Commander): sólo si lo instalado tampoco tiene firma y es el mismo producto", TestSinFirmaDeGitHub2013);
            // --- 2.0.15 (Pruebas2015.cs)
            Run("Fortinet: FortiClient VPN y FortiClient con el instalador que enlaza su página de descargas", TestFortinetCatalogo2015);
            Run("versión de un instalador leída de sus recursos, pidiendo sólo los pedazos que hacen falta", TestVersionDelInstalador2015);
            Run("la búsqueda: FortiClient VPN disponible e instalable con la firma de Fortinet; FortiClient (EMS) sólo se compara", TestFortinetBusqueda2015);
            // --- 2.0.16 (Pruebas2016.cs)
            Run("la captura: TLauncher 2.9323 con la 2.9381 publicada (la fuente del propio TLauncher y la versión de su perfil)", TestTLauncher2016);
            Run("MSI Afterburner: la versión «Final» de msi.com, no la beta de al lado", TestAfterburner2016);
            Run("betas escritas con espacio («4.6.7 Beta 3») y juegos fuera de una tienda", TestBetasYJuegos2016);
            Run("portable: lo que se recuerda de un equipo no viaja al siguiente ni se borra con las consultas guardadas", TestDatosDelEquipo2016);
            Run("tus programas: nombres con «Windows», «Portable», «Final»… coinciden con su archivo", TestCarpetaDeVersiones2016);
            Run("entregas: Instalar.cmd no instala una publicación vieja; la que se instala sale en .7z", TestEntregas2016);
            // --- 2.0.17 (Pruebas2017.cs)
            Run("la dirección del instalador con la versión nueva (winget-pkgs) y SourceForge directo", TestDireccionConLaVersionNueva2017);
            Run("los enlaces de la página oficial: el instalador de este programa, nunca otra edición", TestEnlacesDeLaPagina2017);
            Run("el instalador por winget-pkgs: el manifiesto de esa versión o la dirección de la anterior", TestInstaladorPorWinget2017);
            Run("la captura: CrystalDiskInfo 9.9.4 con la 9.9.5 publicada se instala desde acá (antes abría su página)", TestCapturaCrystalDiskInfo2017);
            Run("la instalación desde la página oficial: verificada, en silencio, y la página sólo si no se puede", TestInstalacionDesdeLaPagina2017);
            Run("Microsoft Store: sin esperar 4 minutos cuando no hay nada, y mientras se instala lo demás", TestStoreSinEsperarDeMas2017);
            Run("las esperas después de instalar y la política de instaladores sin firma", TestEsperasDespuesDeInstalar2017);
            // --- 2.0.18 (Pruebas2018.cs)
            Run("SourceForge: User-Agent de herramienta de descargas (a un navegador le da una página)", TestUserAgentDeDescargas2018);
            Run("páginas intermedias: «Redirecting…» de crystalmark.info, espera de SourceForge, JavaScript", TestPaginasIntermedias2018);
            Run("la captura de la 2.0.17: CrystalDiskInfo con los servidores como responden de verdad", TestCapturaConServidoresReales2018);
            Run("al tocar «Actualizar» se busca de nuevo el instalador antes de abrir la página", TestSegundaOportunidadAlInstalar2018);
            Run("auditoría: tiempo máximo de las expresiones regulares y límites del lector YAML", TestLimitesAuditoria2018);
            // --- 2.0.19 (Pruebas2019.cs)
            Run("starter4j (TLauncher): formato, direcciones del fabricante y rutas dentro de la carpeta del arranque", TestStarter4jFormato2019);
            Run("starter4j: se baja lo que falta verificado con SHA-1 y recién después se anota la versión", TestStarter4jAplicar2019);
            Run("la captura: TLauncher 2.9381 → 2.9382 se actualiza desde acá, sin abrir tlauncher.org", TestCapturaTLauncher2019);
            // --- 2.0.20 (Pruebas2020.cs)
            Run("WMI: los parámetros omitidos ya no dan 0x80020005, y si COM falla, PowerShell (los controladores no se revisaban)", TestWmiSinTiposQueNoCoinciden2020);
            Run("la captura de Vigía: VCLibs, Windows App Runtime y Teams para todos los usuarios aparecen", TestAppsParaTodosLosUsuarios2020);
            Run("apps para todos los usuarios: winget --scope machine o el paquete oficial aprovisionado", TestInstalarAppsParaTodosLosUsuarios2020);
            Run("la captura: Roblox con su versión real y su instalador oficial (winget pasó a «portable»)", TestRoblox2020);
            Run("Claude (Squirrel): la carpeta «app-6.28899.2» dice la versión real aunque el registro quede atrás", TestSquirrelClaude2020);
            Run("programas sólo del usuario: el instalador verificado corre como el usuario en vez de abrir la página", TestProgramasDelUsuarioSinAbrirLaPagina2020);
            Run("Windows Update: tamaño real, la acumulativa más nueva primero y qué hacer con 0x800F081F", TestWindowsUpdate2020);
            Run("versión 2.0.20", TestVersion2020);
            // --- 2.0.21 (Pruebas2021.cs)
            Run("winget como servicio (SYSTEM): el guion, la tarea programada y de dónde sale winget.exe", TestWingetComoServicio2021);
            Run("la captura de pc6: Outlook, Teams y PDF24 que ve Vigía aparecen en el Actualizador", TestCapturaVigiaPc6_2021);
            Run("instalar como servicio: --scope machine para los MSIX, sin él para un programa común", TestInstalarComoServicio2021);
            Run("la captura de pc7: el instalador de Roblox se reabre solo; se espera a que termine", TestRobloxSeReabre2021);
            Run("modo liviano para equipos viejos: menos tareas a la vez, el mismo resultado", TestModoLiviano2021);
            Run("versión 2.0.21", TestVersion2021);
            // --- 2.0.22 (Pruebas2022.cs)
            Run("la captura de pc7: Windows App Runtime para todos los usuarios, como servicio o con su instalador oficial", TestWindowsAppRuntime2022);
            Run("la captura de pc7: Roblox en todas sus carpetas, y con su ventana si en silencio no terminó", TestRobloxConVentana2022);
            Run("versión 2.0.22", TestVersion2022);
            // --- 2.0.23 (Pruebas2023.cs)
            Run("winget como servicio: el código 0 ya no se pierde (la redirección de cmd)", TestCodigoDeSalidaComoServicio2023);
            Run("winget como servicio terminó bien: actualizada, sin reinstalar por otra vía", TestServicioTerminoBien2023);
            Run("versión 2.0.23", TestVersion2023);
            // --- 2.0.24 (Pruebas2024.cs)
            Run("las capturas de pc2/pc3/pc4: la misma lista que Vigía, con el mismo nombre y marcada", TestMismaListaQueVigiaPc4_2024);
            Run("un programa común (del registro) aparece una sola vez", TestProgramaComunUnaVez2024);
            Run("versión 2.0.24", TestVersion2024);
            // --- 2.0.25 (Pruebas2025.cs)
            Run("AMD: la extensión no es el controlador de video (se ofrecía y nunca cambiaba nada)", TestExtensionNoEsElControlador2025);
            Run("AMD: con AMD Software (Adrenalin) el video se actualiza con AMD Software", TestConjuntoDeVideoAmd2025);
            Run("«dice que instala y al reiniciar sigue igual»: se recuerda y no se repite", TestPendienteDeReinicio2025);
            Run("pnputil 3010 es del paquete, no de cada dispositivo", TestCodigo3010DelPaquete2025);
            Run("AMD/ATI: identificadores con revisión (forzar y comprobar el paquete)", TestIdentificadoresDeAmd2025);
            Run("antes de instalar: el paquete tiene que ser para este dispositivo", TestPaqueteParaEsteEquipo2025);
            Run("lo que Windows no aplicó (controladores de terceros) no se vuelve a ofrecer", TestNoAplicadoNoSeRepite2025);
            Run("rendimiento: las páginas del catálogo se leen de una pasada", TestCatalogoSeLeeDeUnaPasada2025);
            Run("rendimiento: las páginas oficiales leídas hace un rato no se bajan de nuevo", TestPaginasRecientes2025);
            Run("rendimiento: en cada vuelta se busca sólo donde algo pudo cambiar", TestVueltasSoloLoQueCambio2025);
            Run("rendimiento: Windows Update descarga mientras se instala lo demás", TestWindowsUpdateDescargaAntes2025);
            Run("versión 2.0.25", TestVersion2025);
            // --- 2.0.26 (Pruebas2025.cs)
            Run("la grabación: AMD Radeon Vega 3 del fabricante del equipo; sin «forzar» no pasaba nada", TestVega3DelFabricante2026);
            Run("instalada y al reiniciar volvió la de antes: se dice y no se repite", TestVueltaAtrasAlReiniciar2026);
            Run("versión 2.0.26", TestVersion2026);
            // --- 2.0.27 (Pruebas2027.cs)
            Run("la grabación: el mismo controlador de Windows Update dos veces (HP Printer BIDI)", TestMismoControladorDosVeces2027);
            Run("la grabación: instalado y otra vez «sin controlador»: ningún dispositivo lo toma", TestControladorSinDispositivo2027);
            Run("la grabación: Office Hub para todos los usuarios fallaba igual en cada pasada", TestParaTodosLosUsuariosQueFalla2027);
            Run("versión 2.0.27", TestVersion2027);
            // --- 2.0.28 (Pruebas2028.cs)
            Run("relevamiento: lo instalado (o fallado) que vuelve a aparecer no se repite solo, en todas las fuentes", TestRedDeSeguridadHistorial2028);
            Run("relevamiento: nada termina la tanda sin resultado", TestNadaSinResultado2028);
            Run("versión 2.0.28", TestVersion2028);
            // --- 2.0.29 (Pruebas2029.cs)
            Run("la captura de Vigía: winget como servicio con las bibliotecas de Visual C++", TestWingetComoServicioConVcLibs2029);
            Run("la captura de Vigía: Windows App Runtime 1.6 también sin winget como servicio", TestWindowsAppRuntimeSinServicio2029);
            Run("la grabación: Office Hub para todos los usuarios no tiene con qué actualizarse", TestOfficeHubSinPaquete2029);
            Run("versión 2.0.29", TestVersion2029);
            // --- 2.0.30 (Pruebas2030.cs)
            Run("la captura: Office Hub se prueba como servicio y su detalle no se reemplaza por uno falso", TestOfficeHubComoServicio2030);
            Run("versión 2.0.30", TestVersion2030);
            // --- 2.0.31 (Pruebas2030.cs)
            Run("la grabación: el genérico de Windows ya elegido no se ofrece para forzar (High Definition Audio Device)", TestGenericoDeWindowsElegido2031);
            Run("versión 2.0.31", TestVersion2031);
            // --- 2.0.32 (Pruebas2032.cs)
            Run("se actualiza solo: la versión nueva en GitHub con su entrega y su SHA-256", TestVersionNuevaEnGitHub2032);
            Run("se actualiza solo: bajar, verificar y preparar la entrega", TestPrepararVersionNueva2032);
            Run("se actualiza solo: el guion que instala y vuelve a abrir", TestGuionDeActualizacion2032);
            Run("versión 2.0.32", TestVersion2032);
            // --- 2.0.33
            Run("buscar actualización de Actualizador desde Opciones y desde Más", TestVersion2033);
            // --- 2.0.34
            Run("la versión nueva se busca sin la API de GitHub (límite por conexión)", TestVersionSinApi2034);
            // --- 2.0.35 (Pruebas2035.cs)
            Run("relevamiento: «Marcar todo» no vuelve a marcar lo que ya falló o no quedó", TestMarcarTodoNoRepite2035);
            Run("relevamiento: la instalación sola que no quedó no se repite en cada apertura", TestInstalacionSolaQueNoQuedo2035);
            Run("relevamiento: Publicar.ps1 en Windows PowerShell 5.1", TestPublicarEnPowerShell51_2035);
            Run("versión 2.0.35", TestVersion2035);
            // --- 2.0.36 (Pruebas2036.cs)
            Run("GitHub arma y publica la versión solo (sin descargar nada)", TestPublicaGitHub2036);
            Run("Publicar: la sesión de GitHub vale aunque no esté Git", TestSesionSinGit2036);
            Run("versión 2.0.36", TestVersion2036);
            // --- 2.0.37 (Pruebas2037.cs)
            Run("la portable busca su propia entrega y se actualiza sola", TestPortableBuscaSuEntrega2037);
            Run("la portable: bajar, verificar y preparar su entrega", TestPortablePrepara2037);
            Run("la portable: el guion que copia encima y la vuelve a abrir", TestGuionPortable2037);
            Run("versión 2.0.37", TestVersion2037);
            // --- 2.0.38 (Pruebas2038.cs)
            Run("relevamiento: la consulta de versión nueva de otra versión no se reusa", TestConsultaDeOtraVersion2038);
            Run("relevamiento: los guiones salen de la carpeta bajada antes de abrir y borrar", TestGuionesSalenDeLaCarpeta2038);
            Run("versión 2.0.38", TestVersion2038);
            // --- 2.0.39 (Pruebas2039.cs)
            Run("la portable pesa menos: sin la consola ni las bibliotecas de WPF", TestPortableLiviana2039);
            Run("la portable borra lo que trajeron versiones anteriores y ya no usa", TestPortableBorraLoViejo2039);
            Run("versión 2.0.39", TestVersion2039);
            // --- 2.0.40 (Pruebas2040.cs)
            Run("Npcap y los instaladores que no aceptan el modo silencioso", TestReglasSinSilencio2040);
            Run("Npcap 1.82 → 1.90 se instala con su ventana (la captura)", TestNpcapConSuVentana2040);
            Run("un instalador que en silencio se niega (NSIS 2) se abre con su ventana", TestSeNiegaEnSilencioSeAbreConVentana2040);
            Run("Npcap por winget: con --interactive, sólo esa fila", TestNpcapPorWinget2040);
            Run("versión 2.0.40", TestVersion2040);
            // --- 2.0.41 (Pruebas2041.cs)
            Run("Tor Browser: el archivo de versiones, el instalador oficial y su SHA-256", TestTorFuentes2041);
            Run("Tor Browser: su carpeta y cuándo se actualiza desde acá", TestTorCarpeta2041);
            Run("Tor Browser: los guiones (apartar, instalar, copiar los datos, volver atrás)", TestTorGuiones2041);
            Run("Tor Browser 16.0.1 → 16.0.3 se actualiza solo (la captura)", TestTorSeActualizaSolo2041);
            Run("Tor Browser: lo que no se verifica no se ejecuta, y si no queda vuelve atrás", TestTorVerificaYVuelveAtras2041);
            Run("Tor Browser abierto: sólo se cierra el de su carpeta", TestTorAbierto2041);
            Run("relevamiento: nada elevado toma rutas de %SystemRoot% ni nombres sueltos", TestRelevamientoRutas2041);
            Run("versión 2.0.41", TestVersion2041);
            // --- 2.0.42 (Pruebas2042.cs)
            Run("lo que falla no pasa a «Al día» (Outlook para todos los usuarios, la captura de las 18:21)", TestFallaNoPasaAAlDia2042);
            Run("versión 2.0.42", TestVersion2042);
            // --- 2.0.43 (en Pruebas2042.cs)
            Run("Visual C++ 2012 que convive con la 11.0.61030 sigue «Al día» (la grabación de las 18:43)", TestRuntimeQueConviveSigueAlDia2043);
            Run("versión 2.0.43", TestVersion2043);
            // --- 2.0.44 (Pruebas2044.cs)
            Run("Epic Online Services: el manifiesto no trae modo silencioso (ZIP con un .exe)", TestSinModoSilencioso2044);
            Run("Epic Online Services 5.4.0 → 5.8.0 se reinstala con la ventana de su instalador (el diagnóstico)", TestEosConSuVentana2044);
            Run("con la ventana sólo para el instalador nuevo, la anterior se desinstala en silencio", TestDesinstalaEnSilencio2044);
            Run("Instalar.cmd sin el SDK de .NET 8 usa la versión publicada por GitHub (la foto)", TestInstalarSinSdk2044);
            Run("auditoría: el aprovisionamiento para todos sólo toma copias de la Store", TestAprovisionaSoloDeLaStore2044);
            Run("relevamiento: una copia anterior del mismo paquete de winget dice con cuál convive (Kingston SSD Manager)", TestCopiaAnteriorDelMismoPaquete2044);
            Run("versión 2.0.44", TestVersion2044);
            // --- 2.0.45 (Pruebas2045.cs)
            Run("redirecciones con cookies (Epic Online Services: «demasiadas redirecciones»)", TestRedireccionesConCookies2045);
            Run("Epic Online Services: si falla la descarga directa, la baja winget download y se verifica igual (la captura de las 20:55)", TestEosConWingetDownload2045);
            Run("versión 2.0.45", TestVersion2045);
            // --- 2.0.46 (Pruebas2046.cs)
            Run("firma propia de las versiones: formato, claves y lo que se rechaza", TestFirmaDeVersiones2046);
            Run("lo que firma Windows PowerShell (Firmar.cmd) lo acepta el programa", TestFirmaDePowerShell2046);
            Run("con claves en el programa, sólo se instala sola una versión firmada", TestActualizacionSoloFirmada2046);
            Run("antes de instalar, la firma se verifica contra lo bajado", TestInstalaSoloLoFirmado2046);
            Run("Firmar.cmd y sus guiones arman lo mismo que verifica el programa", TestGuionesDeFirma2046);
            Run("versión 2.0.46", TestVersion2046);
            // --- 2.0.47 (Pruebas2047.cs)
            Run("«Herramienta creada por Federico Bangher» en Acerca de, el ejecutable y Aplicaciones instaladas", TestCredito2047);
            Run("un servidor que no responde se consulta una sola vez y con menos espera (go.acdsystems.com)", TestServidoresSinRespuesta2047);
            Run("los tiempos de la búsqueda no repiten «páginas oficiales»", TestTiemposSinRepetir2047);
            Run("versión 2.0.47", TestVersion2047);
            // --- 2.0.48 (Pruebas2048.cs)
            Run("MSI instalado para todos: se repite con ALLUSERS=1 (GridCraft, PdfCraft, WordCraft)", TestTodosLosUsuarios2048);
            Run("«hay otra instalación en curso» (1618): se espera y se repite (GameInput, Visual C++)", TestOtraInstalacionEnCurso2048);
            Run("Logi Options+: desinstalación silenciosa documentada; si no hay, con la ventana del desinstalador", TestLogiOptions2048);
            Run("aprovisionado aunque Windows avise un error: se pregunta qué versión quedó (Outlook, Teams)", TestAprovisionadoAunqueAviseError2048);
            Run("versión 2.0.48", TestVersion2048);
            // --- 2.0.49 (Pruebas2049.cs)
            Run("lo que falló no sale de «Disponibles» hasta que se actualiza", TestFallidaSigueDisponible2049);
            Run("versión 2.0.49", TestVersion2049);
            // --- 2.0.50 (Pruebas2050.cs)
            Run("«portable» con interruptores de instalación es un instalador (Logi Options+ 3.0)", TestPortableQueEsInstalador2050);
            Run("Logi Options+: mismo producto se actualiza encima; si no, reinstalación verificada", TestLogiEncima2050);
            Run("consultas de versiones a GitHub guardadas: menos consultas y sin fallar por el límite", TestConsultasGuardadasDeGitHub2050);
            Run("auditoría: elevado, lo guardado de GitHub sólo en una carpeta que no puede escribir un proceso sin elevar", TestCarpetaProtegida2050);
            Run("la fila de Actualizador dice que se actualiza solo", TestFilaDeActualizador2050);
            Run("versión 2.0.50", TestVersion2050);
            // --- 2.0.51 (Pruebas2051.cs)
            Run("qué procesos siguen instalando (y cuáles no: el agente del programa, Windows)", TestProcesosDeInstalacion2051);
            Run("Logi Options+: se espera la instalación que sigue en segundo plano y a una anterior", TestEsperaInstalacionEnSegundoPlano2051);
            Run("Logi Options+: se guarda el registro de su instalador para el diagnóstico", TestRegistroDelInstaladorDeLogi2051);
            Run("versión 2.0.51", TestVersion2051);
            // --- 2.0.52 (Pruebas2052.cs)
            Run("AIMP: la página de descargas de hoy (5.40.2731 estable, 6.00 RC)", TestPaginaAimpActual2052);
            Run("AIMP: si aimp.ru no responde, se reintenta en la misma búsqueda (y con la dirección sin www)", TestAimpSeReintenta2052);
            Run("sin la página oficial, lo que winget da «Al día» queda sin verificar", TestSinPaginaOficialNoEsAlDia2052);
            Run("servidores que no responden: espera corta recién después de dos días", TestServidoresLentosPorDias2052);
            Run("qué fallas de la red son pasajeras", TestFallaPasajera2052);
            Run("páginas oficiales: la que no respondió se lee de nuevo en la misma búsqueda", TestPaginasOficialesSeReintentan2052);
            Run("winget avisa que un origen falló (castellano, inglés, portugués)", TestOrigenQueFalla2052);
            Run("winget: catálogo al día antes de comparar, y se repite si un origen falló", TestCatalogoDeWingetAlDia2052);
            Run("descarga anticipada: dónde la busca winget y qué se baja", TestDescargaAnticipadaReglas2052);
            Run("descarga anticipada: mientras se instala uno se bajan los siguientes", TestDescargaAnticipadaTanda2052);
            Run("Windows Update: las comunes se instalan juntas (y de a una si falla)", TestWindowsUpdateJuntas2052);
            Run("todo de una vez: casilla en la confirmación, sólo con lo nuevo", TestTodoDeUnaVez2052);
            Run("versión 2.0.52", TestVersion2052);
            // --- 2.0.53 (Pruebas2053.cs)
            Run("limpieza del registro: el nombre del programa sin versión ni arquitectura", TestNombreSinVersion2053);
            Run("limpieza del registro: sólo claves de desinstalación y paquetes oemNN.inf", TestClavesQueSePuedenTocar2053);
            Run("limpieza del registro: qué hay detrás de cada entrada (archivos, MSI, unidades)", TestQueHayDetras2053);
            Run("limpieza del registro: entradas viejas de programas (huérfanas, mismo desinstalador, copias instaladas)", TestProgramasQueSobran2053);
            Run("limpieza del registro: controladores viejos sin uso (AMD, repetidos, en uso, arranque, impresoras)", TestControladoresQueSobran2053);
            Run("limpieza del registro: lista de controladores (Get-WindowsDriver y pnputil en inglés y castellano)", TestListaDeControladores2053);
            Run("limpieza del registro: al terminar, sólo lo que se actualizó", TestSoloLoActualizado2053);
            Run("limpieza del registro: respaldo .reg antes de borrar, sin forzar, auditoría y política", TestBorrarConRespaldo2053);
            Run("limpieza del registro: después de instalar y en todo el equipo", TestLimpiezaAlTerminar2053);
            Run("limpieza del registro: ventana, confirmación y consola", TestLimpiezaEnLaVentanaYLaConsola2053);
            Run("versión 2.0.53", TestVersion2053);
            // --- 2.0.54 (Pruebas2054.cs)
            Run("red: una conexión por servidor, no una por pedido", TestConexionesReutilizadas2054);
            Run("red: cookies entre los saltos de un pedido (Epic), cada salto validado", TestCookiesEntreSaltos2054);
            Run("red: errores HTTP (404, 407) con el mismo mensaje", TestErroresHttp2054);
            Run("red: una respuesta que deja de enviar datos no cuelga la búsqueda", TestLecturaColgada2054);
            Run("red: pedazo de un archivo (Range) y Content-Disposition", TestPedazoDeArchivo2054);
            Run("red: sin verificación de certificados global; sólo TLS 1.2 y 1.3", TestSinVerificacionGlobal2054);
            Run("seguridad: funciones nativas sólo de System32 (DLL plantada junto a la portable)", TestDllSoloDeSystem322054);
            Run("rendimiento: expresiones regulares guardadas ya armadas", TestExpresionesGuardadas2054);
            Run("seguridad: entrega con nombres «:» o que ocupa demasiado descomprimida", TestZipDeEntregaSeguro2054);
            Run("comparaciones de texto ordinales (sin depender del idioma)", TestComparacionesOrdinales2054);
            Run("versión 2.0.54", TestVersion2054);
            // --- 2.0.55 (Pruebas2055.cs)
            Run("AMD Chipset Software: se compara con amd.com y se instala sólo firmado por AMD", TestAmdChipsetCatalogo2055);
            Run("AMD Chipset Software: versión e instalador de la página (número antes que el enlace)", TestAmdChipsetPagina2055);
            Run("drivers.amd.com: Referer de www.amd.com, y a nadie más", TestRefererAmd2055);
            Run("versión 2.0.55", TestVersion2055);
            // --- 2.0.56 (Pruebas2056.cs)
            Run("AMD PCI: lo que Windows eligió no vuelve a «Disponibles»; una falla de verdad sí", TestAmdPciLoEligioWindows2056);
            Run("controladores del chipset de AMD: se actualizan con AMD Chipset Software", TestPistaChipsetAmd2056);
            Run("versión instalada desconocida: no se da por al día (Compresor WinRAR)", TestVersionDesconocidaNoEsAlDia2056);
            Run("el mismo programa y versión dos veces: queda la comparada (Copilot)", TestFilasRepetidas2056);
            Run("app de la Store que también figura como programa (Photos)", TestAppDeLaStoreComoPrograma2056);
            Run("componente con su programa (Mozilla Maintenance Service con Firefox)", TestComponenteConSuPrograma2056);
            Run("versión 2.0.56", TestVersion2056);
            // --- 2.0.57 (Pruebas2057.cs)
            Run("la instalada y la portable sin lo que no usan (WPF, depuración, .NET sin referenciar)", TestRecorte2057);
            Run("winget de a 4: qué va junto, qué de a una (Windows Installer) y qué solo al final", TestCarriles2057);
            Run("winget de a 4: el reparto (máximo, Windows Installer de a una, complemento después)", TestReparto2057);
            Run("winget de a varios (sólo con ACTUALIZADOR_INSTALACIONES_A_LA_VEZ): una tanda simulada", TestInstalaDeACuatro2057);
            Run("winget: se instala de a uno y los instaladores se bajan de a 4 por adelantado (2.0.58)", TestDescargasDeACuatro2057);
            Run("versión 2.0.57", TestVersion2057);
            // --- 2.0.58: se instala de a uno, se baja de a 4 (Pruebas2057.cs)
            Run("versión 2.0.58", TestVersion2058);
            // --- 2.0.59: «algunos da error y otros abre la página para descargar» (Pruebas2059.cs)
            Run("GitHub: los instaladores de Telegram 7.5.2 («td-setup-win-x64») y «arm» es ARM", TestInstaladoresTelegram2059);
            Run("GitHub: la versión guardada sin su instalador se vuelve a consultar (Telegram 7.5.2)", TestListaGuardadaSinInstalador2059);
            Run("GitHub: al actualizar se vuelve a buscar el instalador antes de abrir la página", TestReintentoAlActualizar2059);
            Run("la copia anterior que deja el instalador nuevo al lado: cuál es y cómo se desinstala", TestCopiaAnterior2059);
            Run("balenaEtcher 2.1.12 como «Etcher»: actualizada, y se quita la 2.1.9", TestEtcherAlLado2059);
            Run("UltiMaker Cura: se instala desde acá y se desinstala la versión anterior", TestCuraSeActualiza2059);
            Run("catálogo: sin firmante fijo sólo con el firmante de lo instalado", TestFirmanteDelCatalogo2059);
            Run("Windows Update 0x800F081F: se repara con DISM y se reintenta", TestRepararWindowsUpdate2059);
            Run("versión 2.0.59", TestVersion2059);
            // --- 2.0.60: auditoría de seguridad de nivel empresarial (Pruebas2060.cs)
            Run("seguridad: sello de las opciones que lee el programa elevado (HMAC con clave sólo de administradores)", TestSelloDeOpciones2060);
            Run("seguridad: política «fuenteVersiones» y «exigirFirmaVersiones»; la entrega, del proyecto consultado", TestPoliticaDeVersiones2060);
            Run("seguridad: version_nueva.json sólo avisa; antes de instalarse sola se vuelve a consultar", TestVersionGuardadaNoSeInstalaSinConsultar2060);
            Run("seguridad: catálogo de fuentes sin sello, sólo interruptores simples", TestCatalogoSinSello2060);
            Run("seguridad: página indicada sin sello, nada sin firma como administrador", TestPaginaIndicadaSinSello2060);
            Run("seguridad: registro de la autoinstalación, entorno limpio y guiones de instalación", TestEndurecimiento2060);
            Run("versión 2.0.60", TestVersion2060);
            // --- 2.0.61: diagnóstico del 10/12/2026 (Pruebas2061.cs)
            Run("Claude: «Reinicie la aplicación» de winget queda pendiente de cerrarlo, no «Falló»", TestReinicieLaAplicacion2061);
            Run("Windows Update «En curso» (sin error): pendiente o requiere reiniciar, no «Falló»", TestWindowsUpdateEnCurso2061);
            Run("Epic Games Launcher y Steam: nunca se aconseja ni se hace desinstalarlos (borra los juegos)", TestEpicNoSeDesinstala2061);
            Run("versión 2.0.61", TestVersion2061);
            // --- 2.0.62: «tarda mucho en hacer el escaneo» (Pruebas2062.cs)
            Run("Catálogo: estado de la búsqueda, página inválida legible y consultas vencidas guardadas", TestCatalogoSaludYPagina2062);
            Run("Catálogo con errores: se deja de consultar enseguida, sin repetir con esperas", TestCatalogoConFallasNoDemora2062);
            Run("Catálogo con errores: se compara con lo que respondió en los últimos días", TestCatalogoUsaLoGuardado2062);
            Run("versión 2.0.62", TestVersion2062);
            // --- 2.0.63: «que NO actualice firmware NI bios, que no busque» (Pruebas2063.cs)
            Run("BIOS y firmware: no se buscan ni se instalan (se activan en Opciones o con --con-firmware)", TestSinBiosNiFirmware2063);
            Run("versión 2.0.63", TestVersion2063);
            // --- 2.0.64: «después de un rato de uso el programa se cierra solo» (Pruebas2064.cs)
            Run("Sesiones que terminan sin cerrarse: qué estaba haciendo y el error", TestSesionesQueTerminanSinCerrarse2064);
            Run("Lo que registró Windows de Actualizador.exe (errores, .NET, apagados)", TestEventosDeWindows2064);
            Run("La versión nueva no cierra la ventana mientras se usa; hilos protegidos", TestActualizacionPropiaNoCierraEnUso2064);
            Run("versión 2.0.64", TestVersion2064);
            // --- 2.0.65: auditoría completa (Pruebas2065.cs)
            Run("winget: «source» con las opciones que acepta (el catálogo se actualiza de verdad)", TestOrigenesDeWinget2065);
            Run("Catálogo de Microsoft Update: «Too many search requests» deja de consultar enseguida", TestCatalogoPideEsperar2065);
            Run("Ventana, aviso y consola: errores sin avisos anidados; compatibilidad normal sin aviso", TestAuditoriaVentanaYEntorno2065);
            Run("versión 2.0.65", TestVersion2065);
            // --- 2.0.66: actualización automática al iniciar Windows (Pruebas2066.cs)
            Run("Actualización automática: qué se instala solo y qué queda", TestQueSeActualizaSolo2066);
            Run("Actualización automática: recordatorios y avisos", TestRecordatorios2066);
            Run("Actualización automática: la tarea al iniciar la sesión", TestTareaAlIniciarWindows2066);
            Run("versión 2.0.66", TestVersion2066);
            Run("2.0.67: la actualización automática avisa al empezar y espera a que se cierre la ventana", TestAvisaAlEmpezar2067);
            Run("2.0.67: abierta como administrador con otra cuenta", TestOtraCuenta2067);
            Run("2.0.67: la tarea de la versión anterior se actualiza sola", TestTareaVieja2067);
            Run("versión 2.0.67", TestVersion2067);
            Run("2.0.68: Microsoft Office (todas las versiones) en lugar de 7-Zip", TestOfficeEnLugarDe7Zip2068);
            Run("2.0.68: Opciones en el tema oscuro y letra más grande", TestOpcionesEnOscuro2068);
            Run("versión 2.0.68", TestVersion2068);
            Run("2.0.69: la revisión programada no repite lo que buscó la actualización automática", TestNoSeRepiteLaRevision2069);
            Run("2.0.69: una sola ventana de Actualizador", TestUnaSolaVentana2069);
            Run("versión 2.0.69", TestVersion2069);
            Run("2.0.70: la carpeta de lo instalado por Windows Installer (Double Commander)", TestCarpetaDeLoInstaladoPorMsi2070);
            Run("versión 2.0.70", TestVersion2070);
            Run("2.0.71: la opción de cerrar lo abierto aparece siempre y ve todos los programas y apps", TestCerrarSiempre2071);
            Run("versión 2.0.71", TestVersion2071);
            Run("2.0.72: paquetes de Python (pip) contra PyPI, sin romper lo instalado", TestPaquetesDePython2072);
            Run("2.0.72: Node.js de nodejs.org, la última de la misma rama", TestNodeJs2072);
            Run("2.0.72: de GitHub no se actualiza (de fábrica)", TestSinGitHub2072);
            Run("versión 2.0.72", TestVersion2072);
            Run("2.0.73: los paquetes de Python se instalan y no salen dos veces (3.15 y 3.15t)", TestPythonSeInstala2073);
            Run("2.0.73: lo que ni se intentó no cuenta como falla; recordatorios de Python", TestFallasNoIntentadas2073);
            Run("2.0.73: opciones de la revisión programada, mensaje de GitHub y Node.js", TestOpcionesDelAviso2073);
            Run("2.0.73: Python de otras cuentas y entornos de PyCharm (se muestran, no se ejecutan)", TestPythonDeOtrasCuentas2073);
            Run("2.0.73: un servidor que tarda y corta no demora cada búsqueda", TestServidorQueCorta2073);
            Run("2.0.73: lo que falla siempre igual no se repite solo", TestFallasQueSeRepiten2073);
            Run("versión 2.0.73", TestVersion2073);
            Run("2.0.74: Gpg4win desde su página oficial; GNU Privacy Guard se actualiza con él", TestGpg4win2074);
            Run("2.0.74: Greenshot: fallar por estar abierto no lo deja sin marcar", TestGreenshotAbierto2074);
            Run("versión 2.0.74", TestVersion2074);
            Run("2.0.75: Teams classic y Teams Machine-Wide Installer: discontinuados, se desinstalan", TestTeamsClasico2075);
            Run("versión 2.0.75", TestVersion2075);
            Run("2.0.76: Microsoft.UI.Xaml para todos los usuarios: también con la API de Windows", TestXamlParaTodos2076);
            Run("versión 2.0.76", TestVersion2076);
            Run("2.0.77: Epic Games Launcher: la app nueva no se confunde con el launcher anterior", TestEpicNuevo2077);
            Run("versión 2.0.77", TestVersion2077);
            Run("2.0.78: una búsqueda por día; la ventana abre sin buscar y muestra lo de hoy", TestUnaBusquedaPorDia2078);
            Run("2.0.78: Ghostscript con su página oficial", TestGhostscript2078);
            Run("versión 2.0.78", TestVersion2078);
            Run("2.0.79: «Todas las apps de Microsoft Store» no cuenta como pendiente", TestQuedaSinFilaDeLaStore2079);
            Run("2.0.79: lo que quedó de la búsqueda de hoy se ve en la ventana", TestLoQueQuedoSeVe2079);
            Run("2.0.79: Opciones se desplaza sin romperse y se lee en el tema oscuro", TestOpcionesSeDesplazanYSeLeen2079);
            Run("versión 2.0.79", TestVersion2079);
            Run("2.0.80: Claude se actualiza sola (winget no la puede actualizar)", TestClaudeSeActualizaSola2080);
            Run("2.0.80: lo que ya quedó actualizado en otra fila no es una falla", TestCopilotYaActualizado2080);
            Run("2.0.80: los errores de Windows al aprovisionar, con su código", TestErroresDeWindowsConCodigo2080);
            Run("versión 2.0.80", TestVersion2080);
            Console.WriteLine();
            Console.WriteLine("Resultado: " + passed + " correctas, " + failed + " fallidas.");
            return failed == 0 ? 0 : 1;
        }

        static void Run(string name, Action test)
        {
            Console.WriteLine("» " + name);
            try { test(); }
            catch (Exception ex) { failed++; Console.WriteLine("  EXCEPCIÓN: " + ex); }
        }
    }
}
