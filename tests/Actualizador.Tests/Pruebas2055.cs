// Pruebas de la 2.0.55. Captura del usuario (06/12/2026 13:19): AMD Install Manager ofrecía «Chipset Drivers» y Actualizador decía
// «Nada para actualizar»: el paquete de chipset de AMD no se comparaba con nada.
using System;
using Actualizador.Core;
using Actualizador.Updates;

namespace Actualizador.Tests
{
    public static partial class Program
    {
        // Como la página de amd.com: el número de versión («Revision Number») aparece ANTES que el enlace del instalador, y en la misma
        // página hay otros paquetes (RAID) con sus propias versiones.
        const string AmdChipsetPage2055 =
            "<html><head><script>var v = 'amd_chipset_software_9.99.99.999.exe';</script></head><body>" +
            "<h3>Windows 11 - 64-Bit Edition</h3>" +
            "<div class=\"driver\"><h4>AMD Chipset Drivers</h4><dl><dt>Revision Number</dt>\n<dd>8.11.26.148</dd><dt>File Size</dt><dd>79 MB</dd>" +
            "<dt>Release Date</dt><dd>2026-12-03</dd></dl>" +
            "<a class=\"btn\" href=\"https://drivers.amd.com/drivers/amd_chipset_software_8.11.26.148.exe\">Download</a></div>" +
            "<div class=\"driver\"><h4>AMD RAID Installer (SATA, NVMe RAID)</h4><dl><dt>Revision Number</dt><dd>8.03.24.733</dd></dl>" +
            "<a href=\"https://drivers.amd.com/drivers/amd_raid_software_8.03.24.733.zip\">Download</a></div>" +
            "<h3>Windows 10 - 64-Bit Edition</h3>" +
            "<div class=\"driver\"><h4>AMD Chipset Drivers</h4><dl><dt>Revision Number</dt><dd>8.11.26.148</dd></dl>" +
            "<a class=\"btn\" href=\"https://drivers.amd.com/drivers/amd_chipset_software_8.11.26.148.exe\">Download</a></div>" +
            "</body></html>";

        static InstalledProgram Prog2055(string name, string version, string publisher)
        {
            return new InstalledProgram { Name = name, Version = version, Publisher = publisher };
        }

        static void TestAmdChipsetCatalogo2055()
        {
            var check = VendorCatalog.Find("amd-chipset-software");
            Check(check != null, "AMD Chipset Software está en el catálogo de fuentes oficiales");
            if (check == null) return;
            Eq(VendorFeed.PageRegex, check.Feed, "la versión sale de la página de amd.com");
            Check(check.Url.StartsWith("https://www.amd.com/", StringComparison.Ordinal) && check.MirrorUrls.Length >= 2, "página de amd.com y otras dos de respaldo");
            Check(check.Install == VendorInstall.SignedInstaller && Array.IndexOf(check.Signers, "Advanced Micro Devices, Inc.") >= 0, "sólo se instala con la firma de AMD");
            Check(check.ShowInstaller && check.SilentArgs == null, "se abre el instalador de AMD (no se inventan interruptores)");

            var chipset = Prog2055("AMD Chipset Software", "7.11.26.2142", "Advanced Micro Devices, Inc.");
            Check(VendorCatalog.Match(chipset) == check, "«AMD Chipset Software» se compara con amd.com");
            Check(VendorCatalog.Match("AMD Chipset Software") == check, "también por nombre solo (deduplicación)");
            Check(VendorCatalog.Match(Prog2055("AMD Software: Adrenalin Edition", "25.11.1", "Advanced Micro Devices, Inc.")) != check, "AMD Software (Adrenalin) no es el chipset");
            Check(VendorCatalog.Match(Prog2055("AMD Chipset Software Uninstaller", "1.0", "AMD")) != check, "otro nombre no");

            Check(check.Allows(new Uri("https://drivers.amd.com/drivers/amd_chipset_software_8.11.26.148.exe")), "el instalador de drivers.amd.com se acepta");
            Check(!check.Allows(new Uri("http://drivers.amd.com/drivers/amd_chipset_software_8.11.26.148.exe")), "por HTTP no");
            Check(!check.Allows(new Uri("https://drivers.amd.com.example.net/amd_chipset_software_8.11.26.148.exe")), "otro dominio que empieza igual no");
        }

        static void TestAmdChipsetPagina2055()
        {
            var check = VendorCatalog.Find("amd-chipset-software");
            if (check == null) { Check(false, "falta AMD Chipset Software en el catálogo"); return; }
            string url;
            Eq("8.11.26.148", VendorCatalog.ParsePage(check, AmdChipsetPage2055, out url), "la versión publicada (no la del script ni la del RAID)");
            Eq("https://drivers.amd.com/drivers/amd_chipset_software_8.11.26.148.exe", url, "el instalador de esa versión, aunque el número aparezca antes que el enlace");

            // Sólo el número (sin enlace): se compara igual, sin instalador.
            string soloNumero = "<h4>AMD Chipset Drivers</h4><dl><dt>Revision Number</dt><dd>8.11.26.148</dd></dl>";
            Eq("8.11.26.148", VendorCatalog.ParsePage(check, soloNumero, out url), "sólo «Revision Number»");
            Check(url == null, "sin enlace, sin instalador");

            // Sólo el enlace, relativo al protocolo.
            string soloEnlace = "<a href=\"//drivers.amd.com/drivers/amd_chipset_software_8.12.01.200.exe\">Download</a>";
            Eq("8.12.01.200", VendorCatalog.ParsePage(check, soloEnlace, out url), "sólo el enlace");
            Eq("https://drivers.amd.com/drivers/amd_chipset_software_8.12.01.200.exe", url, "el enlace se completa con https");

            // Un paquete que no es el chipset no da versión.
            Check(VendorCatalog.ParsePage(check, "<h4>AMD RAID Installer</h4><dt>Revision Number</dt><dd>8.03.24.733</dd>", out url) == null, "el RAID no es el chipset");

            // Con la versión instalada vieja, hay actualización.
            Check(VersionUtil.IsNewer("8.11.26.148", "7.11.26.2142"), "8.11.26.148 es más nueva que 7.11.26.2142");
        }

        static void TestRefererAmd2055()
        {
            Eq("https://www.amd.com/", Http.RefererFor(new Uri("https://drivers.amd.com/drivers/amd_chipset_software_8.11.26.148.exe")), "drivers.amd.com: viene de www.amd.com");
            Check(Http.RefererFor(new Uri("https://www.amd.com/en/support.html")) == null, "a la página no hace falta");
            Check(Http.RefererFor(new Uri("https://www.7-zip.org/download.html")) == null, "a ningún otro sitio se le manda");
            Check(Http.RefererFor(new Uri("https://drivers.amd.com.example.net/x.exe")) == null, "ni a un dominio que empieza igual");
            Check(Http.RefererFor(null) == null, "sin dirección, nada");
        }

        static void TestVersion2055()
        {
            Check(VersionUtil.Compare(AppInfo.Version, "2.0.55") >= 0, "Actualizador 2.0.55 o posterior: " + AppInfo.Version);
        }
    }
}
