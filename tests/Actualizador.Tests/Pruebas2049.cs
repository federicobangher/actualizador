// Pruebas de la 2.0.49. Usuario (28/11/2026, 21:01): «cuando algo da falla no tiene que salir de los disponibles; de la única forma que
// tiene que salir es cuando se actualiza, si no tiene que estar siempre».
using System;
using System.Collections.Generic;
using Actualizador.Core;
using Actualizador.Updates;

namespace Actualizador.Tests
{
    public static partial class Program
    {
        static HistoryEntry Hist2049(string name, string from, string offered, UpdateStatus st, DateTime when, string result)
        {
            return new HistoryEntry { When = when, Kind = UpdateCandidate.KindText(UpdateKind.Programa), Name = name, From = from, Offered = offered,
                                      StatusCode = st.ToString(), Result = result ?? "", Computer = "PC1" };
        }

        static UpdateCandidate Fila2049(string name, string id, string inst, string avail, UpdateStatus st, bool installable)
        {
            return new UpdateCandidate { Kind = UpdateKind.Programa, Name = name, Identifier = id, InstalledVersion = inst, AvailableVersion = avail,
                                         Status = st, Installable = installable, Detail = "Coincide con la última versión publicada en winget.", ProviderName = WingetProvider.ProviderId };
        }

        static void TestFallidaSigueDisponible2049()
        {
            var ahora = new DateTime(2026, 11, 28, 21, 0, 0);
            var hist = new List<HistoryEntry>
            {
                Hist2049("GridCraft", "0.18.0", "0.19.1", UpdateStatus.Fallida, ahora.AddMinutes(-60), "Falló la instalación con Windows Installer (MSI). 1603"),
                Hist2049("WindowsAppRuntime.2", "2.6.5.0", "2.7.0", UpdateStatus.Fallida, ahora.AddMinutes(-60), "winget no tiene una actualización aplicable"),
                Hist2049("Logi Options+", "2.9.1013853", "3.0.1024647", UpdateStatus.Fallida, ahora.AddMinutes(-60), "otro tipo de instalador"),
                Hist2049("Java 8 Update 511 (64-bit)", "8.0.5110.33", "8.0.5130.4", UpdateStatus.Fallida, ahora.AddMinutes(-90), "1618"),
                Hist2049("Java 8 Update 511 (64-bit)", "8.0.5110.33", "8.0.5130.4", UpdateStatus.Instalada, ahora.AddMinutes(-60), "Actualizada correctamente"),
                Hist2049("Viejo", "1.0", "2.0", UpdateStatus.Fallida, ahora.AddDays(-40), "hace mucho"),
                Hist2049("Otro equipo", "1.0", "2.0", UpdateStatus.Fallida, ahora.AddMinutes(-10), "en otra PC")
            };
            hist[6].Computer = "PC9";
            // GridCraft: la búsqueda siguiente lo da «Al día» y sigue en la 0.18.0 → vuelve a Disponibles.
            var grid = Fila2049("GridCraft", "ArtCraft.GridCraft", "0.18.0", "0.18.0", UpdateStatus.AlDia, false);
            // WindowsAppRuntime.2: la 2.6.5.0 quedó al lado, pero ya hay una copia 2.7.0.0 → se actualizó.
            var war1 = Fila2049("WindowsAppRuntime.2", "Microsoft.WindowsAppRuntime.2", "2.7.0.0", "2.7.0.0", UpdateStatus.AlDia, false);
            var war2 = Fila2049("WindowsAppRuntime.2", "Microsoft.WindowsAppRuntime.2", "2.6.5.0", "2.7.0.0", UpdateStatus.AlDia, false);
            // Logi: la fuente lo sigue ofreciendo (Disponible): no se toca (ahí ya lo maneja la fila).
            var logi = Fila2049("Logi Options+", "Logitech.OptionsPlus", "2.9.1013853", "3.0.1024647", UpdateStatus.Disponible, true);
            // Java: falló y DESPUÉS se instaló bien → no.
            var java = Fila2049("Java 8 Update 511 (64-bit)", "Oracle.JavaRuntimeEnvironment", "8.0.5110.33", "8.0.5110.33", UpdateStatus.AlDia, false);
            var viejo = Fila2049("Viejo", "X.Viejo", "1.0", "1.0", UpdateStatus.AlDia, false);
            var otro = Fila2049("Otro equipo", "X.Otro", "1.0", "1.0", UpdateStatus.AlDia, false);
            var sinVerificar = Fila2049("GridCraft", "ArtCraft.GridCraft", "0.18.0", "", UpdateStatus.NoVerificable, false);
            var filas = new List<UpdateCandidate> { grid, war1, war2, logi, java, viejo, otro };
            int n = RepeatGuard.KeepFailedPending(filas, hist, ahora, "PC1");
            Eq(1, n, "sólo GridCraft vuelve");
            Eq(UpdateStatus.Disponible, grid.Status, "GridCraft: Disponible");
            Eq("0.19.1", grid.AvailableVersion, "con la versión que se intentó");
            Check(grid.Detail.StartsWith("Falló el ") && grid.Detail.Contains("Sigue en «Disponibles» hasta que se actualice: la instalada todavía es la 0.18.0") && grid.Detail.Contains("1603"),
                  "y el motivo: " + grid.Detail);
            Check(UpdateGroups.Of(grid) != UpdateGroup.AlDia && UpdateGroups.Of(grid) != UpdateGroup.SinVerificar, "en «Disponibles»");
            Check(UpdateGroups.IsPending(grid), "cuenta como pendiente");
            Eq(UpdateStatus.AlDia, war2.Status, "WindowsAppRuntime.2: ya hay una copia en la 2.7 (se actualizó)");
            Eq(UpdateStatus.Disponible, logi.Status, "Logi: sigue como estaba");
            Check(!logi.Detail.StartsWith("Falló el "), "sin texto duplicado");
            Eq(UpdateStatus.AlDia, java.Status, "Java: después se instaló bien");
            Eq(UpdateStatus.AlDia, viejo.Status, "más de 30 días: no");
            Eq(UpdateStatus.AlDia, otro.Status, "falló en otro equipo: no");

            // Sin verificar en la búsqueda siguiente: también vuelve.
            n = RepeatGuard.KeepFailedPending(new List<UpdateCandidate> { sinVerificar }, hist, ahora, "PC1");
            Check(n == 1 && sinVerificar.Status == UpdateStatus.Disponible && sinVerificar.AvailableVersion == "0.19.1", "sin verificar: vuelve con la versión intentada");
            // Ya se actualizó (por su cuenta o a mano): sale.
            var ya = Fila2049("GridCraft", "ArtCraft.GridCraft", "0.19.1", "0.19.1", UpdateStatus.AlDia, false);
            Eq(0, RepeatGuard.KeepFailedPending(new List<UpdateCandidate> { ya }, hist, ahora, "PC1"), "ya en la 0.19.1: sale");
            var masNueva = Fila2049("GridCraft", "ArtCraft.GridCraft", "0.20.0", "0.20.0", UpdateStatus.AlDia, false);
            Eq(0, RepeatGuard.KeepFailedPending(new List<UpdateCandidate> { masNueva }, hist, ahora, "PC1"), "más nueva que la intentada: sale");
            // Desinstalado: no aparece nada.
            Eq(0, RepeatGuard.KeepFailedPending(new List<UpdateCandidate>(), hist, ahora, "PC1"), "desinstalado: nada");
            // Ignorado a propósito: se respeta.
            var ign = Fila2049("GridCraft", "ArtCraft.GridCraft", "0.18.0", "0.18.0", UpdateStatus.AlDia, false);
            ign.IgnoredBy = "usuario";
            Eq(0, RepeatGuard.KeepFailedPending(new List<UpdateCandidate> { ign }, hist, ahora, "PC1"), "ignorado: no");

            string raiz = Raiz();
            if (raiz == null) { Check(false, "no se encontró la raíz del repositorio"); return; }
            Check(Leer(raiz, "src/Actualizador.Engine/Updates/UpdateManager.cs").Contains("RepeatGuard.KeepFailedPending(all, hist, DateTime.Now, Environment.MachineName)"), "se aplica en cada búsqueda");
        }

        static void TestVersion2049()
        {
            Check(VersionUtil.Compare(AppInfo.Version, "2.0.49") >= 0, "Actualizador 2.0.49 o posterior: " + AppInfo.Version);
        }
    }
}
