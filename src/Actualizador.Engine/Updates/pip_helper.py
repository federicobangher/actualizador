# Actualizador 2.0.73: ayudante para los paquetes de Python (pip). Lo ejecuta Actualizador con cada Python del equipo:
#   python -I pip_helper.py buscar <salida.json>
#   python -I pip_helper.py instalar <salida.json> <paquete> <version-nueva> <version-actual>
# Sólo usa la biblioteca de Python y el «packaging» que trae pip. Escribe el resultado en <salida.json> (también si falla).
#
# buscar: los paquetes instalados (importlib.metadata) y, de PyPI (https://pypi.org, la fuente oficial), la última versión de cada
#   uno. Para cada paquete con una versión más nueva se elige la MÁS NUEVA QUE NO ROMPA NADA: que cumpla lo que piden los demás
#   paquetes instalados (p. ej. «tensorflow» pide protobuf<6: se ofrece la 5.29.x, no la 6), que acepte esta versión de Python y que
#   tenga un paquete listo (wheel) para este equipo. No se ofrecen versiones preliminares ni retiradas (yanked).
# instalar: pip install paquete==version; después «pip check»: si quedó algo roto que antes no lo estaba, se vuelven a poner las
#   versiones de antes de todo lo que cambió.
import json
import os
import sys


def canon(name):
    import re
    return re.sub(r"[-_.]+", "-", (name or "").strip()).lower()


def packaging():
    from pip._vendor.packaging.version import Version, InvalidVersion
    from pip._vendor.packaging.requirements import Requirement
    from pip._vendor.packaging.specifiers import SpecifierSet
    from pip._vendor.packaging.utils import parse_wheel_filename
    from pip._vendor.packaging.tags import sys_tags
    return Version, InvalidVersion, Requirement, SpecifierSet, parse_wheel_filename, sys_tags


def installed():
    from importlib import metadata as md
    result = {}
    for d in md.distributions():
        try:
            name = d.metadata["Name"]
        except Exception:
            name = None
        if not name:
            continue
        key = canon(name)
        if key in result:
            continue
        installer, editable, local, compiled = "", False, False, False
        try:
            installer = (d.read_text("INSTALLER") or "").strip()
        except Exception:
            pass
        try:
            direct = d.read_text("direct_url.json")
            if direct:
                info = json.loads(direct)
                editable = bool((info.get("dir_info") or {}).get("editable"))
                local = str(info.get("url", "")).startswith("file:")
        except Exception:
            pass
        try:
            compiled = any(str(f).lower().endswith((".pyd", ".dll", ".so")) for f in (d.files or []))
        except Exception:
            pass
        # 2.0.73: la carpeta donde está (site-packages). Python 3.15 y 3.15t (la «free-threaded») comparten la misma: el paquete es uno
        # solo, y Actualizador no lo muestra dos veces.
        where = ""
        try:
            where = os.path.normcase(os.path.abspath(str(d.locate_file(""))))
        except Exception:
            pass
        result[key] = {"name": name, "version": d.version, "installer": installer, "editable": editable, "local": local,
                       "compiled": compiled, "requires": list(d.requires or []), "where": where}
    return result


def fetch(name):
    import gzip
    import urllib.request
    import urllib.parse
    import urllib.error
    url = "https://pypi.org/pypi/%s/json" % urllib.parse.quote(name)
    req = urllib.request.Request(url, headers={"Accept": "application/json", "Accept-Encoding": "gzip", "User-Agent": "Actualizador (pip_helper)"})
    try:
        with urllib.request.urlopen(req, timeout=25) as r:
            data = r.read()
            if (r.headers.get("Content-Encoding") or "").lower() == "gzip":
                data = gzip.decompress(data)
    except urllib.error.HTTPError as e:
        if e.code == 404:
            return None          # no está en PyPI (privado o local)
        raise
    return json.loads(data.decode("utf-8"))


def buscar():
    Version, InvalidVersion, Requirement, SpecifierSet, parse_wheel_filename, sys_tags = packaging()
    pyver = "%d.%d.%d" % sys.version_info[:3]
    tags = set(sys_tags())
    pkgs = installed()
    # Lo que piden los paquetes instalados de los demás (sin los «extras», que no se sabe si se pidieron).
    wants = {}
    for key, p in pkgs.items():
        for line in p["requires"]:
            try:
                r = Requirement(line)
            except Exception:
                continue
            if r.marker is not None:
                try:
                    if not r.marker.evaluate({"extra": ""}):
                        continue
                except Exception:
                    continue
            if not str(r.specifier):
                continue
            target = canon(r.name)
            if target == key:
                continue
            wants.setdefault(target, []).append((p["name"] + " " + p["version"], r.specifier))

    def wheel_ok(filename):
        try:
            return bool(parse_wheel_filename(filename)[3] & tags)
        except Exception:
            return False

    def python_ok(spec):
        if not spec:
            return True
        try:
            return SpecifierSet(spec).contains(pyver, prereleases=True)
        except Exception:
            return False

    def evaluate(key, p, info):
        try:
            current = Version(p["version"])
        except InvalidVersion:
            return None
        candidates = []
        for v, files in (info.get("releases") or {}).items():
            try:
                version = Version(v)
            except InvalidVersion:
                continue
            if version <= current or (version.is_prerelease and not current.is_prerelease):
                continue
            files = [f for f in files or [] if not f.get("yanked") and python_ok(f.get("requires_python"))]
            ready = [f for f in files if str(f.get("filename", "")).endswith(".whl") and wheel_ok(f["filename"])]
            source = [f for f in files if f.get("packagetype") == "sdist"]
            if ready or (source and not p["compiled"]):
                candidates.append(version)
        if not candidates:
            return None
        candidates.sort(reverse=True)
        latest, target, blockers = candidates[0], None, []
        for version in candidates:
            bad = [(by, spec) for by, spec in wants.get(key, []) if not spec.contains(version, prereleases=True)]
            if not bad:
                target = version
                break
            if version == latest:
                blockers = ["%s pide %s%s" % (by, p["name"], spec) for by, spec in bad][:3]
        return {"name": p["name"], "installed": p["version"], "latest": str(latest), "target": str(target) if target else None, "blockers": blockers,
                "where": p["where"]}

    rows, errors, skipped = [], [], []
    todo = []
    for key, p in sorted(pkgs.items()):
        if p["editable"] or p["local"]:
            skipped.append(p["name"] + " (instalado desde una carpeta)")
        elif p["installer"] and p["installer"].lower() not in ("pip", "uv", "pipenv", "poetry", "pdm"):
            skipped.append(p["name"] + " (lo instaló " + p["installer"] + ")")
        else:
            todo.append((key, p))
    from concurrent.futures import ThreadPoolExecutor

    def one(item):
        key, p = item
        try:
            info = fetch(p["name"])
            return None if info is None else evaluate(key, p, info)
        except Exception as e:
            errors.append("%s: %s" % (p["name"], e))
            return None

    with ThreadPoolExecutor(max_workers=8) as pool:
        for row in pool.map(one, todo):
            if row:
                rows.append(row)
    pip_version = None
    try:
        import pip
        pip_version = pip.__version__
    except Exception:
        pass
    return {"python": pyver, "pip": pip_version, "checked": len(todo), "rows": rows, "errors": errors[:20], "skipped": skipped[:50]}


def child_flags():
    return ["-I"] if sys.flags.isolated else ["-E"]


def run_pip(args, timeout):
    import subprocess
    p = subprocess.run([sys.executable] + child_flags() + ["-m", "pip"] + args, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                       timeout=timeout, encoding="utf-8", errors="replace")
    return p.returncode, p.stdout or ""


def versions_now():
    import subprocess
    code = "import json,importlib.metadata as m;print(json.dumps({d.metadata['Name']:d.version for d in m.distributions() if d.metadata['Name']}))"
    p = subprocess.run([sys.executable] + child_flags() + ["-c", code], stdout=subprocess.PIPE, stderr=subprocess.DEVNULL,
                       timeout=120, encoding="utf-8", errors="replace")
    try:
        return {canon(k): (k, v) for k, v in json.loads(p.stdout.strip().splitlines()[-1]).items()}
    except Exception:
        return {}


def broken():
    code, out = run_pip(["check", "--disable-pip-version-check"], 300)
    return set(l.strip() for l in out.splitlines() if l.strip() and "No broken requirements" not in l)


def instalar(name, new, old):
    common = ["--disable-pip-version-check", "--no-input"]
    before_broken = broken()
    before = versions_now()
    code, out = run_pip(["install"] + common + ["--upgrade-strategy", "only-if-needed", "%s==%s" % (name, new)], 1800)
    if code != 0:
        return {"ok": False, "error": "\n".join(out.strip().splitlines()[-6:])}
    new_broken = sorted(broken() - before_broken)
    if new_broken:
        after = versions_now()
        back = ["%s==%s" % before[k] for k in before if k in after and after[k][1] != before[k][1]]
        if not back:
            back = ["%s==%s" % (name, old)]
        run_pip(["install"] + common + ["--no-deps"] + back, 1800)
        return {"ok": False, "rolledBack": True, "restored": back[:10], "conflicts": new_broken[:5]}
    now = versions_now().get(canon(name))
    return {"ok": True, "version": now[1] if now else None}


def main():
    out = sys.argv[2] if len(sys.argv) > 2 else None
    try:
        mode = sys.argv[1]
        if mode == "buscar":
            result = buscar()
        elif mode == "instalar":
            result = instalar(sys.argv[3], sys.argv[4], sys.argv[5])
        else:
            result = {"error": "modo desconocido"}
    except BaseException as e:
        result = {"error": "%s: %s" % (type(e).__name__, e)}
    text = json.dumps(result, ensure_ascii=False)
    if out:
        with open(out, "w", encoding="utf-8") as f:
            f.write(text)
    else:
        print(text)


if __name__ == "__main__":
    main()
