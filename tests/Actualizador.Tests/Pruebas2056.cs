// Pruebas de la 2.0.56. Grabación del usuario (06/12/2026 19:32, Windows 11 Pro 26H2, Actualizador 2.0.55).
using System;
using System.Collections.Generic;
using Actualizador.Core;
using Actualizador.Updates;

namespace Actualizador.Tests
{
    public static partial class Program
    {
        static UpdateCandidate Fila2056(UpdateKind k, string name, string inst, string avail, UpdateStatus s, string provider)
        {
            return new UpdateCandidate { Kind = k, Name = name, InstalledVersion = inst, AvailableVersion = avail, Status = s, ProviderName = provider ?? "" };
        }

        static void TestAmdPciLoEligioWindows2056()
        {
            // Lo que se vio: «AMD PCI» 1.0.0.74 → 2.0.0.29 en «Disponibles (opcional)», sin poder marcarse, con «no se vuelve a ofrecer».
            var ahora = new DateTime(2026, 12, 6, 19, 29, 0);
            var hist = new List<HistoryEntry>
            {
                new HistoryEntry
                {
                    When = new DateTime(2026, 11, 21, 15, 20, 0), Kind = UpdateCandidate.KindText(UpdateKind.Controlador), Name = "AMD PCI",
                    From = "1.0.0.74 (2019-09-10)", Offered = "2.0.0.29", StatusCode = UpdateStatus.Fallida.ToString(), Computer = "PC1",
                    Result = "Windows no lo aplicó: el dispositivo sigue con la 1.0.0.74 porque Windows considera mejor el que ya tiene",
                },
            };
            var pci = Fila2056(UpdateKind.Controlador, "AMD PCI", "1.0.0.74 (2019-09-10)", "1.0.0.74 (2019-09-10)", UpdateStatus.AlDia, "catalogo");
            pci.Detail = "El 06/12/2026 se instaló la 2.0.0.29 del Catálogo de Microsoft Update y Windows se quedó con la 1.0.0.74.";
            pci.KeptByWindows = "se quedó con el instalado el 06/12/2026";
            Eq(0, RepeatGuard.KeepFailedPending(new List<UpdateCandidate> { pci }, hist, ahora, "PC1"), "lo que Windows eligió no vuelve a «Disponibles»");
            Eq(UpdateStatus.AlDia, pci.Status, "queda en «Al día»");
            Check(!pci.Detail.Contains("Sigue en «Disponibles»"), "sin el texto contradictorio: " + pci.Detail);
            Eq("Al día (lo eligió Windows)", UpdateGroups.StatusText(pci), "el estado dice que lo eligió Windows, no que está en la última");

            // Una falla de verdad (sin decisión de Windows) sigue en «Disponibles», como pidió el usuario el 28/11.
            var otro = Fila2056(UpdateKind.Controlador, "AMD PCI", "1.0.0.74 (2019-09-10)", "1.0.0.74 (2019-09-10)", UpdateStatus.AlDia, "catalogo");
            Eq(1, RepeatGuard.KeepFailedPending(new List<UpdateCandidate> { otro }, hist, ahora, "PC1"), "una falla sin decisión de Windows sigue pendiente");
            Eq(UpdateStatus.Disponible, otro.Status, "en «Disponibles»");
            Eq("Al día", UpdateGroups.StatusText(Fila2056(UpdateKind.Programa, "x", "1", "1", UpdateStatus.AlDia, "")), "lo demás, «Al día» como siempre");
        }

        static void TestPistaChipsetAmd2056()
        {
            var pci = new DriverInfo { DeviceName = "AMD PCI", DeviceClass = "System", Provider = "Advanced Micro Devices, Inc.", Version = "1.0.0.74" };
            Check(CatalogDriverProvider.IsAmdChipsetDevice(pci), "AMD PCI (clase System) es del chipset de AMD");
            Check(CatalogDriverProvider.ChipsetHint(pci).Contains("AMD Chipset Software"), "y dice que se actualiza con AMD Chipset Software");
            var smbus = new DriverInfo { DeviceName = "AMD SMBus", DeviceClass = "System", Provider = "AMD", Version = "5.12.0.38" };
            Check(CatalogDriverProvider.IsAmdChipsetDevice(smbus), "AMD SMBus también");
            var video = new DriverInfo { DeviceName = "AMD Radeon RX 580", DeviceClass = "Display", Provider = "Advanced Micro Devices, Inc.", Version = "31.0.21921.1000" };
            Check(!CatalogDriverProvider.IsAmdChipsetDevice(video) && CatalogDriverProvider.ChipsetHint(video) == "", "el video de AMD no (tiene su propio camino)");
            var intel = new DriverInfo { DeviceName = "Intel SMBus", DeviceClass = "System", Provider = "Intel", Version = "10.1.1.45" };
            Check(!CatalogDriverProvider.IsAmdChipsetDevice(intel), "ni el chipset de Intel");
            var amdOtraPalabra = new DriverInfo { DeviceName = "Xamdy", DeviceClass = "System", Provider = "Samdco", Version = "1.0" };
            Check(!CatalogDriverProvider.IsAmdChipsetDevice(amdOtraPalabra), "«amd» dentro de otra palabra no cuenta");
        }

        static void TestVersionDesconocidaNoEsAlDia2056()
        {
            // «Compresor WinRAR»: instalada «Desconocida», disponible «Unknown», y figuraba «Al día».
            var w = new WingetRow { Name = "Compresor WinRAR", Id = "RARLab.WinRAR", Version = "Unknown", Available = "", Source = "winget" };
            var c = WingetProvider.FromListRow(w, new UpdateCandidate { Kind = UpdateKind.Programa, Name = w.Name, InstalledVersion = "Desconocida", ProviderName = WingetProvider.ProviderId });
            Eq(UpdateStatus.NoVerificable, c.Status, "sin versión instalada no se da por al día");
            Check(string.IsNullOrEmpty(c.AvailableVersion), "y no se copia «Unknown» como versión publicada: «" + c.AvailableVersion + "»");
            Check(c.Detail.Contains("no registra qué versión tiene instalada"), "dice por qué: " + c.Detail);

            // Con versión, como siempre.
            var ok = WingetProvider.FromListRow(new WingetRow { Name = "7-Zip", Id = "7zip.7zip", Version = "26.06", Available = "", Source = "winget" },
                                                new UpdateCandidate { Kind = UpdateKind.Programa, Name = "7-Zip", InstalledVersion = "26.06" });
            Eq(UpdateStatus.AlDia, ok.Status, "con versión conocida y nada más nuevo: al día");
            Eq("26.06", ok.AvailableVersion, "la publicada es la instalada");
        }

        static void TestFilasRepetidas2056()
        {
            // «Copilot» 158.0.4370.61 dos veces: «Al día» (winget) y «No verificable» (otra entrada del registro).
            var alDia = Fila2056(UpdateKind.Programa, "Copilot", "158.0.4370.61", "158.0.4370.61", UpdateStatus.AlDia, WingetProvider.ProviderId);
            var repetida = Fila2056(UpdateKind.Programa, "Copilot", "158.0.4370.61", "", UpdateStatus.NoVerificable, WingetProvider.ProviderId);
            var vieja = Fila2056(UpdateKind.Programa, "Copilot", "150.0.1.2", "", UpdateStatus.NoVerificable, WingetProvider.ProviderId);
            var otra = Fila2056(UpdateKind.Programa, "Counter-Strike 1.6", "2.3.5", "", UpdateStatus.NoVerificable, WingetProvider.ProviderId);
            var lista = new List<UpdateCandidate> { alDia, repetida, vieja, otra };
            Eq(1, ListCleanup.DropVerifiedDuplicates(lista), "se quita la repetida");
            Check(lista.Contains(alDia) && !lista.Contains(repetida), "queda la comparada");
            Check(lista.Contains(vieja), "otra versión es otra instalación: queda");
            Check(lista.Contains(otra), "lo demás no se toca");

            // Una que no se pudo leer de la página oficial (sin verificar con motivo) no se toca.
            var conMotivo = Fila2056(UpdateKind.Programa, "AIMP", "5.40.2714", "", UpdateStatus.NoVerificable, WingetProvider.ProviderId);
            conMotivo.OfficialSourceError = "aimp.ru no respondió";
            var l2 = new List<UpdateCandidate> { Fila2056(UpdateKind.Programa, "AIMP", "5.40.2714", "5.40.2714", UpdateStatus.AlDia, "vendor"), conMotivo };
            Eq(0, ListCleanup.DropVerifiedDuplicates(l2), "la que dice por qué no se pudo comparar se queda");
        }

        static void TestAppDeLaStoreComoPrograma2056()
        {
            var store = Fila2056(UpdateKind.Store, "Microsoft Photos", "2026.11010.9.0", "", UpdateStatus.AlDia, StoreProvider.ProviderId);
            var programa = Fila2056(UpdateKind.Programa, "Photos", "2026.11010.9.0", "", UpdateStatus.NoVerificable, WingetProvider.ProviderId);
            var otraVersion = Fila2056(UpdateKind.Programa, "Photos", "1.0", "", UpdateStatus.NoVerificable, WingetProvider.ProviderId);
            var juego = Fila2056(UpdateKind.Programa, "Unreal Tournament", "Desconocida", "", UpdateStatus.NoVerificable, WingetProvider.ProviderId);
            var lista = new List<UpdateCandidate> { store, programa, otraVersion, juego };
            Eq(1, ListCleanup.DropStoreAppsListedAsPrograms(lista), "Photos es la app Fotos de la Store: queda sólo su fila de la Store");
            Check(!lista.Contains(programa) && lista.Contains(store), "la de la Store queda");
            Check(lista.Contains(otraVersion) && lista.Contains(juego), "con otra versión, o sin versión, no se toca");
        }

        static void TestComponenteConSuPrograma2056()
        {
            var ff = Fila2056(UpdateKind.Programa, "Mozilla Firefox (x64 es-AR)", "161.0.1", "161.0.1", UpdateStatus.AlDia, "navegadores");
            var mms = Fila2056(UpdateKind.Programa, "Mozilla Maintenance Service", "161.0.1", "", UpdateStatus.NoVerificable, WingetProvider.ProviderId);
            Eq(1, ListCleanup.FollowParents(new List<UpdateCandidate> { ff, mms }), "Mozilla Maintenance Service va con Firefox");
            Eq(UpdateStatus.AlDia, mms.Status, "Firefox al día: el servicio también");
            Check(mms.Detail.Contains("Firefox") && mms.Detail.Contains("se actualizan solos"), "y dice por qué: " + mms.Detail);

            var ff2 = Fila2056(UpdateKind.Programa, "Mozilla Firefox (x64 es-AR)", "160.0", "161.0.1", UpdateStatus.Disponible, "navegadores");
            var mms2 = Fila2056(UpdateKind.Programa, "Mozilla Maintenance Service", "160.0", "", UpdateStatus.NoVerificable, WingetProvider.ProviderId);
            ListCleanup.FollowParents(new List<UpdateCandidate> { ff2, mms2 });
            Eq(UpdateStatus.NoVerificable, mms2.Status, "Firefox con actualización: el servicio no se da por al día");
            Check(mms2.Detail.Contains("al actualizarlo se actualiza también"), "y dice cómo: " + mms2.Detail);

            var solo = Fila2056(UpdateKind.Programa, "Mozilla Maintenance Service", "120.0", "", UpdateStatus.NoVerificable, WingetProvider.ProviderId);
            ListCleanup.FollowParents(new List<UpdateCandidate> { solo });
            Check(solo.Status == UpdateStatus.NoVerificable && solo.Detail.Contains("quedó de más"), "sin Firefox ni Thunderbird: quedó de más — " + solo.Detail);
        }

        static void TestVersion2056()
        {
            Check(VersionUtil.Compare(AppInfo.Version, "2.0.56") >= 0, "Actualizador 2.0.56 o posterior: " + AppInfo.Version);
        }
    }
}
