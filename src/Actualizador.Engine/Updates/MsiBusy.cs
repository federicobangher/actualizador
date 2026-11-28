using System;
using System.Threading;
using Actualizador.Core;

namespace Actualizador.Updates
{
    /// <summary>
    /// 2.0.48: ¿Windows Installer está ocupado con otra instalación? Mientras una instalación MSI está en curso, Windows Installer tiene
    /// abierto el mutex global «_MSIExecute»; otra instalación que empiece en ese momento termina con 1618 («hay otra instalación en
    /// curso»). Pasa, por ejemplo, después del SDK de .NET: su instalador termina y Windows Installer sigue unos segundos más.
    /// </summary>
    public static class MsiBusy
    {
        public const string MutexName = @"Global\_MSIExecute";
        public const int MaxWaitMs = 10 * 60 * 1000;
        /// <summary>Sólo para las pruebas: reemplaza la consulta del mutex.</summary>
        internal static Func<bool> BusyForTests;
        internal static int PollMsForTests = 0;

        public static bool IsBusy()
        {
            if (BusyForTests != null) return BusyForTests();
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) return false;
            try
            {
                Mutex m;
                if (!Mutex.TryOpenExisting(MutexName, out m)) return false;
                m.Dispose();
                return true;
            }
            catch (UnauthorizedAccessException) { return true; }   // existe, pero no se puede abrir: alguien lo tiene
            catch (Exception ex) { Log.Info("Windows Installer: no se pudo saber si está ocupado (" + ex.Message + ")"); return false; }
        }

        /// <summary>
        /// Espera a que Windows Installer quede libre (hasta <paramref name="maxMs"/>). Siempre espera unos segundos: el instalador que
        /// terminó puede estar todavía cerrando. true si quedó libre.
        /// </summary>
        public static bool WaitUntilFree(UpdateContext ctx, int maxMs)
        {
            int poll = PollMsForTests > 0 ? PollMsForTests : 5000;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Sleep(ctx, poll);
            while (sw.ElapsedMilliseconds < maxMs)
            {
                if (ctx != null && ctx.CancelRequested) return false;
                if (!IsBusy()) return true;
                Sleep(ctx, poll);
            }
            return !IsBusy();
        }

        static void Sleep(UpdateContext ctx, int ms)
        {
            for (int waited = 0; waited < ms; waited += 250)
            {
                if (ctx != null && ctx.CancelRequested) return;
                Thread.Sleep(Math.Min(250, ms - waited));
            }
        }
    }
}
