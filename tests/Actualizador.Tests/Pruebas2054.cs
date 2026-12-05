// Pruebas de la 2.0.54. Pedido del usuario (05/12/2026): auditoría completa de arquitectura, errores, vulnerabilidades y rendimiento
// («que el procesado sea lo más rápido posible»).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Actualizador.Core;
using Actualizador.Updates;

namespace Actualizador.Tests
{
    public static partial class Program
    {
        /// <summary>
        /// Servidor HTTP/1.1 de prueba que SÍ mantiene la conexión abierta entre pedidos (el de PruebasWinget la cierra en cada uno):
        /// cuenta cuántas conexiones TCP recibió. <c>responder</c> devuelve (estado, encabezados extra, cuerpo) para cada pedido.
        /// </summary>
        sealed class KeepAliveServer : IDisposable
        {
            readonly TcpListener listener;
            readonly Func<string, string, Tuple<string, string, byte[]>> responder;
            public int Connections;
            public int Requests;
            public readonly int Port;
            /// <summary>Si es > 0, la respuesta manda los encabezados y sólo esta cantidad de bytes del cuerpo, y se cuelga.</summary>
            public int HangAfterBytes;

            public KeepAliveServer(Func<string, string, Tuple<string, string, byte[]>> responder)
            {
                this.responder = responder;
                listener = new TcpListener(IPAddress.Loopback, 0);
                listener.Start();
                Port = ((IPEndPoint)listener.LocalEndpoint).Port;
                var t = new Thread(Accept) { IsBackground = true };
                t.Start();
            }

            public string Url(string path) { return "http://127.0.0.1:" + Port + path; }

            void Accept()
            {
                while (true)
                {
                    TcpClient c;
                    try { c = listener.AcceptTcpClient(); }
                    catch { return; }
                    Interlocked.Increment(ref Connections);
                    var t = new Thread(delegate() { Serve(c); }) { IsBackground = true };
                    t.Start();
                }
            }

            void Serve(TcpClient c)
            {
                try
                {
                    using (c)
                    {
                        var s = c.GetStream();
                        while (true)
                        {
                            string head = ReadHead(s);
                            if (head.Length == 0) return;
                            long body = 0;
                            foreach (string line in head.Split('\n'))
                            {
                                string l = line.Trim();
                                if (l.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)) long.TryParse(l.Substring(15).Trim(), out body);
                            }
                            for (long i = 0; i < body; i++) if (s.ReadByte() < 0) return;
                            Interlocked.Increment(ref Requests);
                            string path = head.Split(' ').Length > 1 ? head.Split(' ')[1] : "/";
                            var r = responder(path, head);
                            byte[] payload = r.Item3 ?? new byte[0];
                            string h = "HTTP/1.1 " + r.Item1 + "\r\nContent-Length: " + payload.Length + "\r\n" + (r.Item2 ?? "") + "\r\n";
                            byte[] hb = Encoding.ASCII.GetBytes(h);
                            s.Write(hb, 0, hb.Length);
                            if (HangAfterBytes > 0)
                            {
                                s.Write(payload, 0, Math.Min(HangAfterBytes, payload.Length));
                                s.Flush();
                                Thread.Sleep(30000);
                                return;
                            }
                            s.Write(payload, 0, payload.Length);
                            s.Flush();
                        }
                    }
                }
                catch { }
            }

            static string ReadHead(Stream s)
            {
                var sb = new StringBuilder();
                int b;
                while ((b = s.ReadByte()) >= 0)
                {
                    sb.Append((char)b);
                    if (sb.Length >= 4 && sb.ToString(sb.Length - 4, 4) == "\r\n\r\n") break;
                    if (sb.Length > 16384) break;
                }
                return sb.ToString();
            }

            public void Dispose() { try { listener.Stop(); } catch { } }
        }

        static bool Local2054(Uri u) { return u.Host == "127.0.0.1"; }

        static void TestConexionesReutilizadas2054()
        {
            using (var srv = new KeepAliveServer(delegate(string path, string head) { return Tuple.Create("200 OK", "Content-Type: text/plain\r\n", Encoding.UTF8.GetBytes("ok " + path)); }))
            {
                // Plazos distintos: con HttpWebRequest cada plazo distinto (y la verificación de certificados global) armaba otra conexión.
                int[] plazos = { 5000, 7000, 9000, 11000 };
                for (int i = 0; i < 12; i++)
                    Eq("ok /p" + i, Http.GetString(srv.Url("/p" + i), plazos[i % plazos.Length], Local2054, "text/plain"), "consulta " + i);
                Eq("ok /form", Http.PostForm(srv.Url("/form"), "a=1", 5000, Local2054), "un POST por la misma conexión");
                Eq(13, srv.Requests, "13 pedidos");
                Check(srv.Connections == 1, "una sola conexión para los 13 pedidos (antes, una por pedido): " + srv.Connections);
            }
        }

        static void TestCookiesEntreSaltos2054()
        {
            // Como Epic Online Services: /a redirige a /b poniendo una cookie; /b sin la cookie vuelve a /a (y así hasta agotar los saltos).
            using (var srv = new KeepAliveServer(delegate(string path, string head)
            {
                bool conCookie = head.IndexOf("\nCookie: sesion=abc", StringComparison.OrdinalIgnoreCase) >= 0;
                if (path == "/a") return Tuple.Create("302 Found", "Location: /b\r\nSet-Cookie: sesion=abc; Path=/\r\n", new byte[0]);
                if (path == "/b") return conCookie ? Tuple.Create("200 OK", "", Encoding.UTF8.GetBytes("con cookie")) : Tuple.Create("302 Found", "Location: /a\r\n", new byte[0]);
                return Tuple.Create("404 Not Found", "", new byte[0]);
            }))
            {
                Eq("con cookie", Http.GetString(srv.Url("/a"), 5000, Local2054, "text/plain"), "la cookie del primer salto llega al segundo");
                // Las cookies son de ESE pedido: uno nuevo a /b no la trae (y la vuelta /b → /a → /b la recupera).
                Eq("con cookie", Http.GetString(srv.Url("/b"), 5000, Local2054, "text/plain"), "un pedido nuevo empieza sin cookies y las consigue en sus saltos");
                Check(srv.Requests == 5, "2 + 3 pedidos: " + srv.Requests);
                try
                {
                    Http.GetString(srv.Url("/a"), 5000, delegate(Uri u) { return Local2054(u) && u.AbsolutePath != "/b"; }, "text/plain");
                    Check(false, "una redirección a una dirección no permitida debe fallar");
                }
                catch (InvalidOperationException ex) { Check(ex.Message.Contains("no permitido"), "cada salto se valida: " + ex.Message); }
            }
        }

        static void TestErroresHttp2054()
        {
            using (var srv = new KeepAliveServer(delegate(string path, string head)
            {
                if (path == "/404") return Tuple.Create("404 Not Found", "", Encoding.UTF8.GetBytes("no"));
                if (path == "/407") return Tuple.Create("407 Proxy Authentication Required", "", new byte[0]);
                return Tuple.Create("200 OK", "", Encoding.UTF8.GetBytes("ok"));
            }))
            {
                try { Http.GetString(srv.Url("/404"), 5000, Local2054, "text/plain"); Check(false, "404 debe fallar"); }
                catch (HttpFailureException hf)
                {
                    Eq(404, hf.StatusCode, "código 404");
                    Check(!hf.Retryable && hf.Status == WebExceptionStatus.ProtocolError, "404: sin reintento");
                    Check(hf.Message.Contains("127.0.0.1 respondió 404 Not Found"), "mensaje con el servidor y el código: " + hf.Message);
                }
                try { Http.GetString(srv.Url("/407"), 5000, Local2054, "text/plain"); Check(false, "407 debe fallar"); }
                catch (HttpFailureException hf) { Check(hf.Message.Contains("proxy") && hf.StatusCode == 407, "407: el proxy: " + hf.Message); }
                Eq("ok", Http.GetString(srv.Url("/ok"), 5000, Local2054, "text/plain"), "después de un error, la conexión sigue sirviendo");
            }
        }

        static void TestLecturaColgada2054()
        {
            int pausaVieja = Http.GetRetryPauseMs;
            Http.GetRetryPauseMs = 100;
            try
            {
                using (var srv = new KeepAliveServer(delegate(string path, string head) { return Tuple.Create("200 OK", "", new byte[1000]); }))
                {
                    srv.HangAfterBytes = 10;
                    var sw = Stopwatch.StartNew();
                    try { Http.GetString(srv.Url("/x"), 1500, Local2054, "text/plain"); Check(false, "una respuesta que se cuelga debe fallar"); }
                    catch (HttpFailureException hf)
                    {
                        Eq(WebExceptionStatus.Timeout, hf.Status, "se informa como «no llegaron datos»");
                        Check(hf.Message.Contains("dejó de enviar datos"), "mensaje: " + hf.Message);
                    }
                    Check(sw.ElapsedMilliseconds < 10000, "no queda colgada: " + sw.ElapsedMilliseconds + " ms (con su reintento)");
                    Check(srv.Requests == 2, "un reintento: " + srv.Requests);
                }
            }
            finally { Http.GetRetryPauseMs = pausaVieja; }
        }

        static void TestPedazoDeArchivo2054()
        {
            byte[] archivo = new byte[5000];
            for (int i = 0; i < archivo.Length; i++) archivo[i] = (byte)(i % 251);
            using (var srv = new KeepAliveServer(delegate(string path, string head)
            {
                var m = Regex.Match(head, @"Range: bytes=(\d+)-(\d+)");
                if (!m.Success) return Tuple.Create("200 OK", "", archivo);
                int a = int.Parse(m.Groups[1].Value), b = int.Parse(m.Groups[2].Value);
                var part = new byte[b - a + 1];
                Array.Copy(archivo, a, part, 0, part.Length);
                return Tuple.Create("206 Partial Content", "Content-Range: bytes " + a + "-" + b + "/" + archivo.Length + "\r\nContent-Disposition: attachment; filename=\"x.exe\"\r\n", part);
            }))
            {
                var r = Http.GetRange(srv.Url("/x.exe"), 1000, 100, 5000, Local2054);
                Check(r.Partial && r.Total == 5000 && r.Data.Length == 100 && r.Data[0] == archivo[1000] && r.Data[99] == archivo[1099], "pedazo 1000-1099 de 5000");
                Check((r.Disposition ?? "").Contains("x.exe"), "Content-Disposition (encabezado del contenido): " + r.Disposition);
            }
        }

        static void TestSinVerificacionGlobal2054()
        {
            Http.EnableModernTls();
            Check(ServicePointManager.ServerCertificateValidationCallback == null, "en .NET 8 no hay verificación de certificados global (hacía una conexión por pedido)");
            Check(Http.CheckCertificate(null, null, null, SslPolicyErrors.None), "sin errores: se acepta (lo mismo que Windows)");
            Check(!Http.CheckCertificate(null, null, null, SslPolicyErrors.RemoteCertificateChainErrors), "con errores de cadena: se rechaza");
            Check(!Http.CheckCertificate(null, null, null, SslPolicyErrors.RemoteCertificateNameMismatch), "con otro nombre: se rechaza");
            string raiz = Raiz();
            if (raiz == null) { Check(false, "no se encontró la raíz del repositorio"); return; }
            string http = Leer(raiz, "src/Actualizador.Engine/Updates/Http.cs");
            Check(http.Contains("h.SslOptions.RemoteCertificateValidationCallback = CheckCertificate;"), "el diagnóstico va en el cliente compartido");
            Check(http.Contains("? System.Security.Authentication.SslProtocols.Tls12") && http.Contains("SslProtocols.Tls12 | System.Security.Authentication.SslProtocols.Tls13"),
                  "sólo TLS 1.2 y 1.3");
            Check(http.Contains("AllowAutoRedirect = false,") && http.Contains("UseCookies = false,"), "sin redirecciones ni cookies automáticas");
        }

        static void TestDllSoloDeSystem322054()
        {
            foreach (var a in new[] { typeof(AppInfo).Assembly, typeof(Http).Assembly, typeof(Actualizador.Cli.Program).Assembly })
            {
                var attr = a.GetCustomAttribute<DefaultDllImportSearchPathsAttribute>();
                Check(attr != null && attr.Paths == DllImportSearchPath.System32, a.GetName().Name + ": funciones nativas sólo de System32");
            }
            string raiz = Raiz();
            if (raiz == null) { Check(false, "no se encontró la raíz del repositorio"); return; }
            foreach (string p in new[] { "App", "Aviso" })
                Check(Leer(raiz, "src/Actualizador." + p + "/Properties/Assembly.cs").Contains("DefaultDllImportSearchPaths(System.Runtime.InteropServices.DllImportSearchPath.System32)"),
                      "Actualizador." + p + ": también");
        }

        static void TestExpresionesGuardadas2054()
        {
            AppInfo.HardenProcess();
            Check(Regex.CacheSize >= AppInfo.RegexCacheSize, "se guardan " + Regex.CacheSize + " expresiones ya armadas (antes 15)");
            Check(AppInfo.RegexCacheSize >= 200, "alcanza para las ~70 que se usan en bucles");
        }

        static void TestZipDeEntregaSeguro2054()
        {
            string dir = Path.Combine(Path.GetTempPath(), "act-zip-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            long tope = SelfInstall.MaxExtractedBytes;
            try
            {
                string bien = Path.Combine(dir, "bien.zip"), ads = Path.Combine(dir, "ads.zip"), grande = Path.Combine(dir, "grande.zip");
                using (var z = ZipFile.Open(bien, ZipArchiveMode.Create)) using (var w = new StreamWriter(z.CreateEntry("Actualizador/a.txt").Open())) w.Write("hola");
                using (var z = ZipFile.Open(ads, ZipArchiveMode.Create)) using (var w = new StreamWriter(z.CreateEntry("Actualizador/a.txt:oculto").Open())) w.Write("x");
                using (var z = ZipFile.Open(grande, ZipArchiveMode.Create)) using (var w = new StreamWriter(z.CreateEntry("Actualizador/b.bin").Open())) w.Write(new string('0', 100000));
                string error;
                Check(SelfInstall.Extract(bien, Path.Combine(dir, "o1"), out error) && File.Exists(Path.Combine(dir, "o1", "Actualizador", "a.txt")), "una entrega normal se descomprime");
                Check(!SelfInstall.Extract(ads, Path.Combine(dir, "o2"), out error) && error.Contains("nombre no válido"), "un nombre con «:» (flujo alternativo de NTFS): no — " + error);
                SelfInstall.MaxExtractedBytes = 50000;
                Check(!SelfInstall.Extract(grande, Path.Combine(dir, "o3"), out error) && error.Contains("demasiado"), "más del tope descomprimido: no — " + error);
                Check(!Directory.Exists(Path.Combine(dir, "o3", "Actualizador")), "y no escribió nada");
            }
            finally
            {
                SelfInstall.MaxExtractedBytes = tope;
                try { Directory.Delete(dir, true); } catch { }
            }
        }

        static void TestComparacionesOrdinales2054()
        {
            string raiz = Raiz();
            if (raiz == null) { Check(false, "no se encontró la raíz del repositorio"); return; }
            // StartsWith/EndsWith/IndexOf con un texto y sin StringComparison comparan según el idioma (ICU): más lento y, con algunos
            // caracteres, distinto de lo que se escribió. En el código del programa no tiene que quedar ninguno con un texto literal.
            var rx = new Regex(@"\.(?:StartsWith|EndsWith|IndexOf|LastIndexOf)\(""(?:[^""\\]|\\.)*""\)");
            var malos = new List<string>();
            foreach (string f in Directory.GetFiles(Path.Combine(raiz, "src"), "*.cs", SearchOption.AllDirectories))
            {
                if (f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar) || f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar)) continue;
                foreach (Match m in rx.Matches(File.ReadAllText(f)))
                {
                    string item = Path.GetFileName(f) + ": " + m.Value;
                    // List<string>.IndexOf (los argumentos de la ventana) ya compara exacto: no es de texto.
                    if (item == "MainForm.cs: .IndexOf(\"--tema\")") continue;
                    malos.Add(item);
                }
            }
            Check(malos.Count == 0, "comparaciones según el idioma: " + (malos.Count == 0 ? "ninguna" : string.Join(" · ", malos.GetRange(0, Math.Min(5, malos.Count)).ToArray())));
        }

        static void TestVersion2054()
        {
            Check(VersionUtil.Compare(AppInfo.Version, "2.0.54") >= 0, "Actualizador 2.0.54 o posterior: " + AppInfo.Version);
        }
    }
}
