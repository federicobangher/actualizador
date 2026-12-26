// Pruebas de la 2.0.70 (diagnóstico del usuario, 26/12/2026 10:30): Double Commander 1.2.13 (GitHub, .msi sin firma) no se instalaba
// nunca: «el instalador no tiene firma digital y no se pudo comprobar que lo instalado tampoco la tenga». Su entrada de «Aplicaciones»
// no trae InstallLocation, el desinstalador es MsiExec y el ícono está en el caché de Windows Installer: no se encontraba la carpeta
// (C:\Program Files\Double Commander, según el registro de MSI de su instalación del 18/12).
using System;
using System.Collections.Generic;
using Actualizador.Core;
using Actualizador.Updates;

namespace Actualizador.Tests
{
    public static partial class Program
    {
        static void TestCarpetaDeLoInstaladoPorMsi2070()
        {
            const string codigo = "{0A534F6D-41DF-4E93-BC0B-ED1A00C7AD62}";
            var dc = new InstalledProgram
            {
                Name = "Double Commander", Version = "1.2.12", Publisher = "Alexander Koblov", InstallLocation = "",
                DisplayIcon = @"C:\WINDOWS\Installer\" + codigo + @"\ProductIcon",
                UninstallString = "MsiExec.exe /X" + codigo, IsWindowsInstaller = true,
                RegistryKey = @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\" + codigo
            };
            string pedido = null;
            var dirs = VendorProvider.InstalledFolders(dc, delegate(string c) { pedido = c; return new List<string> { @"C:\Program Files\Double Commander" }; });
            Check(pedido == codigo, "se le pregunta a Windows Installer por su ProductCode: " + pedido);
            Check(dirs.Exists(delegate(string d) { return d == @"C:\Program Files\Double Commander"; }), "aparece la carpeta donde está doublecmd.exe: " + string.Join(" | ", dirs.ToArray()));
            Check(!dirs.Exists(delegate(string d) { return d.IndexOf("ProductIcon", StringComparison.OrdinalIgnoreCase) >= 0; }), "el ícono del caché de Windows Installer no es una carpeta del programa");

            // Sin ProductCode (no es MSI) no se consulta Windows Installer; la carpeta sale del ícono.
            var exe = new InstalledProgram { Name = "Programa", DisplayIcon = "\"C:\\Program Files\\Programa\\programa.exe\",0", UninstallString = "\"C:\\Program Files\\Programa\\unins000.exe\"", RegistryKey = @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Programa_is1" };
            bool consulto = false;
            dirs = VendorProvider.InstalledFolders(exe, delegate(string c) { consulto = true; return new List<string>(); });
            Check(!consulto, "sin ProductCode no se consulta Windows Installer");
            Check(dirs.Count >= 1 && dirs[0] == @"C:\Program Files\Programa", "la carpeta del ícono: " + string.Join(" | ", dirs.ToArray()));
            Check(dirs.FindAll(delegate(string d) { return d.Equals(@"C:\Program Files\Programa", StringComparison.OrdinalIgnoreCase); }).Count == 1, "sin repetidas");
            Check(VendorProvider.InstalledFolders(dc, delegate(string c) { throw new InvalidOperationException("msi.dll"); }) != null, "si Windows Installer falla, no se rompe");
            Check(VendorProvider.InstalledFolders(null, null).Count == 0, "sin programa, nada");

            Eq(@"C:\Program Files\X", VendorProvider.DirOfIcon("\"C:\\Program Files\\X\\x.exe\",0"), "ícono con índice");
            Eq(@"C:\Program Files\X", VendorProvider.DirOfIcon(@"C:\Program Files\X\x.exe"), "ícono sin índice");
            Eq(@"C:\Program Files\X", VendorProvider.DirOfIcon(@"C:\Program Files\X\x.exe,-101"), "índice negativo");
            Eq("", VendorProvider.DirOfIcon(@"C:\Program Files\X\x.ico"), "un .ico no dice dónde está el programa");
            Eq("", VendorProvider.DirOfIcon(null), "sin ícono");

            // Con la carpeta, la regla de siempre: lo instalado sin firma y el .msi de la misma familia, de la versión anunciada.
            var props = new Dictionary<string, string> { { "ProductVersion", "1.2.13" }, { "UpgradeCode", "{D220A081-E26D-4ECD-B399-EFEB4D6678EA}" }, { "ProductName", "Double Commander" } };
            Check(VendorProvider.UnsignedReleaseVerdict(true, 0, true, props, new List<string> { codigo }, codigo, "1.2.13", "", dc) == null, "Double Commander 1.2.13 se acepta");
            Check(VendorProvider.UnsignedReleaseVerdict(true, -1, true, props, new List<string> { codigo }, codigo, "1.2.13", "", dc) != null, "sin saber si lo instalado tiene firma, sigue sin aceptarse");
            Check(VendorProvider.UnsignedReleaseVerdict(true, 1, true, props, new List<string> { codigo }, codigo, "1.2.13", "", dc) != null, "si lo instalado tiene firma, tampoco");

            string raiz = Raiz();
            if (raiz == null) return;
            string inst = Leer(raiz, "src/Actualizador.Engine/Updates/VendorProvider.Install.cs");
            Check(inst.Contains("var dirs = InstalledFolders(p, Native.MsiInstalledFolders);"), "la comprobación de la firma usa estas carpetas");
            string native = Leer(raiz, "src/Actualizador.Core/Util/Native.cs");
            Check(native.Contains("MsiGetProductInfoW(productCode, \"LocalPackage\"") && native.Contains("MsiGetComponentPathW(productCode, component, path, ref plen) != 3"),
                  "las carpetas salen del paquete guardado de Windows Installer y de dónde quedó instalado cada ejecutable");
        }

        static void TestVersion2070()
        {
            Check(VersionUtil.Compare(AppInfo.Version, "2.0.70") >= 0, "Actualizador 2.0.70 o posterior: " + AppInfo.Version);
        }
    }
}
