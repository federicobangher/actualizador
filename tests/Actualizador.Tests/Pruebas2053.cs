// Pruebas de la 2.0.53. Pedido del usuario (03/12/2026): «una opción de limpieza del registro de todos los programas y drivers que actualice,
// así queda limpio el registro y con la versión última de cada programa y driver».
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Actualizador.Core;
using Actualizador.Core.Security;
using Actualizador.Updates;

namespace Actualizador.Tests
{
    public static partial class Program
    {
        // Un «disco» simulado: lo que existe; todo en C: es un disco fijo; E: es un pendrive que no está.
        static CleanupProbe Disco2053(params string[] existe)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string e in existe) set.Add(e.TrimEnd('\\'));
            var probe = new CleanupProbe();
            probe.FileExists = delegate(string p) { return set.Contains(p.TrimEnd('\\')); };
            probe.DirectoryExists = delegate(string p) { return set.Contains(p.TrimEnd('\\')); };
            probe.FixedDriveReady = delegate(string p) { return p.StartsWith(@"C:\", StringComparison.OrdinalIgnoreCase); };
            probe.MsiState = delegate(string code) { return code.Contains("AAAA") ? 5 : code.Contains("DEAD") ? -1 : (int?)null; };
            probe.CanCheck = delegate(string p) { return p.IndexOf("WindowsApps", StringComparison.OrdinalIgnoreCase) < 0 && !p.StartsWith(@"C:\Users\otra\", StringComparison.OrdinalIgnoreCase); };
            return probe;
        }

        static InstalledProgram Prog2053(string key, string name, string version, string publisher, string location, string uninstall)
        {
            return Registro(Uninst + key, name, version, publisher, location, uninstall, null, null, false);
        }

        static void TestNombreSinVersion2053()
        {
            Eq("aimp", RegistryCleanup.FamilyName("AIMP v5.40.2714"), "AIMP v5.40.2714");
            Eq("aimp", RegistryCleanup.FamilyName("AIMP 5.40.2731"), "AIMP 5.40.2731");
            Eq(RegistryCleanup.FamilyName("Kingston SSD Manager version 1.1.2.6"), RegistryCleanup.FamilyName("Kingston SSD Manager x64 1.5.6.5"), "Kingston: «version» y «x64» no cuentan");
            Eq("7-zip", RegistryCleanup.FamilyName("7-Zip 24.08 (x64)"), "7-Zip con arquitectura entre paréntesis");
            Eq("microsoft visual c++ 2015-2022 redistributable", RegistryCleanup.FamilyName("Microsoft Visual C++ 2015-2022 Redistributable (x64) - 14.38.33130"),
               "los años quedan; la versión y la arquitectura no");
            Check(RegistryCleanup.FamilyName("Java 8 Update 401") != RegistryCleanup.FamilyName("Java 8 Update 391"), "los números sueltos son parte del nombre");
            Eq("winrar", RegistryCleanup.FamilyName("WinRAR 7.01 (64-bit)"), "WinRAR (64-bit)");
            Eq("", RegistryCleanup.FamilyName("1.2.3"), "sólo versión: sin nombre");
            Eq("x64", RegistryCleanup.ArchTag("WinRAR 7.01 (64-bit)"), "«64-bit» es x64");
            Eq("x86", RegistryCleanup.ArchTag("Microsoft Visual C++ 2015-2022 Redistributable (x86) - 14.38.33130"), "«(x86)»");
            Eq("", RegistryCleanup.ArchTag("Kingston SSD Manager version 1.1.2.6"), "sin arquitectura en el nombre");
            Eq("", RegistryCleanup.ArchTag("Herramienta x86 y x64"), "las dos en el nombre: no dice una sola");
            Eq(RegistryCleanup.PublisherKey("Advanced Micro Devices, Inc."), RegistryCleanup.PublisherKey("Advanced Micro Devices Inc"), "editor sin puntuación ni «Inc.»");
        }

        static void TestClavesQueSePuedenTocar2053()
        {
            Check(RegistryCleanup.IsUninstallKey(Uninst + "AIMP"), "HKLM …\\Uninstall\\AIMP");
            Check(RegistryCleanup.IsUninstallKey(@"HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{1234}"), "HKCU");
            Check(RegistryCleanup.IsUninstallKey(@"HKU\S-1-5-21-1-2-3-1001\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Teams"), "HKU de una cuenta");
            Check(!RegistryCleanup.IsUninstallKey(@"HKU\.DEFAULT\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\X"), "HKU sin SID de usuario: no");
            Check(!RegistryCleanup.IsUninstallKey(@"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"), "la clave Uninstall entera: nunca");
            Check(!RegistryCleanup.IsUninstallKey(Uninst + @"AIMP\sub"), "una subclave más adentro: no");
            Check(!RegistryCleanup.IsUninstallKey(Uninst + ".."), "«..»: no");
            Check(!RegistryCleanup.IsUninstallKey(@"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Run\AIMP"), "otra parte del registro: no");
            Check(!RegistryCleanup.IsUninstallKey(@"HKCR\Installer\Products\X"), "otra colmena: no");
            Check(RegistryCleanup.IsOemInf("oem12.inf") && !RegistryCleanup.IsOemInf("machine.inf") && !RegistryCleanup.IsOemInf(@"oem1.inf /force") && !RegistryCleanup.IsOemInf("..\\oem1.inf"),
                  "controladores: sólo oemNN.inf");
            Eq(@"C:\Program Files\AIMP\AIMP.exe", RegistryCleanup.IconFile("\"C:\\Program Files\\AIMP\\AIMP.exe\",0"), "DisplayIcon sin el índice");
        }

        static void TestQueHayDetras2053()
        {
            var disco = Disco2053(@"C:\Program Files\AIMP\Uninstall.exe", @"C:\Program Files\AIMP");
            string w;
            var viva = Prog2053("AIMP", "AIMP", "5.40.2731", "AIMP DevTeam", @"C:\Program Files\AIMP\", "\"C:\\Program Files\\AIMP\\Uninstall.exe\" /SILENT");
            Eq(RegistryCleanup.EntryState.Viva, RegistryCleanup.StateOf(viva, disco, out w), "su desinstalador existe: viva");
            var huerfana = Prog2053("AIMP 5.40", "AIMP", "5.40.2714", "AIMP DevTeam", @"C:\Program Files (x86)\AIMP\", "\"C:\\Program Files (x86)\\AIMP\\Uninstall.exe\"");
            Eq(RegistryCleanup.EntryState.Huerfana, RegistryCleanup.StateOf(huerfana, disco, out w), "ni desinstalador ni carpeta: huérfana");
            Check(w.Contains("Uninstall.exe"), "el motivo dice qué falta: " + w);
            var carpetaSola = Prog2053("X", "X", "1.0", "", @"C:\Program Files\AIMP\", "\"C:\\Otro\\unins000.exe\"");
            Eq(RegistryCleanup.EntryState.Viva, RegistryCleanup.StateOf(carpetaSola, disco, out w), "falta el desinstalador pero la carpeta está: no se toca");
            var pendrive = Prog2053("Y", "Y", "1.0", "", @"E:\Portables\Y\", "\"E:\\Portables\\Y\\uninst.exe\"");
            Eq(RegistryCleanup.EntryState.Desconocida, RegistryCleanup.StateOf(pendrive, disco, out w), "en una unidad que no está: no se sabe");
            var nada = Prog2053("Z", "Z", "1.0", "", "", "");
            Eq(RegistryCleanup.EntryState.Desconocida, RegistryCleanup.StateOf(nada, disco, out w), "sin rutas: no se sabe");
            var sinPermiso = Prog2053("W", "W", "1.0", "", @"C:\Program Files\WindowsApps\W_1.0_x64__abc\", "\"C:\\Program Files\\WindowsApps\\W_1.0_x64__abc\\uninst.exe\"");
            Eq(RegistryCleanup.EntryState.Desconocida, RegistryCleanup.StateOf(sinPermiso, disco, out w), "sin permiso para mirar (WindowsApps): no se sabe, aunque «no exista»");
            var otraCuenta = Prog2053("O", "O", "1.0", "", "", "\"C:\\Users\\otra\\AppData\\Local\\O\\uninst.exe\"");
            Eq(RegistryCleanup.EntryState.Desconocida, RegistryCleanup.StateOf(otraCuenta, disco, out w), "el perfil de otra cuenta sin permiso: no se sabe");
            var rundll = Prog2053("R", "R", "1.0", "", "", "C:\\Windows\\System32\\rundll32.exe C:\\Program Files\\R\\x.dll,Uninstall");
            Eq(RegistryCleanup.EntryState.Desconocida, RegistryCleanup.StateOf(rundll, disco, out w), "rundll32 no es el desinstalador del programa");

            var msiViva = Registro(Uninst + "{AAAA0000-0000-0000-0000-000000000001}", "Office", "16.0", "Microsoft", "", "MsiExec.exe /X{AAAA0000-0000-0000-0000-000000000001}", null, null, true);
            Eq(RegistryCleanup.EntryState.Viva, RegistryCleanup.StateOf(msiViva, disco, out w), "MSI registrado en Windows Installer: viva");
            var msiMuerta = Registro(Uninst + "{DEAD0000-0000-0000-0000-000000000001}", "Office", "15.0", "Microsoft", "", "MsiExec.exe /X{DEAD0000-0000-0000-0000-000000000001}", null, null, true);
            Eq(RegistryCleanup.EntryState.Huerfana, RegistryCleanup.StateOf(msiMuerta, disco, out w), "MSI que Windows Installer no conoce: huérfana");
            var msiNoSe = Registro(Uninst + "{BBBB0000-0000-0000-0000-000000000001}", "Office", "15.0", "Microsoft", "", "MsiExec.exe /X{BBBB0000-0000-0000-0000-000000000001}", null, null, true);
            Eq(RegistryCleanup.EntryState.Desconocida, RegistryCleanup.StateOf(msiNoSe, disco, out w), "sin poder consultar Windows Installer: no se sabe");
            var msiOtraCuenta = Registro(@"HKU\S-1-5-21-1-2-3-1001\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{DEAD0000-0000-0000-0000-000000000002}", "Teams", "1.0", "Microsoft", "",
                                         "MsiExec.exe /X{DEAD0000-0000-0000-0000-000000000002}", null, null, true);
            Eq(RegistryCleanup.EntryState.Desconocida, RegistryCleanup.StateOf(msiOtraCuenta, disco, out w), "MSI de otra cuenta: Windows Installer no responde por ella");
        }

        static void TestProgramasQueSobran2053()
        {
            var disco = Disco2053(@"C:\Program Files\AIMP\Uninstall.exe", @"C:\Program Files\AIMP", @"C:\Program Files\Foo\unins000.exe", @"C:\Program Files\Foo",
                                  @"C:\Program Files\Kingston\SSDManager\uninst.exe", @"C:\Program Files (x86)\Kingston\SSD Manager\uninst.exe",
                                  @"C:\Python311\uninstall.exe", @"C:\Python312\uninstall.exe", @"C:\Program Files\Common\uninst.exe");
            var aimpNueva = Prog2053("AIMP", "AIMP", "5.40.2731", "AIMP DevTeam", @"C:\Program Files\AIMP\", "\"C:\\Program Files\\AIMP\\Uninstall.exe\"");
            var aimpVieja = Prog2053("AIMP v5.40", "AIMP v5.40.2714", "5.40.2714", "AIMP DevTeam", @"C:\Program Files (x86)\AIMP\", "\"C:\\Program Files (x86)\\AIMP\\Uninstall.exe\"");
            var fooNueva = Prog2053("Foo 2.0_is1", "Foo 2.0", "2.0", "Foo Inc.", @"C:\Program Files\Foo\", "\"C:\\Program Files\\Foo\\unins000.exe\"");
            var fooVieja = Prog2053("Foo 1.0_is1", "Foo 1.0", "1.0", "Foo", @"C:\Program Files\Foo\", "\"C:\\Program Files\\Foo\\unins000.exe\"");
            var kNueva = Prog2053("KSM64", "Kingston SSD Manager x64 1.5.6.5", "1.5.6.5", "Kingston", @"C:\Program Files\Kingston\SSDManager\", "\"C:\\Program Files\\Kingston\\SSDManager\\uninst.exe\"");
            var kVieja = Prog2053("KSM", "Kingston SSD Manager version 1.1.2.6", "1.1.2.6", "Kingston", @"C:\Program Files (x86)\Kingston\SSD Manager\", "\"C:\\Program Files (x86)\\Kingston\\SSD Manager\\uninst.exe\"");
            var py11 = Prog2053("Py311", "Python 3.11.5 (64-bit)", "3.11.5150.0", "Python Software Foundation", @"C:\Python311\", "\"C:\\Python311\\uninstall.exe\"");
            var py12 = Prog2053("Py312", "Python 3.12.1 (64-bit)", "3.12.1150.0", "Python Software Foundation", @"C:\Python312\", "\"C:\\Python312\\uninstall.exe\"");
            var vc64 = Registro(Uninst + "{AAAA0000-0000-0000-0000-000000000064}", "Microsoft Visual C++ 2015-2022 Redistributable (x64) - 14.40.33810", "14.40.33810.0", "Microsoft Corporation", "",
                                "MsiExec.exe /X{AAAA0000-0000-0000-0000-000000000064}", null, null, true);
            var vc86 = Registro(Uninst + "{AAAA0000-0000-0000-0000-000000000086}", "Microsoft Visual C++ 2015-2022 Redistributable (x86) - 14.38.33130", "14.38.33130.0", "Microsoft Corporation", "",
                                "MsiExec.exe /X{AAAA0000-0000-0000-0000-000000000086}", null, null, true);
            // Las dos huérfanas (programa borrado a mano): ninguna es «la que quedó».
            var barNueva = Prog2053("Bar2", "Bar 2.0", "2.0", "Bar", @"C:\Program Files\Bar2\", "\"C:\\Program Files\\Bar2\\uninst.exe\"");
            var barVieja = Prog2053("Bar1", "Bar 1.0", "1.0", "Bar", @"C:\Program Files\Bar1\", "\"C:\\Program Files\\Bar1\\uninst.exe\"");
            // Otro editor con el mismo nombre: no es el mismo programa.
            var otroEditor = Prog2053("AIMP-otro", "AIMP 4.0", "4.0", "Otra Empresa", @"C:\Program Files\AIMP4\", "\"C:\\Program Files\\AIMP4\\uninst.exe\"");
            // Una entrada huérfana MÁS NUEVA que la viva: no se toca (puede ser una actualización a medias).
            var aimpFutura = Prog2053("AIMP 6", "AIMP 6.00.3098", "6.00.3098", "AIMP DevTeam", @"C:\Program Files\AIMP6\", "\"C:\\Program Files\\AIMP6\\Uninstall.exe\"");
            // Repetida de la misma versión, sin nada detrás (otra copia en HKCU).
            var aimpRepetida = Registro(@"HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\AIMP", "AIMP", "5.40.2731", "AIMP DevTeam", @"C:\Users\u\AppData\Local\AIMP\",
                                        "\"C:\\Users\\u\\AppData\\Local\\AIMP\\Uninstall.exe\"", null, null, false);
            // Encontrado por su acceso directo: no tiene clave que borrar.
            var portable = Prog2053("x", "AIMP 5.30", "5.30", "AIMP DevTeam", "", ""); portable.Unregistered = true;
            // Un desinstalador compartido que recibe el producto como argumento: no es «el mismo desinstalador».
            var suiteNueva = Prog2053("SuiteA2", "Suite 2.0", "2.0", "Suite", "", "\"C:\\Program Files\\Common\\uninst.exe\" /product=A2");
            var suiteVieja = Prog2053("SuiteA1", "Suite 1.0", "1.0", "Suite", "", "\"C:\\Program Files\\Common\\uninst.exe\" /product=A1");

            var items = RegistryCleanup.FindPrograms(new List<InstalledProgram> { aimpNueva, aimpVieja, fooNueva, fooVieja, kNueva, kVieja, py11, py12, vc64, vc86, barNueva, barVieja,
                                                                                  otroEditor, aimpFutura, aimpRepetida, portable, suiteNueva, suiteVieja }, disco);
            Func<InstalledProgram, CleanupItem> de = delegate(InstalledProgram p) { return items.Find(delegate(CleanupItem i) { return ReferenceEquals(i.Program, p); }); };
            var a = de(aimpVieja);
            Check(a != null && a.CanDelete && a.Selected && a.KeepVersion == "5.40.2731" && a.Reason.Contains("sin nada detrás"), "AIMP 5.40.2714 huérfana: se borra (queda la 5.40.2731)");
            var f = de(fooVieja);
            Check(f != null && f.CanDelete && f.Reason.Contains("mismo desinstalador"), "Foo 1.0 con el desinstalador de la 2.0: se borra (el editor «Foo Inc.» y «Foo» es el mismo)");
            var k = de(kVieja);
            Check(k != null && !k.CanDelete && !k.Selected && k.Reason.StartsWith("No se toca"), "Kingston 1.1.2.6 sigue instalada: sólo se avisa");
            var p11 = de(py11);
            Check(p11 != null && !p11.CanDelete, "Python 3.11 junto a la 3.12: sólo se avisa, no se borra");
            Check(de(vc86) == null && de(vc64) == null, "Visual C++ x86 y x64 registrados en Windows Installer: nada");
            Check(de(barVieja) == null && de(barNueva) == null, "si ninguna está viva, no se toca nada");
            Check(de(otroEditor) == null, "otro editor: otro programa");
            Check(de(aimpFutura) == null, "una huérfana más nueva que la instalada no se toca");
            var r = de(aimpRepetida);
            Check(r != null && r.CanDelete && r.Reason.StartsWith("Entrada repetida de la misma versión"), "repetida de la misma versión sin nada detrás: se borra");
            Check(de(portable) == null, "lo encontrado por un acceso directo no tiene clave");
            var s1 = de(suiteVieja);
            Check(s1 != null && !s1.CanDelete, "desinstalador compartido con otro argumento: sólo se avisa");
            Check(RegistryCleanup.SharesUninstaller(fooVieja, fooNueva) && !RegistryCleanup.SharesUninstaller(suiteVieja, suiteNueva), "mismo desinstalador: misma línea o misma carpeta");
            Check(de(aimpNueva) == null && de(fooNueva) == null && de(kNueva) == null && de(py12) == null, "la versión última nunca está en la lista");
        }

        static List<DriverPackage> Paquetes2053()
        {
            Func<string, string, string, string, string, DriverPackage> pk = delegate(string pub, string orig, string prov, string cls, string ver)
            {
                var d = new DriverPackage(); d.Published = pub; d.Original = orig; d.Provider = prov; d.ClassName = cls; d.Version = ver; return d;
            };
            var l = new List<DriverPackage>
            {
                pk("oem10.inf", "u0383047.inf", "Advanced Micro Devices, Inc.", "Display", "31.0.21912.14"),   // AMD vieja
                pk("oem22.inf", "u0391234.inf", "Advanced Micro Devices, Inc.", "Display", "32.0.12033.1030"), // AMD nueva (en uso)
                pk("oem11.inf", "rt640x64.inf", "Realtek", "Net", "10.68.815.2023"),
                pk("oem23.inf", "rt640x64.inf", "Realtek", "Net", "10.72.1003.2025"),                        // en uso
                pk("oem12.inf", "rt640x64.inf", "Realtek", "Net", "10.70.0.0"),                              // vieja pero en uso (otro adaptador)
                pk("oem13.inf", "iastorvd.inf", "Intel Corporation", "SCSIAdapter", "18.0.0.0"),
                pk("oem24.inf", "iastorvd.inf", "Intel Corporation", "SCSIAdapter", "19.5.0.0"),
                pk("oem14.inf", "prnhp001.inf", "HP", "Printer", "1.0.0.0"),
                pk("oem25.inf", "prnhp001.inf", "HP", "Printer", "2.0.0.0"),
                pk("oem15.inf", "bth.inf", "Intel Corporation", "Bluetooth", "23.0.0.1"),
                pk("oem26.inf", "bth.inf", "Intel Corporation", "Bluetooth", "23.0.0.1"),                     // la misma versión, publicada después
                pk("oem16.inf", "solo.inf", "Logitech", "HIDClass", "1.0.0.0"),                               // único: nada
                pk("oem17.inf", "u0383047.inf", "Intel Corporation", "Display", "31.0.101.4502"),             // pantalla de otro proveedor
            };
            l[5].BootCritical = true;
            return l;
        }

        static void TestControladoresQueSobran2053()
        {
            var items = RegistryCleanup.FindDrivers(Paquetes2053(), new List<string> { "oem22.inf", @"C:\Windows\INF\oem23.inf", "oem12.inf", "oem17.inf" });
            Func<string, CleanupItem> de = delegate(string inf) { return items.Find(delegate(CleanupItem i) { return i.Package.Published == inf; }); };
            var amd = de("oem10.inf");
            Check(amd != null && amd.CanDelete && amd.KeepVersion == "32.0.12033.1030", "AMD: la versión anterior (otro .inf) se agrupa por proveedor y se borra");
            Check(amd != null && amd.Reason.Contains("Revertir al controlador anterior"), "avisa que ya no se puede revertir a esa versión");
            Check(de("oem11.inf") != null && de("oem11.inf").CanDelete, "Realtek vieja sin uso: se borra");
            Check(de("oem12.inf") != null && !de("oem12.inf").CanDelete && de("oem12.inf").Reason.Contains("dispositivo"), "vieja pero en uso: no se toca");
            Check(de("oem13.inf") != null && !de("oem13.inf").CanDelete && de("oem13.inf").Reason.Contains("arrancar"), "necesaria para arrancar: no se toca");
            Check(de("oem14.inf") != null && !de("oem14.inf").CanDelete && de("oem14.inf").Reason.Contains("impresora"), "impresoras: no se tocan");
            Check(de("oem15.inf") != null && de("oem15.inf").CanDelete && de("oem15.inf").Reason.StartsWith("Copia repetida"), "copia repetida de la misma versión: se borra la publicada antes");
            Check(de("oem26.inf") == null && de("oem22.inf") == null && de("oem23.inf") == null && de("oem24.inf") == null, "la última de cada controlador nunca está en la lista");
            Check(de("oem16.inf") == null && de("oem17.inf") == null, "sin otra versión: nada");
            var inbox = new DriverPackage { Published = "oem30.inf", Original = "rt640x64.inf", Provider = "Realtek", ClassName = "Net", Version = "1.0", Inbox = true };
            var l = Paquetes2053(); l.Add(inbox);
            Check(RegistryCleanup.FindDrivers(l, null).Find(delegate(CleanupItem i) { return i.Package == inbox; }) == null, "los que vienen con Windows no se tocan");
        }

        static void TestListaDeControladores2053()
        {
            string json = "[{\"P\":\"oem10.inf\",\"O\":\"C:\\\\Windows\\\\System32\\\\DriverStore\\\\FileRepository\\\\u0383047.inf_amd64_1\\\\u0383047.inf\",\"R\":\"Advanced Micro Devices, Inc.\"," +
                          "\"C\":\"Display\",\"V\":\"31.0.21912.14\",\"D\":\"2026-05-02\",\"B\":false,\"I\":false}," +
                          "{\"P\":\"oem3.inf\",\"O\":\"C:\\\\Windows\\\\System32\\\\DriverStore\\\\FileRepository\\\\x.inf_amd64_2\\\\x.inf\",\"R\":\"Intel\",\"C\":\"System\",\"V\":\"1.2.3.4\",\"D\":\"\",\"B\":true,\"I\":false}]";
            var l = RegistryCleanup.ParseDriverJson("ADVERTENCIA: algo\r\n" + json);
            Check(l.Count == 2 && l[0].Published == "oem10.inf" && l[0].Original == "u0383047.inf" && l[0].ClassName == "Display" && l[0].Version == "31.0.21912.14" &&
                  l[0].Date == new DateTime(2026, 5, 2) && !l[0].BootCritical, "Get-WindowsDriver: el primer paquete");
            Check(l[1].BootCritical && !l[1].Date.HasValue, "Get-WindowsDriver: necesario para arrancar, sin fecha");
            Check(RegistryCleanup.ParseDriverJson("{\"P\":\"oem1.inf\",\"O\":\"a.inf\",\"R\":\"X\",\"C\":\"Net\",\"V\":\"1.0\",\"D\":\"\",\"B\":false,\"I\":false}").Count == 1, "un solo paquete (objeto, no lista)");

            string en = "Microsoft PnP Utility\r\n\r\nPublished Name:     oem10.inf\r\nOriginal Name:      u0383047.inf\r\nProvider Name:      Advanced Micro Devices, Inc.\r\n" +
                        "Class Name:         Display adapters\r\nClass GUID:         {4d36e968-e325-11ce-bfc1-08002be10318}\r\nDriver Version:     05/02/2026 31.0.21912.14\r\n" +
                        "Signer Name:        Microsoft Windows Hardware Compatibility Publisher\r\n\r\nPublished Name:     oem2.inf\r\nOriginal Name:      rt640x64.inf\r\n" +
                        "Provider Name:      Realtek\r\nClass Name:         Network adapters\r\nClass Version:      4.0\r\nClass GUID:         {4d36e972-e325-11ce-bfc1-08002be10318}\r\n" +
                        "Driver Version:     10/03/2025 10.72.1003.2025\r\nSigner Name:        Microsoft Windows Hardware Compatibility Publisher\r\n";
            var p = RegistryCleanup.ParsePnputil(en);
            Check(p.Count == 2 && p[0].Published == "oem10.inf" && p[0].Original == "u0383047.inf" && p[0].Version == "31.0.21912.14" && p[1].Version == "10.72.1003.2025" &&
                  p[1].Provider == "Realtek" && p[0].ClassName == "Display" && p[1].ClassName == "Network adapters", "pnputil en inglés (también con «Class Version»)");
            string es = "Utilidad PnP de Microsoft\r\n\r\nNombre publicado:          oem10.inf\r\nNombre original:           u0383047.inf\r\nNombre del proveedor:      Advanced Micro Devices, Inc.\r\n" +
                        "Nombre de clase:           Adaptadores de pantalla\r\nGUID de clase:             {4d36e968-e325-11ce-bfc1-08002be10318}\r\n" +
                        "Versión del controlador:   02/05/2026 31.0.21912.14\r\nNombre del firmante:       Microsoft Windows Hardware Compatibility Publisher\r\n";
            var q = RegistryCleanup.ParsePnputil(es);
            Check(q.Count == 1 && q[0].Published == "oem10.inf" && q[0].Version == "31.0.21912.14" && q[0].ClassName == "Display", "pnputil en castellano (la clase por su GUID)");
        }

        static void TestSoloLoActualizado2053()
        {
            var disco = Disco2053(@"C:\Program Files\AIMP\Uninstall.exe", @"C:\Program Files\Foo\unins000.exe");
            var programas = new List<InstalledProgram>
            {
                Prog2053("AIMP", "AIMP", "5.40.2731", "AIMP DevTeam", "", "\"C:\\Program Files\\AIMP\\Uninstall.exe\""),
                Prog2053("AIMP v5", "AIMP v5.40.2714", "5.40.2714", "AIMP DevTeam", "", "\"C:\\Program Files (x86)\\AIMP\\Uninstall.exe\""),
                Prog2053("Foo 2", "Foo 2.0", "2.0", "Foo", "", "\"C:\\Program Files\\Foo\\unins000.exe\""),
                Prog2053("Foo 1", "Foo 1.0", "1.0", "Foo", "", "\"C:\\Program Files\\Foo\\unins000.exe\""),
            };
            var todo = RegistryCleanup.FindPrograms(programas, disco);
            todo.AddRange(RegistryCleanup.FindDrivers(Paquetes2053(), new List<string> { "oem22.inf", "oem23.inf", "oem12.inf" }));
            var aimp = FilaWinget("AIMP", "AIMP.AIMP", "5.40.2714", "5.40.2731"); aimp.Status = UpdateStatus.Instalada;
            var fallo = FilaWinget("Foo", "Foo.Foo", "1.0", "2.0"); fallo.Status = UpdateStatus.Fallida;
            var mios = RegistryCleanup.ForUpdated(todo, new List<UpdateCandidate> { aimp, fallo }, new HashSet<string> { "oem22.inf" }, Paquetes2053());
            Check(mios.Exists(delegate(CleanupItem i) { return i.Name == "AIMP v5.40.2714"; }), "AIMP se actualizó: su entrada vieja entra");
            Check(!mios.Exists(delegate(CleanupItem i) { return i.Name.StartsWith("Foo"); }), "Foo falló: no se toca");
            Check(mios.Exists(delegate(CleanupItem i) { return i.Package != null && i.Package.Published == "oem10.inf"; }), "entró el controlador de AMD: su paquete viejo entra");
            Check(!mios.Exists(delegate(CleanupItem i) { return i.Package != null && i.Package.Published == "oem11.inf"; }), "Realtek no se actualizó en esta tanda: no entra");
        }

        static void TestBorrarConRespaldo2053()
        {
            string dir = NuevaCarpeta("limpieza");
            var eventos = new List<string>();
            var hechos = new List<string>();
            try
            {
                AuditTrail.DirectoryForTests = Path.Combine(dir, "auditoria");
                AuditTrail.KeyForTests = Encoding.ASCII.GetBytes("clave-de-prueba-de-32-bytes-1234");
                AuditTrail.ResetShared();
                EventLogWriter.WriteForTests = delegate(int id, EventLogWriter.Level level, string message) { eventos.Add(id + ":" + message); };
                Policy.FileForTests = Path.Combine(dir, "no-existe.json");
                Policy.RegistryForTests = delegate(string name) { return null; };
                Policy.Reset();
                RegistryCleanup.BackupRootForTests = Path.Combine(dir, "respaldos");
                RegistryCleanup.StillThereForTests = delegate(CleanupItem i) { return i.Name != "Cambió"; };
                RegistryCleanup.ExportForTests = delegate(CleanupItem i, string file)
                {
                    hechos.Add("respaldo:" + i.Name);
                    if (i.Name == "Sin respaldo") return false;
                    File.WriteAllText(file, "Windows Registry Editor Version 5.00\r\n\r\n[" + i.Where + "]\r\n", Encoding.Unicode);
                    return true;
                };
                RegistryCleanup.DeleteKeyForTests = delegate(CleanupItem i) { hechos.Add("borrar:" + i.Name); return true; };
                RegistryCleanup.PnputilForTests = delegate(string args)
                {
                    hechos.Add("pnputil " + args);
                    var r = new ProcResult(); r.Started = true;
                    if (args.Contains("oem12.inf")) { r.ExitCode = 1; r.Out = "Failed to delete driver package: One or more devices are presently installed using the specified INF."; }
                    else r.ExitCode = 0;
                    return r;
                };
                var ctx = ContextoSimulado(true);
                Func<string, CleanupItem> prog = delegate(string name)
                {
                    var p = Prog2053(name, name, "1.0", "X", "", "");
                    return new CleanupItem { Kind = CleanupKind.Programa, Name = name, OldVersion = "1.0", KeepVersion = "2.0", Where = p.RegistryKey, CanDelete = true, Selected = true,
                                             Program = p, Keep = p, Rule = "huerfana" };
                };
                Func<string, CleanupItem> drv = delegate(string inf)
                {
                    return new CleanupItem { Kind = CleanupKind.Controlador, Name = "Realtek — red", OldVersion = "10.68", KeepVersion = "10.72", Where = inf, CanDelete = true, Selected = true,
                                             Package = new DriverPackage { Published = inf, Original = "rt640x64.inf", Provider = "Realtek", ClassName = "Net", Version = "10.68" } };
                };
                var ok = prog("AIMP v5.40.2714");
                var sinRespaldo = prog("Sin respaldo");
                var cambio = prog("Cambió");
                var noMarcada = prog("No marcada"); noMarcada.Selected = false;
                var soloAviso = prog("Instalada"); soloAviso.CanDelete = false;
                var d1 = drv("oem11.inf");
                var d2 = drv("oem12.inf");
                var lista = new List<CleanupItem> { ok, sinRespaldo, cambio, noMarcada, soloAviso, d1, d2 };
                var avisos = new List<string>();
                var res = RegistryCleanup.Clean(ctx, lista, false, delegate(CleanupItem i) { avisos.Add(i.Name); });

                Check(ok.Done && File.Exists(ok.BackupFile) && hechos.IndexOf("respaldo:AIMP v5.40.2714") >= 0 &&
                      hechos.IndexOf("respaldo:AIMP v5.40.2714") < hechos.IndexOf("borrar:AIMP v5.40.2714"), "primero el respaldo .reg, después se borra");
                Check(!sinRespaldo.Done && sinRespaldo.Failed && !hechos.Contains("borrar:Sin respaldo") && sinRespaldo.Result.Contains("respaldo"), "sin respaldo no se borra");
                Check(!cambio.Done && !cambio.Failed && !hechos.Contains("respaldo:Cambió") && cambio.Result.StartsWith("No se tocó"), "si cambió desde el análisis, no se toca");
                Check(!hechos.Contains("respaldo:No marcada") && !hechos.Contains("respaldo:Instalada"), "lo no marcado y lo que sólo se avisa no se tocan");
                Check(hechos.Contains("pnputil /delete-driver oem11.inf") && d1.Done, "controlador: pnputil /delete-driver, sin /force");
                foreach (string h in hechos) Check(!h.Contains("/force") && !h.Contains("-f "), "nunca forzado: " + h);
                Check(d2.Failed && !d2.Done && d2.Result.Contains("One or more devices"), "si Windows se niega (lo usa un dispositivo), queda y se dice por qué");
                Check(res.Deleted == 2 && res.Failed == 2 && res.Skipped == 1, "cuentas: " + res.Text());
                Check(res.BackupFolder.StartsWith(Path.Combine(dir, "respaldos")) && File.Exists(Path.Combine(res.BackupFolder, "LEEME.txt")), "carpeta del respaldo con su LEEME");
                Check(File.ReadAllText(Path.Combine(res.BackupFolder, "LEEME.txt")).Contains("AIMP v5.40.2714"), "el LEEME nombra lo borrado");
                Check(avisos.Count == 5, "avisa cada elemento que intentó");
                Check(eventos.Exists(delegate(string e) { return e.StartsWith(EventLogWriter.Ids.RegistryCleaned + ":"); }), "el resumen va al Visor de eventos");
                Check(AuditTrail.Open().Verify().Ok && AuditTrail.Open().Verify().Entries == 6, "cada elemento y el resumen quedan en el registro de cambios");

                // La política de la empresa lo prohíbe: no se toca nada.
                File.WriteAllText(Policy.FileForTests, "{ \"permitirLimpiarRegistro\": false }", Encoding.UTF8);
                Policy.Reset();
                Check(!Policy.Current.AllowRegistryCleanup && Policy.Current.Describe().Contains("sin limpieza del registro") && !Policy.Current.IsEmpty, "política: permitirLimpiarRegistro");
                hechos.Clear();
                var otra = prog("Otra");
                var r2 = RegistryCleanup.Clean(ctx, new List<CleanupItem> { otra }, false, null);
                Check(hechos.Count == 0 && otra.Failed && otra.Result.Contains("política") && r2.Failed == 1, "con la política en contra, no se toca nada");
                Check(RegistryCleanup.AfterInstall(ctx, new List<UpdateCandidate>(), new HashSet<string>()) == null, "ni al terminar de instalar");
                File.Delete(Policy.FileForTests);
                Policy.RegistryForTests = delegate(string name) { return name == "PermitirLimpiarRegistro" ? (object)0 : null; };
                Policy.Reset();
                Check(!Policy.Current.AllowRegistryCleanup, "política por GPO: PermitirLimpiarRegistro = 0");
            }
            finally
            {
                RegistryCleanup.BackupRootForTests = null;
                RegistryCleanup.StillThereForTests = null;
                RegistryCleanup.ExportForTests = null;
                RegistryCleanup.DeleteKeyForTests = null;
                RegistryCleanup.PnputilForTests = null;
                AuditTrail.DirectoryForTests = null;
                AuditTrail.KeyForTests = null;
                AuditTrail.ResetShared();
                EventLogWriter.WriteForTests = null;
                Policy.FileForTests = null;
                Policy.RegistryForTests = null;
                Policy.Reset();
                try { Directory.Delete(dir, true); } catch { }
            }
        }

        /// <summary>Al terminar de instalar: sólo lo de esta tanda (programas actualizados bien y controladores que entraron).</summary>
        static void TestLimpiezaAlTerminar2053()
        {
            string dir = NuevaCarpeta("limpieza-fin");
            var borrados = new List<string>();
            var oldProbe = RegistryCleanup.Probe;
            try
            {
                AuditTrail.DirectoryForTests = Path.Combine(dir, "auditoria");
                AuditTrail.KeyForTests = Encoding.ASCII.GetBytes("clave-de-prueba-de-32-bytes-1234");
                AuditTrail.ResetShared();
                EventLogWriter.WriteForTests = delegate(int id, EventLogWriter.Level level, string message) { };
                Policy.FileForTests = Path.Combine(dir, "no-existe.json");
                Policy.RegistryForTests = delegate(string name) { return null; };
                Policy.Reset();
                RegistryCleanup.BackupRootForTests = Path.Combine(dir, "respaldos");
                RegistryCleanup.Probe = Disco2053(@"C:\Program Files\AIMP\Uninstall.exe", @"C:\Program Files\VLC\uninstall.exe");
                RegistryCleanup.ProgramsForTests = delegate
                {
                    return new List<InstalledProgram>
                    {
                        Prog2053("AIMP", "AIMP", "5.40.2731", "AIMP DevTeam", "", "\"C:\\Program Files\\AIMP\\Uninstall.exe\""),
                        Prog2053("AIMP v5", "AIMP v5.40.2714", "5.40.2714", "AIMP DevTeam", "", "\"C:\\Program Files (x86)\\AIMP\\Uninstall.exe\""),
                        Prog2053("VLC", "VLC media player", "3.0.21", "VideoLAN", "", "\"C:\\Program Files\\VLC\\uninstall.exe\""),
                        Prog2053("VLC 3.0.20", "VLC media player 3.0.20", "3.0.20", "VideoLAN", "", "\"C:\\Program Files (x86)\\VLC\\uninstall.exe\""),
                    };
                };
                var antes = new List<string> { "oem10.inf", "oem11.inf", "oem12.inf", "oem23.inf" };
                var despues = new List<string>(antes) { "oem22.inf" };
                RegistryCleanup.PublishedInfsForTests = delegate { return despues; };
                RegistryCleanup.DriverPackagesForTests = Paquetes2053;
                RegistryCleanup.InUseForTests = delegate { return new List<string> { "oem22.inf", "oem23.inf", "oem12.inf" }; };
                RegistryCleanup.StillThereForTests = delegate(CleanupItem i) { return true; };
                RegistryCleanup.ExportForTests = delegate(CleanupItem i, string file) { File.WriteAllText(file, "x"); return true; };
                RegistryCleanup.DeleteKeyForTests = delegate(CleanupItem i) { borrados.Add(i.Name); return true; };
                RegistryCleanup.PnputilForTests = delegate(string args) { borrados.Add(args); var r = new ProcResult(); r.Started = true; r.ExitCode = 0; return r; };

                var aimp = FilaWinget("AIMP", "AIMP.AIMP", "5.40.2714", "5.40.2731"); aimp.Status = UpdateStatus.Instalada;
                var ctx = ContextoSimulado(true);
                var res = RegistryCleanup.AfterInstall(ctx, new List<UpdateCandidate> { aimp }, new HashSet<string>(antes, StringComparer.OrdinalIgnoreCase));
                Check(res != null && res.Deleted == 2, "AIMP y el controlador de AMD: " + (res == null ? "null" : res.Text()));
                Check(borrados.Contains("AIMP v5.40.2714") && borrados.Contains("/delete-driver oem10.inf"), "borra la entrada vieja de AIMP y el paquete viejo de AMD");
                Check(!borrados.Contains("VLC media player 3.0.20") && !borrados.Contains("/delete-driver oem11.inf"), "lo que no se actualizó en esta tanda queda (para Más › Limpiar el registro)");

                borrados.Clear();
                var nada = FilaWinget("AIMP", "AIMP.AIMP", "5.40.2714", "5.40.2731"); nada.Status = UpdateStatus.Fallida;
                RegistryCleanup.PublishedInfsForTests = delegate { return antes; };
                Check(RegistryCleanup.AfterInstall(ctx, new List<UpdateCandidate> { nada }, new HashSet<string>(antes)) == null && borrados.Count == 0, "si nada se actualizó, no se revisa nada");

                // Todo el equipo (Más › Limpiar el registro): también VLC y Realtek.
                RegistryCleanup.PublishedInfsForTests = delegate { return despues; };
                var scan = RegistryCleanup.Analyze(ctx, true, true);
                Check(scan.Items.Exists(delegate(CleanupItem i) { return i.Name == "VLC media player 3.0.20" && i.CanDelete; }) &&
                      scan.Items.Exists(delegate(CleanupItem i) { return i.Package != null && i.Package.Published == "oem11.inf" && i.CanDelete; }), "Más › Limpiar el registro: todo el equipo");
                Check(scan.Items.Count > 0 && scan.Items[0].CanDelete && !scan.Items[scan.Items.Count - 1].CanDelete, "primero lo que se puede borrar, al final lo que sólo se avisa");
                var sinAdmin = ContextoSimulado(false);
                RegistryCleanup.DriverPackagesForTests = null;
                var scan2 = RegistryCleanup.Analyze(sinAdmin, false, true);
                Check(scan2.Items.Count == 0 && scan2.Notes.Count == 1 && scan2.Notes[0].Contains("administrador"), "sin administrador, los controladores no se revisan");
            }
            finally
            {
                RegistryCleanup.Probe = oldProbe;
                RegistryCleanup.ProgramsForTests = null;
                RegistryCleanup.PublishedInfsForTests = null;
                RegistryCleanup.DriverPackagesForTests = null;
                RegistryCleanup.InUseForTests = null;
                RegistryCleanup.BackupRootForTests = null;
                RegistryCleanup.StillThereForTests = null;
                RegistryCleanup.ExportForTests = null;
                RegistryCleanup.DeleteKeyForTests = null;
                RegistryCleanup.PnputilForTests = null;
                AuditTrail.DirectoryForTests = null;
                AuditTrail.KeyForTests = null;
                AuditTrail.ResetShared();
                EventLogWriter.WriteForTests = null;
                Policy.FileForTests = null;
                Policy.RegistryForTests = null;
                Policy.Reset();
                try { Directory.Delete(dir, true); } catch { }
            }
        }

        static void TestLimpiezaEnLaVentanaYLaConsola2053()
        {
            string raiz = Raiz();
            if (raiz == null) { Check(false, "no se encontró la raíz del repositorio"); return; }
            string app = "src/Actualizador.App/";
            string layout = Leer(raiz, app + "MainForm.Layout.cs");
            Check(layout.Contains("\"Limpiar el registro (versiones viejas)…\"") && layout.Contains("StartRegistryCleanup()") && layout.Contains("miHistory, miCleanup,"),
                  "Más › Limpiar el registro (versiones viejas)…");
            string confirm = Leer(raiz, app + "InstallConfirmForm.cs");
            Check(confirm.Contains("chkClean.Text = \"Limpiar el registro al terminar") && confirm.Contains("public bool CleanRegistry"), "casilla en la confirmación");
            string prog = Leer(raiz, app + "Program.cs");
            Check(prog.Contains("public bool CleanRegistry = true;") && prog.Contains("Json.Str(o, \"limpiarRegistro\") != \"false\"") && prog.Contains("d[\"limpiarRegistro\"] = CleanRegistry;"),
                  "marcada de fábrica y se recuerda (opciones.json)");
            string ops = Leer(raiz, app + "MainForm.Operations.cs");
            Check(ops.Contains("RegistryCleanup.PublishedInfs()") && ops.Contains("RegistryCleanup.AfterInstall(ctx, done, infsBefore)"), "la ventana limpia al terminar con lo de la tanda");
            string form = Leer(raiz, app + "CleanupForm.cs");
            Check(form.Contains("row.Cells[0].ReadOnly = !it.CanDelete;") && form.Contains("Theme.Apply(this);"), "en la ventana de limpieza lo que sólo se avisa no se puede marcar");
            foreach (string f in new[] { "CleanupForm.cs", "MainForm.Cleanup.cs" })
            {
                string t = Leer(raiz, app + f).ToLowerInvariant();
                Check(!t.Contains("color.blue") && !t.Contains("color.yellow") && !t.Contains("color.fromargb"), f + ": sin colores propios (los del tema; nunca azul ni amarillo)");
            }

            Actualizador.Cli.Program.Args a;
            string err;
            Check(Actualizador.Cli.Program.Parse(new[] { "limpiar-registro", "--simular" }, out a, out err) && a.Command == Actualizador.Cli.Program.Command.LimpiarRegistro && a.Simulate,
                  "consola: limpiar-registro --simular");
            Check(Actualizador.Cli.Program.Parse(new[] { "actualizar", "--limpiar-registro" }, out a, out err) && a.CleanRegistry, "consola: actualizar --limpiar-registro");
            Check(!Actualizador.Cli.Program.Parse(new[] { "buscar", "--limpiar-registro" }, out a, out err), "--limpiar-registro es de actualizar");
            Check(!Actualizador.Cli.Program.Parse(new[] { "buscar", "--simular" }, out a, out err), "--simular es de limpiar-registro");
            Check(!Actualizador.Cli.Program.Parse(new[] { "limpiar-registro", "--tipos", "programas" }, out a, out err), "limpiar-registro no acepta --tipos");

            string pol = Leer(raiz, "docs/POLITICAS.md");
            Check(pol.Contains("permitirLimpiarRegistro") && pol.Contains("PermitirLimpiarRegistro"), "la política nueva está documentada");
            Check(Leer(raiz, "docs/SEGURIDAD.md").Contains("1104"), "el evento 1104 está documentado");
        }

        static void TestVersion2053()
        {
            Check(VersionUtil.Compare(AppInfo.Version, "2.0.53") >= 0, "Actualizador 2.0.53 o posterior: " + AppInfo.Version);
        }
    }
}
