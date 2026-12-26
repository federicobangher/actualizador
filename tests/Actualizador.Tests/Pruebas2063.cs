// Pruebas de la 2.0.63 (usuario, 16/12/2026: «quiero que NO actualice firmware NI bios, eso que no busque, así de paso se acelera
// el proceso»). BIOS y firmware quedan fuera de fábrica: la herramienta del fabricante del equipo no se consulta y lo que Windows
// Update ofrece de BIOS o firmware no se muestra ni se instala. Se puede volver a activar en Opciones o con --con-firmware.
using System;
using Actualizador.Core;
using Actualizador.Inventory;
using Actualizador.Core.Security;
using Actualizador.Updates;
using Consola2063 = global::Actualizador.Cli.Program;

namespace Actualizador.Tests
{
    public static partial class Program
    {
        static UpdateContext ContextoEscritorio2063(bool firmware)
        {
            var ctx = new UpdateContext();
            ctx.Os = new OsInfo(); ctx.Os.IsWindows = true; ctx.Os.IsServer = false; ctx.Os.Major = 10; ctx.Os.Build = 26100;
            ctx.Options.IncludeFirmware = firmware;
            return ctx;
        }

        static void TestSinBiosNiFirmware2063()
        {
            Check(!new UpdateOptions().IncludeFirmware, "de fábrica, BIOS y firmware no se buscan");

            // La herramienta del fabricante del equipo (Dell Command | Update, Lenovo System Update, HP): no se consulta.
            var oem = new OemToolsProvider();
            Eq(OemToolsProvider.FirmwareOffNote, oem.Unavailable(ContextoEscritorio2063(false)), "sin firmware: el fabricante del equipo no se consulta");
            Check(OemToolsProvider.FirmwareOffNote.Contains("no se buscan ni se instalan") && OemToolsProvider.FirmwareOffNote.Contains("Opciones"), "la nota dice dónde cambiarlo");
            Eq(null, oem.Unavailable(ContextoEscritorio2063(true)), "activado en Opciones: se consulta como antes");
            var sinFabricantes = ContextoEscritorio2063(true);
            sinFabricantes.Options.QueryVendors = false;
            Check(oem.Unavailable(sinFabricantes) != null, "y sigue respetando «sin fabricantes»");

            // Lo que Windows Update ofrece de BIOS o firmware.
            Check(WindowsUpdateProvider.IsFirmwareOffer("Intel Corporation - Firmware - 2.3.0.2", "Firmware", @"UEFI\RES_{00000000-0000-0000-0000-000000000000}"), "clase Firmware");
            Check(WindowsUpdateProvider.IsFirmwareOffer("LENOVO - Firmware - 1.43.0.0", null, null), "«- Firmware -» en el título");
            Check(WindowsUpdateProvider.IsFirmwareOffer("Dell, Inc. - Firmware - 1.24.0", "", ""), "Dell");
            Check(WindowsUpdateProvider.IsFirmwareOffer("Microsoft driver update for Surface UEFI", null, null), "UEFI de Surface");
            Check(WindowsUpdateProvider.IsFirmwareOffer("HP Inc. - SoftwareComponent - 1.0.0 BIOS Config", "SoftwareComponent", null), "componente de la BIOS");
            Check(WindowsUpdateProvider.IsFirmwareOffer("Algo", "Extension", @"UEFI\RES_{11111111-2222-3333-4444-555555555555}"), "identificador UEFI\\");
            Check(!WindowsUpdateProvider.IsFirmwareOffer("Realtek Semiconductor Corp. - Net - 10.68.815.2023", "Net", @"PCI\VEN_10EC&DEV_8168"), "una placa de red no");
            Check(!WindowsUpdateProvider.IsFirmwareOffer("INTEL - System - 2306.4.3.0", "System", @"PCI\VEN_8086&DEV_A360"), "Intel Management Engine (controlador) no");
            Check(!WindowsUpdateProvider.IsFirmwareOffer("Intel(R) Management Engine Interface", "System", null), "por el nombre tampoco");
            Check(!WindowsUpdateProvider.IsFirmwareOffer("Biostar Microtech - Net", "Net", null) && !WindowsUpdateProvider.IsFirmwareOffer(null, null, null), "palabras sueltas y vacío no");

            // El dispositivo de la BIOS tampoco se lista (el Catálogo de Microsoft Update ya no lo comparaba).
            var bios = Controlador("System Firmware", "ASRock", "Firmware", "1.0.0.0", @"UEFI\RES_{A1B2C3D4-0000-0000-0000-000000000000}");
            Check(CatalogRules.IsFirmware(null, bios) && !CatalogRules.ShouldCheck(bios), "el dispositivo de la BIOS es firmware y el catálogo no lo compara");

            // La política de la empresa con la configuración fijada: nunca BIOS ni firmware.
            var o = new UpdateOptions();
            o.IncludeFirmware = true;
            var fija = new Policy();
            fija.LockSettings = true;
            UpdateManager.ApplyPolicyToOptions(fija, o);
            Check(!o.IncludeFirmware, "configuración fijada por la empresa: sin BIOS ni firmware");
            var libre = new UpdateOptions();
            libre.IncludeFirmware = true;
            UpdateManager.ApplyPolicyToOptions(new Policy(), libre);
            Check(libre.IncludeFirmware, "sin política: lo que elija el usuario");

            // Consola: --con-firmware.
            Consola2063.Args a; string e;
            Check(Consola2063.Parse(new[] { "buscar" }, out a, out e) && !a.Firmware, "consola: de fábrica sin firmware");
            Check(Consola2063.Parse(new[] { "buscar", "--con-firmware" }, out a, out e) && a.Firmware, "consola: --con-firmware");

            // La ventana, la revisión programada y la consola pasan la opción (desmarcada si no se eligió).
            string raiz = Raiz();
            if (raiz != null)
            {
                string app = Leer(raiz, "src/Actualizador.App/Program.cs");
                Check(app.Contains("s.IncludeFirmware = Json.Str(o, \"incluirFirmware\") == \"true\";") && app.Contains("d[\"incluirFirmware\"] = IncludeFirmware;") &&
                      app.Contains("o.IncludeFirmware = IncludeFirmware;"), "opciones de la ventana: se leen, se guardan y se aplican (de fábrica: no)");
                Check(Leer(raiz, "src/Actualizador.App/MainForm.Operations.cs").Contains("ctx.Options.IncludeFirmware = settings.IncludeFirmware;"), "cada búsqueda toma lo de Opciones");
                string form = Leer(raiz, "src/Actualizador.App/OptionsForm.cs");
                Check(form.Contains("Buscar también BIOS y firmware") && form.Contains("settings.IncludeFirmware = firmware.Checked && firmware.Enabled;"), "la casilla en Opciones");
                // 2.0.73: la revisión programada usa las opciones de la actualización automática (SearchOptions, en Automatica.cs).
                Check(Leer(raiz, "src/Actualizador.Aviso/Automatica.cs").Contains("options.IncludeFirmware = ReadOption(\"incluirFirmware\") == \"true\";") &&
                      Leer(raiz, "src/Actualizador.Aviso/Program.cs").Contains("var options = SearchOptions();"), "la revisión programada también");
                string wu = Leer(raiz, "src/Actualizador.Engine/Updates/WindowsUpdateProvider.cs");
                Check(wu.Contains("if (!firmware && type == 2 && IsFirmwareOffer(") && wu.Contains("if (!firmware && CatalogRules.IsFirmware(null, d)) continue;"),
                      "Windows Update: ni la oferta ni el dispositivo de la BIOS");
            }
        }

        static void TestVersion2063()
        {
            Check(VersionUtil.Compare(AppInfo.Version, "2.0.63") >= 0, "Actualizador 2.0.63 o posterior: " + AppInfo.Version);
        }
    }
}
