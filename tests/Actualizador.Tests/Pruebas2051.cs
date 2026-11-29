// Pruebas de la 2.0.51. Diagnóstico del usuario (28/11/2026, 21:58, Pc1, con la 2.0.50): Logi Options+ se actualizaba encima con su
// instalador oficial, que terminó en 2,4 s con código 0 sin cambiar la versión; 13 s después, el segundo intento devolvió 32.
using System;
using System.Collections.Generic;
using System.IO;
using Actualizador.Core;
using Actualizador.Updates;

namespace Actualizador.Tests
{
    public static partial class Program
    {
        static ProcessEntry Proc2051(int pid, string name, string path, DateTime? created)
        {
            var p = new ProcessEntry();
            p.Pid = pid; p.Name = name; p.Path = path; p.Created = created;
            return p;
        }

        static void TestProcesosDeInstalacion2051()
        {
            var oldProcs = BackgroundInstall.ProcessesForTests;
            var oldWin = BackgroundInstall.WindowsDirForTests;
            try
            {
                BackgroundInstall.WindowsDirForTests = @"C:\Windows";
                var inicio = new DateTime(2026, 11, 28, 21, 57, 44, DateTimeKind.Utc);
                var antes = inicio.AddHours(-3);
                var despues = inicio.AddSeconds(1);
                var lista = new List<ProcessEntry>
                {
                    Proc2051(10, "logioptionsplus_agent.exe", @"C:\Program Files\LogiOptionsPlus\logioptionsplus_agent.exe", antes),
                    Proc2051(11, "logioptionsplus_agent.exe", @"C:\Program Files\LogiOptionsPlus\logioptionsplus_agent.exe", despues),
                    Proc2051(12, "TrustedInstaller.exe", @"C:\Windows\servicing\TrustedInstaller.exe", despues),
                    Proc2051(13, "msiexec.exe", @"C:\Windows\System32\msiexec.exe", despues),
                    Proc2051(14, "setup.exe", @"C:\Program Files\Otro\setup.exe", antes),
                };
                BackgroundInstall.ProcessesForTests = delegate { return lista; };
                string instalador = @"C:\Windows\Temp\act-x\logioptionsplus_installer.exe";
                Eq(0, BackgroundInstall.StillInstalling(instalador, inicio).Count,
                   "el agente del programa (aunque arranque de nuevo), procesos de Windows y un setup que ya estaba antes: no son la instalación");
                lista.Add(Proc2051(20, "logioptionsplus_installer.exe", @"C:\ProgramData\LogiOptionsPlus\logioptionsplus_installer.exe", despues));
                lista.Add(Proc2051(21, "logioptionsplus_updater.exe", @"C:\Program Files\LogiOptionsPlus\logioptionsplus_updater.exe", despues));
                var siguen = BackgroundInstall.StillInstalling(instalador, inicio);
                Check(siguen.Contains("logioptionsplus_installer.exe") && siguen.Contains("logioptionsplus_updater.exe") && siguen.Count == 2,
                      "la copia del instalador en otra carpeta y el actualizador que arrancó después: siguen instalando (" + string.Join(", ", siguen.ToArray()) + ")");
                // Antes de lanzar otro: sólo cuenta uno con el mismo nombre (no los que arrancaron «después»).
                lista.RemoveAt(lista.Count - 1);
                Eq(1, BackgroundInstall.StillInstalling(instalador, DateTime.MaxValue).Count, "antes de empezar: sólo el mismo instalador");
            }
            finally { BackgroundInstall.ProcessesForTests = oldProcs; BackgroundInstall.WindowsDirForTests = oldWin; }
        }

        static void TestEsperaInstalacionEnSegundoPlano2051()
        {
            var oldProcs = BackgroundInstall.ProcessesForTests;
            var oldPoll = BackgroundInstall.PollMsForTests;
            var oldClock = BackgroundInstall.ClockForTests;
            var oldWin = BackgroundInstall.WindowsDirForTests;
            try
            {
                BackgroundInstall.WindowsDirForTests = @"C:\Windows";
                BackgroundInstall.PollMsForTests = 3000;
                long reloj = 0;
                BackgroundInstall.ClockForTests = delegate { return reloj; };
                var inicio = new DateTime(2026, 11, 28, 21, 57, 44, DateTimeKind.Utc);
                var c = FilaWinget("Logi Options+", "Logitech.OptionsPlus", "2.9.1013853", "3.0.1024647");
                string instalador = @"C:\Windows\Temp\act-x\logioptionsplus_installer.exe";

                // 1) La instalación sigue en segundo plano 40 s y recién ahí cambia el registro: se espera y se ve la 3.0.
                int vueltas = 0;
                BackgroundInstall.ProcessesForTests = delegate
                {
                    reloj += 3000; vueltas++;
                    var l = new List<ProcessEntry>();
                    if (reloj < 40000) l.Add(Proc2051(20, "logioptionsplus_installer.exe", @"C:\ProgramData\Logi\logioptionsplus_installer.exe", inicio.AddSeconds(1)));
                    return l;
                };
                string v = BackgroundInstall.WaitForVersion(null, c, delegate(UpdateCandidate x) { }, instalador, inicio, "3.0.1024647",
                                                            delegate { return reloj >= 45000 ? "3.0.1024647" : "2.9.1013853"; });
                Eq("3.0.1024647", v, "se esperó a que terminara la instalación en segundo plano");
                Check(vueltas > 5, "se consultó varias veces (" + vueltas + ")");

                // 2) Ya está en la versión nueva: no se espera nada.
                reloj = 0; vueltas = 0;
                v = BackgroundInstall.WaitForVersion(null, c, delegate(UpdateCandidate x) { }, instalador, inicio, "3.0.1024647", delegate { return "3.0.1024647"; });
                Eq(0, vueltas, "ya instalada: sin espera");

                // 3) No queda nada instalando y la versión no cambia: se corta al minuto (no 15 minutos).
                reloj = 0;
                BackgroundInstall.ProcessesForTests = delegate { reloj += 3000; return new List<ProcessEntry>(); };
                v = BackgroundInstall.WaitForVersion(null, c, delegate(UpdateCandidate x) { }, instalador, inicio, "3.0.1024647", delegate { return "2.9.1013853"; });
                Eq("2.9.1013853", v, "sin cambios: queda la vieja (y la fila queda con error)");
                Check(reloj <= BackgroundInstall.GraceMs + 10000, "sin procesos de instalación se espera sólo el margen (" + reloj + " ms)");

                // 4) Un instalador que nunca termina: tope de 15 minutos.
                reloj = 0;
                BackgroundInstall.ProcessesForTests = delegate
                {
                    reloj += 3000;
                    return new List<ProcessEntry> { Proc2051(20, "logioptionsplus_installer.exe", @"C:\ProgramData\Logi\logioptionsplus_installer.exe", inicio.AddSeconds(1)) };
                };
                BackgroundInstall.WaitForVersion(null, c, delegate(UpdateCandidate x) { }, instalador, inicio, "3.0.1024647", delegate { return "2.9.1013853"; });
                Check(reloj > BackgroundInstall.MaxWaitMs && reloj < BackgroundInstall.MaxWaitMs + 10000, "tope de espera (" + reloj + " ms)");

                // 5) Antes de lanzar el instalador: si sigue el de una pasada anterior, se espera (el segundo intento daba 32).
                reloj = 0;
                BackgroundInstall.ProcessesForTests = delegate
                {
                    reloj += 3000;
                    var l = new List<ProcessEntry>();
                    if (reloj < 20000) l.Add(Proc2051(20, "logioptionsplus_installer.exe", @"C:\ProgramData\Logi\logioptionsplus_installer.exe", inicio));
                    return l;
                };
                Check(BackgroundInstall.WaitForPrevious(null, c, delegate(UpdateCandidate x) { }, instalador) && reloj >= 20000, "se esperó al instalador anterior");
            }
            finally
            {
                BackgroundInstall.ProcessesForTests = oldProcs; BackgroundInstall.PollMsForTests = oldPoll;
                BackgroundInstall.ClockForTests = oldClock; BackgroundInstall.WindowsDirForTests = oldWin;
            }
        }

        static void TestRegistroDelInstaladorDeLogi2051()
        {
            string dir = Path.Combine(Path.GetTempPath(), "act2051-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(dir);
                string logDir;
                string extra = BackgroundInstall.LogArgs(Path.Combine(dir, "logioptionsplus_installer.exe"), dir, out logDir);
                Check(extra.StartsWith(" /log ") && logDir != null && Directory.Exists(logDir) && logDir.StartsWith(dir),
                      "Logi Options+: se le pide su registro (/log, documentado por Logitech) dentro de la carpeta privada: " + extra);
                Eq("", BackgroundInstall.LogArgs(Path.Combine(dir, "setup.exe"), dir, out logDir), "otros instaladores: nada");
                Check(logDir == null, "sin carpeta para otros");
                string raiz = Raiz();
                if (raiz == null) { Check(false, "no se encontró la raíz del repositorio"); return; }
                string wd = Leer(raiz, "src/Actualizador.Engine/Updates/WingetDirect.cs");
                Check(wd.Split(new[] { "BackgroundInstall.WaitForVersion(" }, StringSplitOptions.None).Length == 3 &&
                      wd.Split(new[] { "BackgroundInstall.WaitForPrevious(" }, StringSplitOptions.None).Length == 3,
                      "la instalación encima y la reinstalación esperan la instalación en segundo plano y a una anterior");
                Check(wd.Contains("if (!msiexec)") && wd.Contains("if (!msiexec && r.Started"), "con msiexec no (su servicio queda corriendo; ya espera MsiBusy)");
            }
            finally { try { Directory.Delete(dir, true); } catch { } }
        }

        static void TestVersion2051()
        {
            Check(VersionUtil.Compare(AppInfo.Version, "2.0.51") >= 0, "Actualizador 2.0.51 o posterior: " + AppInfo.Version);
        }
    }
}
