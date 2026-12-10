// 2.0.60 (auditoría de seguridad): sello de los archivos de configuración que el programa ELEVADO lee y que deciden qué se ejecuta.
using System;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;

namespace Actualizador.Core.Security
{
    /// <summary>
    /// La ventana corre siempre como administrador, pero sus opciones están en %LOCALAPPDATA%\Actualizador (la portable, en «Datos»),
    /// que puede escribir cualquier programa de la cuenta SIN elevar. Hasta la 2.0.59 un programa así podía cambiar en opciones.json
    /// dónde se publican las versiones nuevas (y Actualizador, elevado, se «actualizaba» solo con lo que hubiera ahí), el catálogo de
    /// fuentes, o indicar una «página oficial» para un programa sin firma: era una escalada de privilegios.
    /// <para>
    /// Desde la 2.0.60, cuando el proceso elevado guarda uno de esos archivos lo sella: HMAC-SHA256 del contenido, del nombre del archivo
    /// y de la cuenta, con una clave al azar que está en %ProgramData%\Actualizador\sello y que sólo pueden leer SYSTEM y Administradores.
    /// Al leerlo elevado, sin un sello válido lo que amplía la confianza (fuente de versiones, catálogo, páginas indicadas para programas
    /// sin firma) no se usa; el resto de las opciones (tema, casillas) sí. Sin elevar no hay límite de privilegios que proteger: todo vale.
    /// </para>
    /// La portable que pasa a otro equipo encuentra otra clave: esos valores se vuelven a confirmar guardando las opciones en ese equipo.
    /// </summary>
    public static class SettingsSeal
    {
        public const string Extension = ".sello";
        const string KeyFile = "clave.key";
        const int KeyLength = 32;
        const string Domain = "Actualizador-sello|1|";

        /// <summary>Sólo para las pruebas: la clave (null = la real) y si el proceso está elevado (null = el real).</summary>
        internal static byte[] KeyForTests;
        internal static bool? ElevatedForTests;
        internal static string AccountForTests;

        static readonly object gate = new object();
        static byte[] cachedKey;

        static bool Elevated { get { return ElevatedForTests ?? SafePaths.Elevated; } }

        /// <summary>%ProgramData%\Actualizador\sello: sólo SYSTEM y Administradores (ni siquiera leen los usuarios).</summary>
        public static string KeyDirectory { get { return Path.Combine(Policy.MachineDirectory, "sello"); } }

        /// <summary>
        /// La clave del sello (la crea si falta y <paramref name="create"/>). null si no se puede asegurar que sólo la lean y escriban
        /// los administradores: entonces nada queda sellado y lo que amplía la confianza no se usa (falla cerrado).
        /// </summary>
        static byte[] Key(bool create)
        {
            if (KeyForTests != null) return KeyForTests;
            lock (gate)
            {
                if (cachedKey != null) return cachedKey;
                try
                {
                    if (!AclGuard.EnsureAdminDirectory(Policy.MachineDirectory, true)) return null;
                    string dir = KeyDirectory;
                    if (!AclGuard.EnsureAdminDirectory(dir, false)) return null;
                    if (SafePaths.HasReparsePoint(Path.GetDirectoryName(Policy.MachineDirectory), dir)) return null;
                    string file = Path.Combine(dir, KeyFile);
                    if (File.Exists(file))
                    {
                        if (!AclGuard.IsAdminOnlyWritable(file)) { Log.Warn("Sello de opciones: " + file + " lo puede cambiar alguien sin privilegios: no se usa."); return null; }
                        byte[] k = File.ReadAllBytes(file);
                        if (k.Length != KeyLength) { Log.Warn("Sello de opciones: la clave no tiene el largo esperado: no se usa."); return null; }
                        return cachedKey = k;
                    }
                    if (!create) return null;
                    byte[] key = new byte[KeyLength];
                    using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(key);
                    using (var fs = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        fs.Write(key, 0, key.Length);
                        fs.Flush(true);
                    }
                    Log.Info("Sello de opciones: clave nueva en " + dir + ".");
                    return cachedKey = key;
                }
                catch (Exception ex) { Log.Warn("Sello de opciones: " + ex.Message); return null; }
            }
        }

        /// <summary>La cuenta que guarda (SID): un archivo sellado de otra cuenta del equipo no sirve en ésta.</summary>
        static string Account
        {
            get
            {
                if (AccountForTests != null) return AccountForTests;
                try { using (var id = WindowsIdentity.GetCurrent()) return id.User != null ? id.User.Value : ""; }
                catch { return ""; }
            }
        }

        /// <summary>El sello (64 hexadecimales) de ese contenido para ese archivo (por su nombre, no por su carpeta: la portable cambia de letra). Público para las pruebas.</summary>
        public static string Compute(byte[] key, string fileName, string account, byte[] content)
        {
            if (key == null || key.Length == 0) throw new ArgumentException("Falta la clave.", "key");
            byte[] head = Encoding.UTF8.GetBytes(Domain + (fileName ?? "").Trim().ToLowerInvariant() + "|" + (account ?? "") + "|");
            using (var h = new HMACSHA256(key))
            {
                h.TransformBlock(head, 0, head.Length, null, 0);
                byte[] body = content ?? new byte[0];
                h.TransformFinalBlock(body, 0, body.Length);
                var sb = new StringBuilder(64);
                foreach (byte b in h.Hash) sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
                return sb.ToString();
            }
        }

        /// <summary>Comparación de tiempo constante (no dice cuántos caracteres coincidieron).</summary>
        static bool SameText(string a, string b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }

        /// <summary>
        /// Lee el archivo una sola vez y dice si el contenido LEÍDO es de confianza: sin elevar, siempre; elevado, sólo con un sello válido
        /// para ese mismo contenido. null si no existe o no se puede leer.
        /// </summary>
        public static string ReadText(string path, out bool trusted)
        {
            trusted = false;
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            byte[] data;
            try { data = File.ReadAllBytes(path); }
            catch (Exception ex) { Log.Warn("No se pudo leer " + path + ": " + ex.Message); return null; }
            trusted = IsTrusted(path, data);
            return Decode(data);
        }

        /// <summary>¿El contenido <paramref name="data"/> del archivo <paramref name="path"/> es de confianza? (ver <see cref="ReadText"/>)</summary>
        public static bool IsTrusted(string path, byte[] data)
        {
            if (!Elevated) return true;
            try
            {
                string sealFile = path + Extension;
                if (!File.Exists(sealFile)) return false;
                string stored = File.ReadAllText(sealFile, Encoding.ASCII).Trim().ToLowerInvariant();
                byte[] key = Key(false);
                if (key == null) return false;
                return SameText(stored, Compute(key, Path.GetFileName(path), Account, data));
            }
            catch (Exception ex) { Log.Quiet("Sello de " + path, ex); return false; }
        }

        /// <summary>
        /// Guarda el texto entero o nada (<see cref="AtomicFile"/>) y, elevado, lo sella. Sin elevar se borra el sello viejo: lo que escribe
        /// un proceso sin privilegios no tiene que pasar por sellado.
        /// </summary>
        public static void WriteText(string path, string text)
        {
            byte[] data = new UTF8Encoding(false).GetBytes(text ?? "");
            AtomicFile.WriteAllBytes(path, data);
            string sealFile = path + Extension;
            try
            {
                byte[] key = Elevated ? Key(true) : null;
                if (key == null) { if (File.Exists(sealFile)) File.Delete(sealFile); return; }
                AtomicFile.WriteAllText(sealFile, Compute(key, Path.GetFileName(path), Account, data) + "\r\n", Encoding.ASCII);
            }
            catch (Exception ex) { Log.Warn("No se pudo sellar " + path + ": " + ex.Message); }
        }

        static string Decode(byte[] data)
        {
            if (data == null) return "";
            int skip = data.Length >= 3 && data[0] == 0xEF && data[1] == 0xBB && data[2] == 0xBF ? 3 : 0;
            return Encoding.UTF8.GetString(data, skip, data.Length - skip);
        }

        /// <summary>Sólo para las pruebas: olvida la clave guardada en memoria.</summary>
        internal static void ResetForTests() { lock (gate) cachedKey = null; }
    }
}
