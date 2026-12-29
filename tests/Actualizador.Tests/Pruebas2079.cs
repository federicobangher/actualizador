// Pruebas de la 2.0.79 (usuario, 29/12/2026: con una captura, «queda así: dice que hay 1 pero no muestra nada»; y con un video de
// Opciones: «en algunas computadoras no corre bien todas las opciones y cuando está el tema oscuro no se suele leer bien»).
using System;
using System.Collections.Generic;
using System.IO;
using Actualizador.Core;
using Actualizador.Updates;

namespace Actualizador.Tests
{
    public static partial class Program
    {
        static void TestQuedaSinFilaDeLaStore2079()
        {
            // La fila «Todas las apps de Microsoft Store» figura siempre (le pide a la Store que busque): no es algo por actualizar.
            var store = new UpdateCandidate
            {
                Kind = UpdateKind.Store, Name = StoreProvider.AllAppsName, Identifier = StoreProvider.AllAppsId, ProviderName = StoreProvider.ProviderId,
                Installable = true, Recommended = true, Status = UpdateStatus.Pendiente, InstalledVersion = "38 apps"
            };
            var programa = Fila2028(UpdateKind.Programa, "AnyDesk", "9.6.4");
            programa.InstalledVersion = "9.0.1";
            var queda = AutoUpdate.Remaining(new List<UpdateCandidate> { store, programa });
            Check(queda.Count == 1 && queda[0].Name == "AnyDesk", "lo pendiente no cuenta «Todas las apps de Microsoft Store»: " + queda.Count);
            Check(AutoUpdate.Remaining(new List<UpdateCandidate> { store }).Count == 0, "sólo con esa fila: no queda nada (antes «Queda 1 por actualizar»)");
            Check(AutoUpdate.IsStoreAllApps(null, "Todas las apps de Microsoft Store (la Store busca e instala)") && !AutoUpdate.IsStoreAllApps(null, "Microsoft Photos"),
                  "se la reconoce también por el nombre");

            // Lo que anotó la 2.0.78 con esa fila: al leerlo, no cuenta.
            string viejo = "{\"buscado\": \"" + DateTime.UtcNow.ToString("o") + "\", \"instaladas\": 1, \"pendientes\": [" +
                           "{\"nombre\": \"Todas las apps de Microsoft Store (la Store busca e instala)\", \"tipo\": \"Store\", \"instalada\": \"38 apps\", \"disponible\": \"Lo que publique la Store\"}]}";
            var leido = AutoUpdate.ParseResult(viejo);
            Check(leido != null && leido.Installed == 1 && leido.Pending.Count == 0, "el archivo de la 2.0.78 no deja «Queda 1»");
            string titulo, sub;
            AutoUpdate.WindowSummary(leido, out titulo, out sub);
            Check(titulo == "Todo está al día ✓", "la ventana dice que está todo al día: " + titulo);
        }

        static void TestLoQueQuedoSeVe2079()
        {
            var cuando = DateTime.UtcNow.AddHours(-2);
            var dia = new AutoUpdate.DayResult { SearchedUtc = cuando, Installed = 2 };
            dia.Pending.Add(new PendingItem { Name = "AnyDesk", Kind = UpdateKind.Programa, Installed = "9.0.1", Available = "9.6.4" });
            dia.Pending.Add(new PendingItem { Name = "Notepad++ (64-bit x64)", Kind = UpdateKind.Programa, Installed = "8.6.9", Available = "8.7.1" });
            dia.Pending.Add(new PendingItem { Name = "Intel(R) Wireless", Kind = UpdateKind.Controlador, Installed = "", Available = "23.60.0.10" });

            // Lo que ya se actualizó (historial) o ya tiene la versión nueva (registro de Windows) no se muestra.
            var historial = new List<HistoryEntry> { Historia2028("Programas", "AnyDesk", "9.6.4", UpdateStatus.Instalada, DateTime.Now.AddMinutes(-30), "Instalada") };
            var programas = new List<InstalledProgram> { new InstalledProgram { Name = "Notepad++ (64-bit x64)", Version = "8.7.1" } };
            var sigue = AutoUpdate.StillPendingToday(dia, programas, historial);
            Check(sigue != null && sigue.Pending.Count == 1 && sigue.Pending[0].Name == "Intel(R) Wireless" && sigue.Installed == 2 && sigue.SearchedUtc == cuando,
                  "sólo lo que sigue pendiente: " + (sigue == null ? "null" : sigue.Pending.Count.ToString()));
            Check(dia.Pending.Count == 3, "no toca el resultado leído");
            Check(AutoUpdate.StillPendingToday(null, programas, historial) == null, "si hoy no se buscó, nada");

            string lineas = AutoUpdate.PendingLines(dia.Pending, 14);
            Check(lineas == "•  AnyDesk:  9.0.1 → 9.6.4\r\n•  Notepad++ (64-bit x64):  8.6.9 → 8.7.1\r\n•  Intel(R) Wireless:  versión 23.60.0.10",
                  "una línea por cada uno, con las versiones: " + lineas);
            string cortas = AutoUpdate.PendingLines(dia.Pending, 2);
            Check(cortas.EndsWith("\r\n… y 1 más") && cortas.Split('\n').Length == 3, "con muchas, «… y N más»: " + cortas);
            Eq("", AutoUpdate.PendingLines(new List<PendingItem>(), 14), "sin nada, sin lista");

            string titulo, sub;
            AutoUpdate.WindowSummary(dia, out titulo, out sub);
            Check(titulo == "Quedan 3 por actualizar" && sub.Contains("La lista está abajo.") && sub.Contains("tocá «Buscar actualizaciones»"), "el encabezado: " + sub);

            string raiz = Raiz();
            if (raiz == null) return;
            string ventana = Leer(raiz, "src/Actualizador.App/MainForm.Updates.cs");
            string armado = Leer(raiz, "src/Actualizador.App/MainForm.Layout.cs");
            Check(ventana.Contains("AutoUpdate.StillPendingToday(r, Actualizador.Inventory.InventoryLoader.ReadProgramsNow(OsInfo.Detect().NativeArchitecture), UpdateHistory.Load())") &&
                  ventana.Contains("System.Threading.ThreadPool.QueueUserWorkItem"), "la ventana filtra lo de hoy y lo relee en segundo plano");
            Check(ventana.Contains("lblEmptyList.Text = left ? AutoUpdate.PendingLines(dayEmpty.Pending, 14) : \"\";") && armado.Contains("emptyState.Controls.Add(lblEmptyList);"),
                  "la lista de lo que quedó se ve en el centro de la ventana");
        }

        static void TestOpcionesSeDesplazanYSeLeen2079()
        {
            string raiz = Raiz();
            if (raiz == null) return;
            string opciones = Leer(raiz, "src/Actualizador.App/OptionsForm.cs");
            string confirmar = Leer(raiz, "src/Actualizador.App/InstallConfirmForm.cs");
            string panel = Leer(raiz, "src/Actualizador.App/ScrollPanel.cs");
            string tema = Leer(raiz, "src/Actualizador.App/Theme.cs");
            Check(opciones.Contains("var outer = new ScrollPanel();") && confirmar.Contains("var layout = new ScrollPanel();"),
                  "Opciones y la confirmación usan el panel que se redibuja al desplazarse");
            Check(panel.Contains("RDW_INVALIDATE | RDW_ERASE | RDW_ALLCHILDREN | RDW_UPDATENOW") && panel.Contains("if (m.Msg == WM_VSCROLL || m.Msg == WM_HSCROLL) RepaintAll();") &&
                  panel.Contains("protected override void OnMouseWheel(MouseEventArgs e)"), "al correr la barra o la rueda se redibuja todo lo visible");
            Check(opciones.Contains("readonly ComboBox theme = new WheelSafeCombo();") && opciones.Contains("readonly ComboBox frequency = new WheelSafeCombo();") &&
                  opciones.Contains("readonly ComboBox weekday = new WheelSafeCombo();") && opciones.Contains("sealed class TwoDigits : WheelSafeNumber") &&
                  opciones.Contains("readonly NumericUpDown autoMinutes = new WheelSafeNumber();"), "la rueda del mouse no cambia el tema, la frecuencia ni la hora sin querer");
            Check(panel.Contains("if (m.Msg == WM_MOUSEWHEEL && !DroppedDown)") && panel.Contains("var panel = ContainsFocus ? null : ScrollPanel.Of(this);"),
                  "con la lista abierta o escribiendo en el campo, la rueda sí cambia el valor");
            Check(tema.Contains("OwnerDrawCombo(cb);") && tema.Contains("cb.DrawMode = DrawMode.OwnerDrawFixed;") &&
                  tema.Contains("Color back = !on ? Disabled : hot ? Selection : Input;") && tema.Contains("Color fore = !on ? DisabledText : hot ? SelectionText : Text;"),
                  "las listas desplegables con los colores del tema: sin el azul de Windows y legibles deshabilitadas");
            Check(tema.Contains("PaintSpinButtons((NumericUpDown)c);") && tema.Contains("if (sc != null && sc.AutoScroll) DarkScroll(c);"),
                  "flechitas de los campos numéricos y barra de desplazamiento del panel, oscuras en el tema oscuro");
        }

        static void TestVersion2079()
        {
            Check(VersionUtil.Compare(AppInfo.Version, "2.0.79") >= 0, "Actualizador 2.0.79 o posterior: " + AppInfo.Version);
        }
    }
}
