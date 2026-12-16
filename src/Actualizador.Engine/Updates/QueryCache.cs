// Respuestas de consultas lentas guardadas en disco por unas horas: la segunda búsqueda del día no repite lo mismo.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Actualizador.Core;

namespace Actualizador.Updates
{
    /// <summary>
    /// Un archivo JSON por tipo de consulta en %LOCALAPPDATA%\Actualizador\cache (clave → texto y hora). Sirve para lo que
    /// cambia poco y tarda: las búsquedas por nombre en winget (una por programa que winget no reconoce) y las del Catálogo de
    /// Microsoft Update (una por controlador). Dentro de «Actualizar todo», que vuelve a buscar después de instalar, evita
    /// repetir cientos de consultas. Es sólo un atajo: si falta, está roto o es viejo, se consulta de nuevo.
    /// </summary>
    public sealed class QueryCache
    {
        /// <summary>Sólo para las pruebas: carpeta propia (null: la de siempre).</summary>
        internal static string DirectoryForTests;

        /// <summary>2.0.16: lo único que no es una consulta guardada: los controladores que Windows no aplicó en este equipo.</summary>
        public const string MachineStateName = "controladores-no-aplicados";

        /// <summary>
        /// 2.0.28: el archivo del equipo lo escriben varios (controladores no aplicados, pendientes de reinicio, fallas para todos los
        /// usuarios): cada uno lo lee, agrega y guarda. Con este candado, dos a la vez no se pisan.
        /// </summary>
        public static readonly object MachineGate = new object();

        public const int MaxEntries = 3000;
        public const int MaxValue = 256 * 1024;

        readonly string path;
        readonly TimeSpan life;
        /// <summary>
        /// 2.0.62: hasta cuándo se conserva una respuesta vencida. Vencida no se usa como respuesta (<see cref="TryGet"/>), sólo si la
        /// fuente falla (<see cref="TryGetStale"/>): el Catálogo de Microsoft Update respondía páginas de error y la búsqueda tardaba 5 minutos.
        /// </summary>
        readonly TimeSpan keep;
        readonly Dictionary<string, KeyValuePair<DateTime, string>> items = new Dictionary<string, KeyValuePair<DateTime, string>>(StringComparer.OrdinalIgnoreCase);
        bool dirty;

        /// <summary>
        /// Dónde se guardan las consultas. 2.0.60 (auditoría): elevado, en C:\Windows\Temp\Actualizador-consultas, que sólo pueden escribir SYSTEM y
        /// Administradores (como las de GitHub desde la 2.0.50). En %LOCALAPPDATA% cualquier programa de la cuenta sin elevar podía «guardar»
        /// una búsqueda de winget que hiciera corresponder un programa instalado con OTRO paquete, o un resultado del Catálogo de Microsoft
        /// Update con otro controlador, y Actualizador, elevado, los instalaba. null si no se puede asegurar: no se guarda nada.
        /// </summary>
        public static string Directory
        {
            get
            {
                if (DirectoryForTests != null) return DirectoryForTests;
                if (SafePaths.Elevated) return SafePaths.ProtectedMachineDirectory(ProtectedName);
                return Path.Combine(AppInfo.DataDirectory, "cache");
            }
        }

        /// <summary>2.0.60: la carpeta protegida de las consultas guardadas elevado (en C:\Windows\Temp).</summary>
        public const string ProtectedName = "Actualizador-consultas";

        /// <summary>
        /// 2.0.16: lo que se recuerda de ESTE equipo (no respuestas de un catálogo): va con los datos del equipo, fuera de «cache».
        /// En la portable, que pasa por muchos equipos, es Datos\equipos\NOMBRE; instalada, la carpeta de datos de siempre.
        /// </summary>
        public static string MachineDirectory { get { return DirectoryForTests != null ? Path.Combine(DirectoryForTests, "equipo") : AppInfo.MachineDataDirectory; } }

        readonly string dataRoot;

        QueryCache(string directory, string name, TimeSpan life, string dataRoot) : this(directory, name, life, life, dataRoot) { }

        QueryCache(string directory, string name, TimeSpan life, TimeSpan keep, string dataRoot)
        {
            // 2.0.60: sin carpeta segura, en memoria (no se lee ni se guarda nada).
            this.path = directory != null ? Path.Combine(directory, name + ".json") : null;
            this.life = life;
            this.keep = keep < life ? life : keep;
            this.dataRoot = dataRoot;
        }

        /// <summary>Lee el archivo (sin errores: si no se puede, empieza vacío).</summary>
        public static QueryCache Open(string name, TimeSpan life)
        {
            return Open(name, life, life);
        }

        /// <summary>
        /// 2.0.62: como <see cref="Open(string,TimeSpan)"/>, pero las respuestas vencidas se conservan hasta <paramref name="keep"/>
        /// para <see cref="TryGetStale"/> (cuando la fuente no responde bien).
        /// </summary>
        public static QueryCache Open(string name, TimeSpan life, TimeSpan keep)
        {
            string dir = Directory;
            var c = new QueryCache(dir, name, life, keep, DirectoryForTests == null && !SafePaths.Elevated ? AppInfo.DataDirectory : null);
            if (c.path != null) c.Read(c.path, name);
            return c;
        }

        /// <summary>
        /// 2.0.16: como <see cref="Open"/>, pero guardado con los datos de este equipo (<see cref="MachineDirectory"/>) y no entre las
        /// consultas guardadas: «Olvidar las consultas guardadas» no lo borra y la versión portable no lo lleva de un equipo a otro.
        /// La versión instalada toma lo que la 2.0.15 había dejado en «cache» (misma carpeta de datos, mismo equipo).
        /// </summary>
        public static QueryCache OpenMachine(string name, TimeSpan life)
        {
            var c = new QueryCache(MachineDirectory, name, life, DirectoryForTests != null ? null : AppInfo.MachineDataDirectory);
            if (!c.Read(c.path, name) && (DirectoryForTests != null || !AppInfo.IsPortable))
            {
                // Lo que dejó la versión anterior: se lee una vez y queda marcado para guardarse en el lugar nuevo.
                string old = Directory;
                if (old != null && c.Read(Path.Combine(old, name + ".json"), name) && c.items.Count > 0) c.dirty = true;
            }
            return c;
        }

        /// <summary>Carga un archivo de respuestas. false si no existe o no se pudo leer.</summary>
        bool Read(string file, string name)
        {
            var c = this;
            try
            {
                if (!File.Exists(file) || new FileInfo(file).Length > 32L * 1024 * 1024) return false;
                object root = Json.Parse(File.ReadAllText(file, Encoding.UTF8));
                foreach (object x in Json.List(root, "items"))
                {
                    string k = Json.Str(x, "k"), v = Json.Str(x, "v");
                    long t;
                    if (string.IsNullOrEmpty(k) || v == null || !long.TryParse(Json.Str(x, "t"), out t)) continue;
                    DateTime at;
                    try { at = new DateTime(t, DateTimeKind.Utc); } catch { continue; }
                    if (c.Kept(at)) c.items[k] = new KeyValuePair<DateTime, string>(at, v);
                }
                return true;
            }
            catch (Exception ex) { Log.Info("Caché " + name + ": " + ex.Message + " (se empieza vacía)"); c.items.Clear(); return false; }
        }

        bool Fresh(DateTime at) { var age = DateTime.UtcNow - at; return age >= TimeSpan.Zero && age < life; }

        bool Kept(DateTime at) { var age = DateTime.UtcNow - at; return age >= TimeSpan.Zero && age < keep; }

        public int Count { get { lock (items) return items.Count; } }

        public bool TryGet(string key, out string value)
        {
            value = null;
            if (string.IsNullOrEmpty(key)) return false;
            lock (items)
            {
                KeyValuePair<DateTime, string> e;
                if (!items.TryGetValue(key, out e) || !Fresh(e.Key)) return false;
                value = e.Value;
                return true;
            }
        }

        /// <summary>
        /// 2.0.62: la respuesta guardada aunque esté vencida (hasta lo que se conserva), con la hora (UTC) en que se guardó. Sólo para
        /// cuando la fuente no respondió bien: es lo último que se supo, no una respuesta nueva.
        /// </summary>
        public bool TryGetStale(string key, out string value, out DateTime savedUtc)
        {
            value = null;
            savedUtc = DateTime.MinValue;
            if (string.IsNullOrEmpty(key)) return false;
            lock (items)
            {
                KeyValuePair<DateTime, string> e;
                if (!items.TryGetValue(key, out e) || !Kept(e.Key)) return false;
                value = e.Value;
                savedUtc = e.Key;
                return true;
            }
        }

        public void Put(string key, string value)
        {
            if (string.IsNullOrEmpty(key) || value == null || value.Length > MaxValue) return;
            lock (items)
            {
                items[key] = new KeyValuePair<DateTime, string>(DateTime.UtcNow, value);
                dirty = true;
            }
        }

        /// <summary>Sólo para las pruebas: una respuesta guardada a otra hora.</summary>
        internal void PutForTests(string key, string value, DateTime savedUtc)
        {
            lock (items) { items[key] = new KeyValuePair<DateTime, string>(savedUtc, value); dirty = true; }
        }

        /// <summary>Guarda si cambió (las más nuevas primero, hasta <see cref="MaxEntries"/>).</summary>
        public void Save()
        {
            List<KeyValuePair<string, KeyValuePair<DateTime, string>>> list;
            if (path == null) return;
            lock (items)
            {
                if (!dirty) return;
                list = new List<KeyValuePair<string, KeyValuePair<DateTime, string>>>(items);
                dirty = false;
            }
            try
            {
                list.RemoveAll(delegate(KeyValuePair<string, KeyValuePair<DateTime, string>> e) { return !Kept(e.Value.Key); });
                list.Sort(delegate(KeyValuePair<string, KeyValuePair<DateTime, string>> a, KeyValuePair<string, KeyValuePair<DateTime, string>> b) { return b.Value.Key.CompareTo(a.Value.Key); });
                if (list.Count > MaxEntries) list.RemoveRange(MaxEntries, list.Count - MaxEntries);
                var arr = new List<object>();
                foreach (var e in list)
                {
                    var d = new Dictionary<string, object>();
                    d["k"] = e.Key;
                    d["t"] = e.Value.Key.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    d["v"] = e.Value.Value;
                    arr.Add(d);
                }
                var root = new Dictionary<string, object>();
                root["items"] = arr;
                if (dataRoot != null && DirectoryForTests == null && !SafePaths.EnsureDataDirectory(dataRoot)) return;
                System.IO.Directory.CreateDirectory(Path.GetDirectoryName(path));
                AtomicFile.WriteAllText(path, Json.Serialize(root, false), new UTF8Encoding(false));
            }
            catch (Exception ex) { Log.Info("Caché: no se pudo guardar " + path + ": " + ex.Message); }
        }

        /// <summary>
        /// Borra todas las respuestas guardadas (Opciones › «Olvidar las consultas guardadas»). 2.0.16: no lo que se recuerda del
        /// equipo (<see cref="OpenMachine"/>): si se olvidaba qué controladores Windows no había aplicado, volvían a ofrecerse.
        /// </summary>
        public static int Clear()
        {
            int n = 0;
            // 2.0.60: también las que guardó una versión anterior (o este programa sin elevar) en %LOCALAPPDATA%.
            var dirs = new List<string>();
            if (Directory != null) dirs.Add(Directory);
            if (DirectoryForTests == null)
            {
                string user = Path.Combine(AppInfo.DataDirectory, "cache");
                if (!dirs.Exists(delegate(string d) { return string.Equals(d, user, StringComparison.OrdinalIgnoreCase); }) && SafePaths.SafeForElevatedWrite(user)) dirs.Add(user);
            }
            foreach (string dir in dirs) n += ClearFolder(dir);
            return n;
        }

        static int ClearFolder(string dir)
        {
            int n = 0;
            try
            {
                if (!System.IO.Directory.Exists(dir)) return 0;
                foreach (string f in System.IO.Directory.GetFiles(dir, "*.json"))
                {
                    try
                    {
                        // Lo que la 2.0.15 dejó acá y es del equipo se pasa a su lugar antes de borrar (sólo la instalada).
                        if (Path.GetFileName(f).Equals(MachineStateName + ".json", StringComparison.OrdinalIgnoreCase) && (DirectoryForTests != null || !AppInfo.IsPortable))
                        {
                            string target = Path.Combine(MachineDirectory, MachineStateName + ".json");
                            if (!File.Exists(target)) { System.IO.Directory.CreateDirectory(MachineDirectory); File.Move(f, target); continue; }
                        }
                        File.Delete(f); n++;
                    }
                    catch { }
                }
            }
            catch (Exception ex) { Log.Info("Caché: " + ex.Message); }
            return n;
        }
    }
}
