// 2.0.72: Node.js desde nodejs.org. Pedido del usuario (26/12/2026): un control de vulnerabilidades de un cliente marcaba «Importante
// actualizar Node.js a 24.17.0» (una versión de seguridad de junio) y Actualizador no lo ofrecía. winget no siempre la tiene a tiempo
// y, peor, con el paquete «LTS» puede saltar a otra versión mayor (de la 24 a la 26), que puede romper lo que usa Node.js. Acá se
// ofrece la última de la MISMA rama (24.x → la 24 más nueva), de https://nodejs.org/dist/index.json (lo que publica el proyecto), con
// su instalador .msi oficial: firmado por OpenJS Foundation y con el SHA-256 que publica nodejs.org en SHASUMS256.txt.
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Actualizador.Core;

namespace Actualizador.Updates
{
    public sealed class NodeRelease
    {
        public string Version;      // 24.18.0
        public string FileName;     // node-v24.18.0-x64.msi
        public string Url;          // https://nodejs.org/dist/v24.18.0/node-v24.18.0-x64.msi
        public string ShasumsUrl;   // https://nodejs.org/dist/v24.18.0/SHASUMS256.txt
        public string Lts;          // «Krypton» o null
        public bool Security;
    }

    public static class NodeJs
    {
        public const string IndexUrl = "https://nodejs.org/dist/index.json";

        static readonly Regex Ver = new Regex(@"^v?(?<v>(?<major>\d{1,3})\.\d{1,4}\.\d{1,4})$", RegexOptions.CultureInvariant);

        /// <summary>x64, x86 o arm64 (lo que usa nodejs.org en sus nombres).</summary>
        public static string ArchTag(string arch)
        {
            string a = BrowserCatalog.NormalizeArch(arch);
            return a == "x86" || a == "arm64" ? a : "x64";
        }

        /// <summary>La versión mayor («24» de «24.11.1»); -1 si no se lee.</summary>
        public static int Major(string version)
        {
            var m = Ver.Match((version ?? "").Trim());
            int n;
            return m.Success && int.TryParse(m.Groups["major"].Value, out n) ? n : -1;
        }

        /// <summary>
        /// La versión más nueva de la MISMA rama que la instalada que tiene instalador .msi para esa arquitectura. null si no se lee
        /// la instalada o el archivo de versiones.
        /// </summary>
        public static NodeRelease ParseIndex(string json, string installed, string arch)
        {
            int major = Major(installed);
            if (major < 0 || string.IsNullOrEmpty(json) || json.Length > 4 * 1024 * 1024) return null;
            object root;
            try { root = Json.Parse(json); } catch { return null; }
            var list = root as List<object>;
            if (list == null) return null;
            string tag = ArchTag(arch);
            NodeRelease best = null;
            foreach (var o in list)
            {
                var m = Ver.Match(Json.Str(o, "version") ?? "");
                if (!m.Success || m.Groups["major"].Value != major.ToString(System.Globalization.CultureInfo.InvariantCulture)) continue;
                bool msi = false;
                foreach (var f in Json.List(o, "files")) if (string.Equals(f as string, "win-" + tag + "-msi", StringComparison.Ordinal)) msi = true;
                if (!msi) continue;
                string v = m.Groups["v"].Value;
                if (best != null && !VersionUtil.IsNewer(v, best.Version)) continue;
                string lts = Json.Str(o, "lts");
                best = new NodeRelease
                {
                    Version = v,
                    FileName = "node-v" + v + "-" + tag + ".msi",
                    Url = "https://nodejs.org/dist/v" + v + "/node-v" + v + "-" + tag + ".msi",
                    ShasumsUrl = "https://nodejs.org/dist/v" + v + "/SHASUMS256.txt",
                    Lts = lts == null || lts == "false" ? null : lts,
                    Security = Json.Str(o, "security") == "true"
                };
            }
            return best;
        }

        /// <summary>El SHA-256 de ese archivo en SHASUMS256.txt («hash  node-v24.18.0-x64.msi»); null si no está.</summary>
        public static string ParseShasums(string text, string fileName)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(fileName)) return null;
            foreach (string line in text.Split('\n'))
            {
                var m = Regex.Match(line.Trim(), @"^(?<h>[0-9a-fA-F]{64})\s+\*?(?<f>\S+)$");
                if (m.Success && m.Groups["f"].Value == fileName) return m.Groups["h"].Value.ToLowerInvariant();
            }
            return null;
        }

        /// <summary>¿Es el instalador oficial de esa versión? Por HTTPS de nodejs.org, en /dist/v{versión}/ y con su nombre.</summary>
        public static bool IsOfficialInstaller(string url, string version, string arch)
        {
            Uri u;
            if (string.IsNullOrEmpty(url) || string.IsNullOrEmpty(version) || !Uri.TryCreate(url, UriKind.Absolute, out u)) return false;
            if (u.Scheme != Uri.UriSchemeHttps || !u.IsDefaultPort || u.UserInfo.Length > 0 || u.Query.Length > 0 || u.Fragment.Length > 0) return false;
            if (!u.Host.Equals("nodejs.org", StringComparison.OrdinalIgnoreCase)) return false;
            return u.AbsolutePath == "/dist/v" + version + "/node-v" + version + "-" + ArchTag(arch) + ".msi";
        }
    }
}
