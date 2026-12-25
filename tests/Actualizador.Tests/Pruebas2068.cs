// Pruebas de la 2.0.68 (usuario, 25/12/2026): «7-Zip no hace falta, que diga Microsoft Office todas las versiones y que también lo
// actualice» y «en modo oscuro no se lee bien las opciones; si podés, arreglá y agrandá un poquito más las letras».
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Actualizador.Core;
using Actualizador.Updates;

namespace Actualizador.Tests
{
    public static partial class Program
    {
        static void TestOfficeEnLugarDe7Zip2068()
        {
            var c2r = Fila2066(UpdateKind.Programa, "Microsoft 365 Apps para empresas - es-es", "fabricante:office", VendorProvider.ProviderId, "16.0.18925.20184", "16.0.19029.20136");
            var wingetOffice = Fila2066(UpdateKind.Programa, "Microsoft Office", "Microsoft.Office", WingetProvider.ProviderId, "16.0.1", "16.0.2");
            var msiEs = Fila2066(UpdateKind.WindowsUpdate, "Actualización de seguridad para Microsoft Excel 2013 (KB5002620) Edición de 32 bits", "u1", WindowsUpdateProvider.ProviderId, "", "KB5002620");
            var msiEn = Fila2066(UpdateKind.WindowsUpdate, "Security Update for Microsoft Office 2016 (KB5002700) 64-Bit Edition", "u2", WindowsUpdateProvider.ProviderId, "", "KB5002700");
            var deMicrosoftUpdate = Fila2066(UpdateKind.WindowsUpdate, "Actualización para Microsoft Visio Viewer 2010", "u3", WindowsUpdateProvider.ProviderId, "", ""); deMicrosoftUpdate.Source = "Microsoft Update";
            var activar = WindowsUpdateProvider.MicrosoftUpdateCandidate(null, null); activar.Installable = true; activar.Recommended = true;
            var acumulativa = Fila2066(UpdateKind.WindowsUpdate, "2026-12 Actualización acumulativa para Windows 11 Version 25H2 (KB5072033)", "u4", WindowsUpdateProvider.ProviderId, "", "KB5072033");
            var defender = Fila2066(UpdateKind.WindowsUpdate, "Actualización de inteligencia de seguridad para Microsoft Defender Antivirus - KB2267602", "u5", WindowsUpdateProvider.ProviderId, "", "");
            var chrome = Fila2066(UpdateKind.Programa, "Google Chrome", "navegador:chrome", BrowserProvider.ProviderId, "130.0", "131.0");
            var siete = Fila2066(UpdateKind.Programa, "7-Zip 25.01 (x64)", "7zip.7zip", WingetProvider.ProviderId, "25.01", "26.00");

            foreach (var o in new[] { c2r, wingetOffice, msiEs, msiEn, deMicrosoftUpdate, activar }) Check(AutoUpdate.IsOffice(o), "es Office: " + o.Name);
            foreach (var o in new[] { acumulativa, defender, chrome, siete }) Check(!AutoUpdate.IsOffice(o), "no es Office: " + o.Name);
            Check(!AutoUpdate.IsWindowsUpdate(msiEs) && !AutoUpdate.IsWindowsUpdate(activar) && AutoUpdate.IsWindowsUpdate(acumulativa) && AutoUpdate.IsWindowsUpdate(defender),
                  "los parches de Office no cuentan como «Windows»");
            Check(AutoUpdate.IsOfficeProgram(c2r) && !AutoUpdate.IsOfficeProgram(msiEs), "Office «Hacer clic y ejecutar» es el programa (va al final)");

            var todo = new List<UpdateCandidate> { c2r, msiEs, msiEn, activar, acumulativa, defender, chrome, siete };
            var elegido = AutoUpdate.SelectAutomatic(todo, new AutoUpdateSettings());
            Check(elegido.Count == 7 && !elegido.Contains(siete), "de fábrica: Windows, navegadores y Office (todas las versiones); 7-Zip no: " + elegido.Count);
            var sinOffice = AutoUpdate.SelectAutomatic(todo, new AutoUpdateSettings { Office = false });
            Check(sinOffice.Count == 3 && sinOffice.Contains(acumulativa) && sinOffice.Contains(defender) && sinOffice.Contains(chrome), "sin Office: ni sus parches ni activar Microsoft Update");
            var soloOffice = AutoUpdate.SelectAutomatic(todo, new AutoUpdateSettings { Windows = false, Browsers = false });
            Check(soloOffice.Count == 4 && soloOffice.Contains(msiEs) && soloOffice.Contains(activar) && !soloOffice.Contains(acumulativa), "sólo Office: también sus parches de Microsoft Update");
            Eq("Office", new AutoUpdateSettings { Windows = false, Browsers = false }.Describe(), "descripción");

            var d = new Dictionary<string, string>();
            Func<string, string> leer = delegate(string k) { string v; return d.TryGetValue(k, out v) ? v : null; };
            d["auto7zip"] = "false";
            Check(AutoUpdateSettings.From(leer).Office, "la opción vieja de 7-Zip no apaga Office");
            d["autoOffice"] = "false";
            Check(!AutoUpdateSettings.From(leer).Office, "autoOffice = false");

            string title, text;
            msiEs.Status = UpdateStatus.Instalada; acumulativa.Status = UpdateStatus.Instalada; c2r.Status = UpdateStatus.Pendiente;
            AutoUpdate.Summary(new List<UpdateCandidate> { msiEs, acumulativa, c2r }, new List<PendingItem>(), "Windows, los navegadores y Office", out title, out text);
            Check(title == "Actualizador actualizó 1 actualización de Windows y Office", "título: " + title);
            Check(text.Contains("cuando cierres Word, Excel, Outlook"), "Office abierto: se instala al cerrarlo: " + text);
            AutoUpdate.Summary(new List<UpdateCandidate> { c2r }, new List<PendingItem>(), "Office", out title, out text);
            Check(title == "Actualizador: Office se instala al cerrar sus programas" && !text.Contains("al día"), "sólo Office pendiente: " + title + " / " + text);

            string raiz = Raiz();
            if (raiz == null) return;
            string auto = Leer(raiz, "src/Actualizador.Aviso/Automatica.cs");
            int otros = auto.IndexOf("InstallUntilDone(ctx, report, first,", StringComparison.Ordinal), office = auto.IndexOf("InstallUntilDone(ctx, report, office,", StringComparison.Ordinal);
            Check(otros > 0 && office > otros, "Office se instala al final (con Word abierto espera y no frena Windows Update)");
            string opciones = Leer(raiz, "src/Actualizador.App/OptionsForm.cs");
            Check(opciones.Contains("autoOffice.Text = \"Microsoft Office (todas las versiones)\"") && !opciones.Contains("\"7-Zip\""), "Opciones dice «Microsoft Office (todas las versiones)» y no 7-Zip");
            string app = Leer(raiz, "src/Actualizador.App/Program.cs");
            Check(app.Contains("d[\"autoOffice\"] = AutoOffice;") && !app.Contains("d[\"auto7zip\"]"), "se guarda autoOffice");
        }

        static double Luminancia2068(int r, int g, int b)
        {
            Func<int, double> ch = delegate(int v) { double c = v / 255.0; return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4); };
            return 0.2126 * ch(r) + 0.7152 * ch(g) + 0.0722 * ch(b);
        }

        static void TestOpcionesEnOscuro2068()
        {
            string raiz = Raiz();
            if (raiz == null) return;
            string theme = Leer(raiz, "src/Actualizador.App/Theme.cs");
            // Contraste del texto deshabilitado sobre el fondo oscuro (WCAG: 4,5 a 1 para texto normal).
            int oscuro = theme.IndexOf("if (Dark)\n", StringComparison.Ordinal);
            if (oscuro < 0) oscuro = theme.IndexOf("if (Dark)\r\n", StringComparison.Ordinal);
            string bloque = theme.Substring(oscuro, theme.IndexOf("else", oscuro, StringComparison.Ordinal) - oscuro);
            Func<string, int[]> color = delegate(string nombre)
            {
                var m = Regex.Match(bloque, nombre + @" = Rgb\(0x([0-9A-F]{2}), 0x([0-9A-F]{2}), 0x([0-9A-F]{2})\)");
                if (!m.Success) return null;
                return new[] { int.Parse(m.Groups[1].Value, NumberStyles.HexNumber), int.Parse(m.Groups[2].Value, NumberStyles.HexNumber), int.Parse(m.Groups[3].Value, NumberStyles.HexNumber) };
            };
            var back = color("Back"); var dis = color("DisabledText");
            Check(back != null && dis != null, "colores del tema oscuro");
            if (back != null && dis != null)
            {
                double l1 = Luminancia2068(dis[0], dis[1], dis[2]), l2 = Luminancia2068(back[0], back[1], back[2]);
                double contraste = (Math.Max(l1, l2) + 0.05) / (Math.Min(l1, l2) + 0.05);
                Check(contraste >= 4.5, "el texto deshabilitado se lee en oscuro: contraste " + contraste.ToString("0.0", CultureInfo.InvariantCulture));
            }
            Check(theme.Contains("PaintDisabledCheck(b);") && theme.Contains("if (!Dark || b.Enabled) return;"), "las casillas deshabilitadas se dibujan con los colores del tema oscuro");
            Check(theme.Contains("public const float UiFontExtraPoints = 1f;"), "letra un punto más grande");
            string main = Leer(raiz, "src/Actualizador.App/MainForm.cs");
            string opciones = Leer(raiz, "src/Actualizador.App/OptionsForm.cs");
            Check(main.Contains("Font = Theme.UiFont();") && opciones.Contains("Font = Theme.UiFont();") && !main.Contains("Font = SystemFonts.MessageBoxFont;"),
                  "la ventana principal y Opciones usan la letra más grande (las demás heredan la de la principal)");
            Check(opciones.Contains("foreach (var g in new[] { grpOwn, grpSched, grpAuto, grpIgn, grpVer, grpCat })") &&
                  opciones.Contains("new[] { scheduleState, autoState, lblVer"), "el grupo «Actualización automática» se ajusta al ancho y no corta su última línea");
            string layout = Leer(raiz, "src/Actualizador.App/MainForm.Layout.cs");
            Check(layout.Contains("TextRenderer.MeasureText(text ?? \"\", b.Font).Width + S(28)"), "los botones grandes nunca más angostos que su texto");
        }

        static void TestVersion2068()
        {
            Check(VersionUtil.Compare(AppInfo.Version, "2.0.68") >= 0, "Actualizador 2.0.68 o posterior: " + AppInfo.Version);
        }
    }
}
