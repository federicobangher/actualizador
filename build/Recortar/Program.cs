// Recortar (build\Recortar, 2.0.57): quita de una publicación autónoma de Actualizador (WinForms, .NET 8) lo que el programa nunca carga.
//   recortar carpeta  <carpeta publicada> <raíz.dll>...         recorta en el lugar (borra archivos, ajusta *.deps.json, rehace SHA256SUMS.txt)
//   recortar portable <Actualizador.exe> <salida.exe> <trabajo>  desarma el .exe de un solo archivo, lo recorta y lo vuelve a armar SIN comprimir
//                                                                (puede ser el mismo .exe; borra lo que sobra al lado de la salida)
//   recortar verificar-carpeta <carpeta>  /  verificar-portable <exe>   controla que no falte nada (código 1 si falta)
//   recortar listar   <exe>                                       muestra el contenido de un .exe de un solo archivo
using System.IO.Compression;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.NET.HostModel.Bundle;

static class R
{
    // WPF (Actualizador es WinForms): administrados y nativos.
    static readonly string[] Wpf = { "PresentationCore", "PresentationFramework", "PresentationUI", "ReachFramework", "WindowsBase", "System.Xaml",
        "System.Printing", "System.Windows.Controls.Ribbon", "System.Windows.Input.Manipulations", "System.Windows.Presentation",
        "WindowsFormsIntegration", "DirectWriteForwarder", "UIAutomationClient", "UIAutomationClientSideProviders", "UIAutomationProvider",
        "UIAutomationTypes", "wpfgfx_cor3", "PresentationNative_cor3", "PenImc_cor3", "D3DCompiler_47_cor3", "vcruntime140_cor3" };
    // Sólo para depurar o volcar memoria; el programa no los carga.
    static readonly string[] Depuracion = { "mscordaccore", "mscordbi", "createdump", "Microsoft.DiaSymReader.Native.amd64", "clrgc" };
    // Nativos que .NET sí necesita.
    static readonly string[] NativosNecesarios = { "coreclr", "clrjit", "hostfxr", "hostpolicy", "clretwrc", "mscorrc", "msquic", "System.IO.Compression.Native" };
    // Se cargan por nombre o por ruta, no por referencia: se quedan siempre.
    //  - System.Diagnostics.StackTrace: números de línea en los errores (registros y diagnósticos).
    //  - System.Diagnostics.EventLog.Messages: el origen «Actualizador» del Visor de eventos apunta a este archivo.
    //  - System.Security.Cryptography.Pkcs: System.Security.Cryptography lo carga por nombre (atributos PKCS #9).
    static readonly string[] SiempreQuedan = { "System.Diagnostics.StackTrace", "System.Security.Cryptography.Pkcs" };
    // Se usa por su ruta (tabla de mensajes del Visor de eventos), nunca se carga como ensamblado: queda el archivo, sin sus referencias.
    static readonly string[] ArchivosQueQuedan = { "System.Diagnostics.EventLog.Messages" };

    static bool EsWpf(string n) => Wpf.Contains(n, StringComparer.OrdinalIgnoreCase) || n.StartsWith("PresentationFramework", StringComparison.OrdinalIgnoreCase);

    /// <summary>Decide qué se quita. archivos: nombre relativo → ruta en disco (sólo los .dll/.exe de la raíz cuentan).</summary>
    public static HashSet<string> QueQuitar(Dictionary<string, string> archivos, IEnumerable<string> raices, TextWriter log)
    {
        var asm = new Dictionary<string, (string ruta, List<string> refs, bool fachada)>(StringComparer.OrdinalIgnoreCase);
        foreach (var kv in archivos)
        {
            if (kv.Key.Contains('/') || kv.Key.Contains('\\')) continue;
            if (!kv.Key.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) continue;
            try
            {
                using var pe = new PEReader(File.OpenRead(kv.Value));
                if (!pe.HasMetadata) continue;
                var md = pe.GetMetadataReader(); if (!md.IsAssembly) continue;
                var refs = md.AssemblyReferences.Select(h => md.GetString(md.GetAssemblyReference(h).Name)).ToList();
                bool fachada = md.TypeDefinitions.Count <= 1 && md.ExportedTypes.Count > 0;
                asm[md.GetString(md.GetAssemblyDefinition().Name)] = (kv.Value, refs, fachada);
            }
            catch { }
        }
        var usa = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var cola = new Queue<string>();
        foreach (var r in raices.Concat(new[] { "System.Private.CoreLib" }).Concat(SiempreQuedan)) if (usa.Add(r)) cola.Enqueue(r);
        while (cola.Count > 0)
        {
            var n = cola.Dequeue();
            if (!asm.TryGetValue(n, out var a)) continue;
            foreach (var r in a.refs) if (usa.Add(r)) cola.Enqueue(r);
        }
        foreach (var r in raices) if (!asm.ContainsKey(r)) throw new Exception("No está la raíz " + r);
        foreach (var n in usa.Where(n => EsWpf(n) && asm.ContainsKey(n))) throw new Exception("El programa usa " + n + " (WPF): no se recorta.");

        var quitar = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var kv in archivos)
        {
            string nombre = kv.Key.Replace('\\', '/');
            if (nombre.Contains('/')) continue;
            string ext = Path.GetExtension(nombre).ToLowerInvariant();
            if (ext != ".dll" && ext != ".exe") continue;
            string b = Path.GetFileNameWithoutExtension(nombre);
            bool sale;
            if (EsWpf(b) || Depuracion.Any(d => b.StartsWith(d, StringComparison.OrdinalIgnoreCase))) sale = true;
            else if (ArchivosQueQuedan.Contains(b, StringComparer.OrdinalIgnoreCase)) sale = false;
            else if (asm.TryGetValue(b, out var a)) sale = !usa.Contains(b) && !a.fachada;
            else sale = false; // nativos y ejecutables: sólo salen los de las listas de arriba
            if (!sale && !asm.ContainsKey(b) && ext == ".dll" && !NativosNecesarios.Contains(b, StringComparer.OrdinalIgnoreCase))
                log.WriteLine("  (nativo desconocido, queda) " + nombre);
            if (sale) quitar.Add(b);
        }
        return quitar;
    }


    /// <summary>Cada ensamblado que el programa puede cargar por referencia está y figura en su .deps.json; y todo lo que el .deps.json nombra existe.</summary>
    public static int Verificar(Dictionary<string, string> archivos, string depsJson, string app, TextWriter log)
    {
        int errores = 0;
        var listados = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var raiz = JsonNode.Parse(depsJson)!;
        foreach (var t in raiz["targets"]!.AsObject())
            foreach (var lib in t.Value!.AsObject())
                foreach (var seccion in new[] { "runtime", "native", "resources" })
                    if (lib.Value![seccion] is JsonObject o)
                        foreach (var k in o.Select(p => p.Key))
                        {
                            string f = k.Replace('\\', '/'); string nombre = seccion == "resources" ? f : Path.GetFileName(f);
                            listados.Add(nombre);
                            if (!archivos.ContainsKey(nombre)) { log.WriteLine($"  ERROR {app}: el .deps.json nombra {nombre} y no está"); errores++; }
                        }
        listados.Add(app + ".dll");
        var asm = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var kv in archivos)
        {
            if (kv.Key.Contains('/') || !kv.Key.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) continue;
            try { using var pe = new PEReader(File.OpenRead(kv.Value)); if (!pe.HasMetadata) continue; var md = pe.GetMetadataReader(); if (!md.IsAssembly) continue;
                  asm[md.GetString(md.GetAssemblyDefinition().Name)] = md.AssemblyReferences.Select(h => md.GetString(md.GetAssemblyReference(h).Name)).ToList(); } catch { }
        }
        var usa = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var cola = new Queue<string>();
        // Los que se cargan por nombre cuentan sólo si el .deps.json de ese programa los trae (la consola no lleva el paquete de escritorio).
        foreach (var r in new[] { app, "System.Private.CoreLib" }.Concat(SiempreQuedan.Where(x => listados.Contains(x + ".dll")))) if (usa.Add(r)) cola.Enqueue(r);
        while (cola.Count > 0)
        {
            var n = cola.Dequeue();
            if (!asm.TryGetValue(n, out var refs)) { log.WriteLine($"  ERROR {app}: falta {n}.dll"); errores++; continue; }
            if (!listados.Contains(n + ".dll")) { log.WriteLine($"  ERROR {app}: {n}.dll está pero no figura en su .deps.json"); errores++; }
            foreach (var r in refs) if (usa.Add(r)) cola.Enqueue(r);
        }
        log.WriteLine($"  {app}: {usa.Count} ensamblados alcanzables, {listados.Count} archivos en el .deps.json, {errores} errores");
        return errores;
    }


    /// <summary>Equipos viejos: sin el hilo de recolección en segundo plano (menos memoria e hilos; la ventana maneja poca memoria).</summary>
    public static string AjustarRuntimeConfig(string json)
    {
        var raiz = JsonNode.Parse(json)!;
        var ro = raiz["runtimeOptions"]!.AsObject();
        if (ro["configProperties"] is not JsonObject cp) { cp = new JsonObject(); ro["configProperties"] = cp; }
        cp["System.GC.Concurrent"] = false;
        return raiz.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
    }

    static bool SaleArchivo(string relativo, HashSet<string> quitar)
    {
        string r = relativo.Replace('\\', '/');
        string archivo = Path.GetFileName(r);
        string b = Path.GetFileNameWithoutExtension(archivo);
        if (r.Contains('/') && b.EndsWith(".resources", StringComparison.OrdinalIgnoreCase)) b = b[..^".resources".Length]; // es/X.resources.dll
        else if (r.Contains('/')) return false;
        return quitar.Contains(b);
    }

    public static string RecortarDeps(string json, HashSet<string> quitar, out int quitados)
    {
        var raiz = JsonNode.Parse(json)!;
        int n = 0;
        foreach (var t in raiz["targets"]!.AsObject())
            foreach (var lib in t.Value!.AsObject())
                foreach (var seccion in new[] { "runtime", "native", "resources" })
                {
                    if (lib.Value![seccion] is not JsonObject o) continue;
                    foreach (var k in o.Select(p => p.Key).ToList())
                        if (SaleArchivo(k, quitar)) { o.Remove(k); n++; }
                }
        quitados = n;
        return raiz.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
    }

    public static void Sumas(string carpeta, string sumas)
    {
        var lineas = Directory.GetFiles(carpeta, "*", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(carpeta, f).Replace('/', '\\'))
            .Where(r => !r.Equals("SHA256SUMS.txt", StringComparison.OrdinalIgnoreCase))
            .OrderBy(r => r, StringComparer.Ordinal)
            .Select(r => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(carpeta, r.Replace('\\', '/'))))).ToLowerInvariant() + "  " + r);
        File.WriteAllText(sumas, string.Join("\r\n", lineas) + "\r\n", new System.Text.UTF8Encoding(false));
    }

    // ---- .exe de un solo archivo ----
    static readonly byte[] Firma = { 0x8b, 0x12, 0x02, 0xb9, 0x6a, 0x61, 0x20, 0x38, 0x72, 0x7b, 0x93, 0x02, 0x14, 0xd7, 0xa0, 0x32,
                                     0x13, 0xf5, 0xb9, 0xe6, 0xef, 0xae, 0x33, 0x18, 0xee, 0x3b, 0x2d, 0xce, 0x24, 0xb3, 0x6a, 0xae };

    public record Entrada(long Offset, long Size, long Comprimido, byte Tipo, string Ruta);

    public static (long cabecera, uint mayor, uint menor, string id, ulong flags, List<Entrada> entradas) LeerBundle(byte[] exe)
    {
        int pos = IndexOf(exe, Firma);
        if (pos < 8) throw new Exception("No es un .exe de un solo archivo de .NET.");
        long cab = BitConverter.ToInt64(exe, pos - 8);
        using var br = new BinaryReader(new MemoryStream(exe) { Position = cab });
        uint mayor = br.ReadUInt32(), menor = br.ReadUInt32(); int cant = br.ReadInt32(); string id = br.ReadString();
        ulong flags = 0;
        if (mayor >= 2) { br.ReadInt64(); br.ReadInt64(); br.ReadInt64(); br.ReadInt64(); flags = br.ReadUInt64(); }
        var l = new List<Entrada>();
        for (int i = 0; i < cant; i++)
        {
            long off = br.ReadInt64(), size = br.ReadInt64(), comp = mayor >= 6 ? br.ReadInt64() : 0; byte tipo = br.ReadByte(); string ruta = br.ReadString();
            l.Add(new Entrada(off, size, comp, tipo, ruta));
        }
        return (cab, mayor, menor, id, flags, l);
    }

    public static byte[] Contenido(byte[] exe, Entrada e)
    {
        if (e.Comprimido == 0) return exe.AsSpan((int)e.Offset, (int)e.Size).ToArray();
        using var ds = new DeflateStream(new MemoryStream(exe, (int)e.Offset, (int)e.Comprimido), CompressionMode.Decompress);
        var ms = new MemoryStream(); ds.CopyTo(ms);
        if (ms.Length != e.Size) throw new Exception("Tamaño distinto al descomprimir " + e.Ruta);
        return ms.ToArray();
    }

    /// <summary>Fin del PE (encabezados + secciones + firma Authenticode si la hubiera): lo que va antes del contenido empaquetado.</summary>
    public static int FinDelHost(byte[] exe)
    {
        using var pe = new PEReader(new MemoryStream(exe));
        var h = pe.PEHeaders;
        long fin = h.SectionHeaders.Max(s => (long)s.PointerToRawData + s.SizeOfRawData);
        var cert = h.PEHeader!.CertificateTableDirectory;
        if (cert.Size > 0) throw new Exception("El .exe está firmado: rearmarlo invalidaría la firma.");
        return (int)fin;
    }

    static int IndexOf(byte[] a, byte[] b)
    {
        for (int i = 0; i <= a.Length - b.Length; i++) { int j = 0; while (j < b.Length && a[i + j] == b[j]) j++; if (j == b.Length) return i; }
        return -1;
    }

    public static int Main(string[] args)
    {
        var log = Console.Out;
        if (args[0] == "listar")
        {
            var exe = File.ReadAllBytes(args[1]);
            var b = LeerBundle(exe);
            log.WriteLine($"bundle v{b.mayor}.{b.menor} id={b.id} flags={b.flags} archivos={b.entradas.Count} fin del host={FinDelHost(exe)}");
            foreach (var e in b.entradas) log.WriteLine($"{e.Tipo} {e.Offset,10} {e.Size,10} {e.Comprimido,10} {e.Ruta}");
            return 0;
        }
        if (args[0] == "verificar-carpeta")
        {
            string dir = args[1]; int e = 0;
            var archivos = Directory.GetFiles(dir, "*", SearchOption.AllDirectories).ToDictionary(f => Path.GetRelativePath(dir, f).Replace('\\', '/'), f => f, StringComparer.OrdinalIgnoreCase);
            foreach (var deps in Directory.GetFiles(dir, "*.deps.json"))
                e += Verificar(archivos, File.ReadAllText(deps), Path.GetFileName(deps)[..^".deps.json".Length], log);
            return e == 0 ? 0 : 1;
        }
        if (args[0] == "verificar-portable")
        {
            var exe = File.ReadAllBytes(args[1]); var b = LeerBundle(exe); string tmp = Path.Combine(Path.GetTempPath(), "verif-" + Guid.NewGuid().ToString("N"));
            var archivos = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); string? deps = null;
            foreach (var en in b.entradas)
            {
                string p = Path.Combine(tmp, en.Ruta.Replace('\\', '/')); Directory.CreateDirectory(Path.GetDirectoryName(p)!); var c = Contenido(exe, en); File.WriteAllBytes(p, c);
                archivos[en.Ruta.Replace('\\', '/')] = p; if (en.Tipo == 3) deps = System.Text.Encoding.UTF8.GetString(c);
                if (en.Comprimido != 0) log.WriteLine("  (comprimido) " + en.Ruta);
            }
            string app = Path.GetFileNameWithoutExtension(args[1]);
            int e = Verificar(archivos, deps!, app, log);
            string txt = System.Text.Encoding.ASCII.GetString(exe, 0, Math.Min(exe.Length, 32 << 20));
            if (!System.Text.RegularExpressions.Regex.IsMatch(txt, "requestedExecutionLevel\\s+level=\"requireAdministrator\"")) { log.WriteLine("  ERROR: sin pedido de administrador"); e++; }
            Directory.Delete(tmp, true);
            return e == 0 ? 0 : 1;
        }
        if (args[0] == "carpeta")
        {
            string dir = args[1];
            var archivos = Directory.GetFiles(dir).ToDictionary(f => Path.GetFileName(f), f => f, StringComparer.OrdinalIgnoreCase);
            var quitar = QueQuitar(archivos, args.Skip(2), log);
            long antes = 0, despues = 0; int borrados = 0;
            foreach (var f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
            {
                long len = new FileInfo(f).Length; antes += len;
                if (SaleArchivo(Path.GetRelativePath(dir, f), quitar)) { File.Delete(f); borrados++; } else despues += len;
            }
            foreach (var deps in Directory.GetFiles(dir, "*.deps.json"))
            {
                File.WriteAllText(deps, RecortarDeps(File.ReadAllText(deps), quitar, out int q), new System.Text.UTF8Encoding(false));
                log.WriteLine($"  {Path.GetFileName(deps)}: {q} entradas menos");
            }
            foreach (var rc in Directory.GetFiles(dir, "*.runtimeconfig.json"))
                File.WriteAllText(rc, AjustarRuntimeConfig(File.ReadAllText(rc)), new System.Text.UTF8Encoding(false));
            if (File.Exists(Path.Combine(dir, "SHA256SUMS.txt"))) Sumas(dir, Path.Combine(dir, "SHA256SUMS.txt"));
            log.WriteLine($"  {borrados} archivos menos: {antes / 1048576.0:F1} MB → {despues / 1048576.0:F1} MB");
            File.WriteAllLines(Path.Combine(Path.GetTempPath(), "recortar-quitados.txt"), quitar.OrderBy(x => x));
            return 0;
        }
        if (args[0] == "portable")
        {
            string origen = args[1], salida = args[2], trabajo = args[3];
            var exe = File.ReadAllBytes(origen);
            var b = LeerBundle(exe);
            if (Directory.Exists(trabajo)) Directory.Delete(trabajo, true);
            string dirArchivos = Path.Combine(trabajo, "archivos"); Directory.CreateDirectory(dirArchivos);
            var rutas = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in b.entradas)
            {
                string p = Path.Combine(dirArchivos, e.Ruta.Replace('\\', '/'));
                Directory.CreateDirectory(Path.GetDirectoryName(p)!);
                File.WriteAllBytes(p, Contenido(exe, e));
                rutas[e.Ruta.Replace('\\', '/')] = p;
            }
            string appName = Path.GetFileNameWithoutExtension(origen);
            // También cuentan los archivos que quedaron al lado del .exe (nativos que no van adentro): sólo salen los de WPF y depuración.
            var paraDecidir = new Dictionary<string, string>(rutas, StringComparer.OrdinalIgnoreCase);
            foreach (var f in Directory.GetFiles(Path.GetDirectoryName(Path.GetFullPath(origen))!))
                if (!string.Equals(Path.GetFullPath(f), Path.GetFullPath(origen), StringComparison.OrdinalIgnoreCase)) paraDecidir.TryAdd(Path.GetFileName(f), f);
            var quitar = QueQuitar(paraDecidir, new[] { appName }, log);
            string host = Path.Combine(trabajo, Path.GetFileName(origen));
            var hostBytes = exe.AsSpan(0, FinDelHost(exe)).ToArray();
            int firma = IndexOf(hostBytes, Firma);
            Array.Clear(hostBytes, firma - 8, 8); // el lugar de la cabecera vuelve a quedar en cero, como en el singlefilehost original
            File.WriteAllBytes(host, hostBytes);
            var specs = new List<FileSpec> { new FileSpec(host, Path.GetFileName(origen)) };
            int fuera = 0;
            foreach (var e in b.entradas)
            {
                string rel = e.Ruta.Replace('\\', '/');
                if (SaleArchivo(rel, quitar)) { fuera++; continue; }
                string p = rutas[rel];
                if (rel.EndsWith(".deps.json", StringComparison.OrdinalIgnoreCase))
                {
                    File.WriteAllText(p, RecortarDeps(File.ReadAllText(p), quitar, out int q), new System.Text.UTF8Encoding(false));
                    log.WriteLine($"  {rel}: {q} entradas menos");
                }
                if (rel.EndsWith(".runtimeconfig.json", StringComparison.OrdinalIgnoreCase))
                    File.WriteAllText(p, AjustarRuntimeConfig(File.ReadAllText(p)), new System.Text.UTF8Encoding(false));
                specs.Add(new FileSpec(p, rel));
            }
            string outDir = Path.Combine(trabajo, "salida"); Directory.CreateDirectory(outDir);
            var bundler = new Bundler(Path.GetFileName(origen), outDir, args.Length > 4 && args[4] == "comprimido" ? BundleOptions.EnableCompression : BundleOptions.None,
                System.Runtime.InteropServices.OSPlatform.Windows, System.Runtime.InteropServices.Architecture.X64, new Version(8, 0), false, appName, false);
            string hecho = bundler.GenerateBundle(specs);
            File.Copy(hecho, salida, true);
            // Lo que no va adentro del .exe (bibliotecas nativas de WPF) queda al lado: se borra lo que sobra.
            foreach (var f in Directory.GetFiles(Path.GetDirectoryName(Path.GetFullPath(salida))!))
                if (SaleArchivo(Path.GetFileName(f), quitar) && !string.Equals(Path.GetFullPath(f), Path.GetFullPath(salida), StringComparison.OrdinalIgnoreCase))
                { File.Delete(f); log.WriteLine("  borrado " + Path.GetFileName(f)); }
            var nb = LeerBundle(File.ReadAllBytes(salida));
            log.WriteLine($"  {fuera} archivos menos; quedan {nb.entradas.Count}. {exe.Length / 1048576.0:F1} MB → {new FileInfo(salida).Length / 1048576.0:F1} MB");
            File.WriteAllLines(Path.Combine(trabajo, "quitados.txt"), quitar.OrderBy(x => x));
            return 0;
        }
        return 2;
    }
}
