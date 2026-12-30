"""Устанавливает «Кнопку записи»: копирует её в локальную папку (не в облако OneDrive),
ставит в автозагрузку Windows и запускает.

Запуск:                      python install_autostart.py
Убрать из автозагрузки:      python install_autostart.py --remove
Только разложить файлы:      python install_autostart.py --target ПАПКА --no-autostart --no-launch

Куда ставится: %LOCALAPPDATA%\\Programs\\RecButton — эта папка не синхронизируется с облаком,
поэтому изменить программу «через OneDrive» нельзя. Здесь лежит только исходник.
ffmpeg берётся только один, проверенный: официальный пакет imageio-ffmpeg с PyPI, отпечатки пакета
и самого ffmpeg.exe записаны ниже. Другой файл установщик не примет.
Рядом с программой кладётся своя копия ffmpeg.exe и её отпечаток SHA-256 (ffmpeg.pin):
кнопка сверяет его при запуске и держит файл закрытым от изменений, пока работает.
После правок исходника запусти этот установщик ещё раз.
"""
import base64
import ctypes
import hashlib
import importlib.util
import json
import os
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
FILES = ["rec_button.pyw", "wasapi_audio.py"]
DEFAULT_TARGET = Path(os.environ["LOCALAPPDATA"]) / "Programs" / "RecButton"
PYW = Path(sys.executable).with_name("pythonw.exe")
NAME = "Кнопка записи экрана.lnk"

FFMPEG_PACKAGE = "imageio-ffmpeg==0.8.2"  # внутри ffmpeg 9.0.2
FFMPEG_WHEEL_SHA256 = "c5d528e1daa9c17c71d7a600c31e1a0983ca739a20dd014159b2b7431b0b1ea7"  # win_amd64, PyPI
FFMPEG_EXE_SHA256 = "3256173f3f8bffd7df12227c68adf68025edb1832273a9530688a7bb1ed8edec"


def _system_dir() -> str:
    buf = ctypes.create_unicode_buffer(260)
    ctypes.windll.kernel32.GetSystemDirectoryW(buf, 260)
    return buf.value or r"C:\Windows\System32"


POWERSHELL = os.path.join(_system_dir(), "WindowsPowerShell", "v1.0", "powershell.exe")  # полный путь

# Пути передаём через переменные окружения — так они не попадают в текст скрипта.
# WScript.Shell пишет ярлык в ANSI (русские буквы ломаются), поэтому он создаёт только «болванку»
# с латинским именем, а путь с русскими буквами вписывает Shell.Application, который работает в Unicode.
PS_INSTALL = r"""
$ErrorActionPreference = 'Stop'
$startup = [Environment]::GetFolderPath('Startup')
$tmpName = 'rec_button_tmp.lnk'
$tmp = Join-Path $startup $tmpName
$final = Join-Path $startup $env:RB_NAME
$l = (New-Object -ComObject WScript.Shell).CreateShortcut($tmp)
$l.TargetPath = $env:RB_PYW
$l.Save()
$k = (New-Object -ComObject Shell.Application).NameSpace($startup).ParseName($tmpName).GetLink
$k.Arguments = '-I "' + $env:RB_APP + '"'
$k.WorkingDirectory = $env:RB_DIR
$k.Description = 'Кнопка записи экрана'
$k.Save()
if (Test-Path -LiteralPath $final) { Remove-Item -LiteralPath $final }
Rename-Item -LiteralPath $tmp -NewName $env:RB_NAME
$check = (New-Object -ComObject Shell.Application).NameSpace($startup).ParseName($env:RB_NAME).GetLink
'Автозагрузка: ' + $final
'  запускает: ' + $check.Path + ' ' + $check.Arguments
"""

PS_REMOVE = r"""
$f = Join-Path ([Environment]::GetFolderPath('Startup')) $env:RB_NAME
if (Test-Path -LiteralPath $f) { Remove-Item -LiteralPath $f; 'Убрано из автозагрузки: ' + $f } else { 'В автозагрузке не было: ' + $f }
"""

# Останавливает запущенную кнопку, но не трогает её, если сейчас идёт запись.
PS_STOP = r"""
$ps = @(Get-CimInstance Win32_Process -Filter "Name='pythonw.exe'" | Where-Object { $_.CommandLine -like '*rec_button.pyw*' })
foreach ($p in $ps) {
  $kids = @(Get-CimInstance Win32_Process -Filter "ParentProcessId=$($p.ProcessId)" | Where-Object { $_.Name -like 'ffmpeg*' })
  if ($kids.Count -gt 0) { 'RECORDING'; exit }
}
foreach ($p in $ps) { Stop-Process -Id $p.ProcessId -Force; 'STOPPED ' + $p.ProcessId }
"""


def powershell(script: str, **env_extra) -> str:
    env = dict(os.environ, RB_NAME=NAME, RB_PYW=str(PYW), **env_extra)
    script = "[Console]::OutputEncoding = [Text.Encoding]::UTF8\n" + script
    enc = base64.b64encode(script.encode("utf-16-le")).decode("ascii")
    r = subprocess.run([POWERSHELL, "-NoProfile", "-NonInteractive", "-EncodedCommand", enc],
                       env=env, capture_output=True)
    if r.returncode != 0:
        raise SystemExit("Ошибка PowerShell:\n" + r.stderr.decode("utf-8", "replace"))
    return r.stdout.decode("utf-8", "replace").strip()


def sha256(path: Path) -> str:
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def genuine(path: Path) -> bool:
    return path.is_file() and sha256(path) == FFMPEG_EXE_SHA256


def install_ffmpeg(dst: Path):
    """Кладёт в dst проверенный ffmpeg.exe: уже стоящий, из установленного пакета или свежескачанный."""
    if genuine(dst):
        return "уже установлен"
    spec = importlib.util.find_spec("imageio_ffmpeg")  # сам пакет не запускаем, только берём файл
    for folder in (spec.submodule_search_locations if spec else ()):
        for exe in Path(folder, "binaries").glob("ffmpeg-win*.exe"):
            if genuine(exe):
                shutil.copy2(exe, dst)
                return str(exe)
    print("Скачиваю ffmpeg с pypi.org (37 МБ)…")
    with tempfile.TemporaryDirectory() as tmp:
        req = Path(tmp, "requirements.txt")
        req.write_text(f"{FFMPEG_PACKAGE} --hash=sha256:{FFMPEG_WHEEL_SHA256}\n", encoding="ascii")
        r = subprocess.run([sys.executable, "-m", "pip", "install", "-q", "--disable-pip-version-check", "--no-deps",
                            "--only-binary", ":all:", "--require-hashes", "--target", str(Path(tmp, "pkg")),
                            "-r", str(req)])
        found = [p for p in Path(tmp, "pkg").rglob("ffmpeg-win*.exe") if genuine(p)]
        if r.returncode or not found:
            raise SystemExit("Не удалось получить проверенный ffmpeg. Нужны интернет и 64-разрядный Python (x64).")
        shutil.copy2(found[0], dst)
    return FFMPEG_PACKAGE


def install_files(target: Path, migrate_settings: bool):
    target.mkdir(parents=True, exist_ok=True)
    for name in FILES:
        shutil.copy2(HERE / name, target / name)
    shutil.rmtree(target / "__pycache__", ignore_errors=True)

    dst = target / "ffmpeg.exe"
    source = install_ffmpeg(dst)
    if not genuine(dst):
        raise SystemExit("ffmpeg.exe не прошёл проверку отпечатка — установка остановлена.")
    (target / "ffmpeg.pin").write_text(json.dumps({"sha256": FFMPEG_EXE_SHA256, "source": FFMPEG_PACKAGE}, indent=2),
                                       encoding="utf-8")

    src_cfg, dst_cfg = HERE / "settings.json", target / "settings.json"
    if src_cfg.exists():
        if not dst_cfg.exists():
            shutil.copy2(src_cfg, dst_cfg)
        if migrate_settings:
            src_cfg.unlink()  # настройки теперь живут рядом с установленной программой
    shutil.rmtree(HERE / "__pycache__", ignore_errors=True)
    return source


def main():
    args = sys.argv[1:]
    if "--remove" in args:
        print(powershell(PS_REMOVE))
        return
    if not PYW.exists():
        raise SystemExit(f"Не найден {PYW}")
    target = Path(args[args.index("--target") + 1]).resolve() if "--target" in args else DEFAULT_TARGET
    real_install = target == DEFAULT_TARGET

    if "--no-launch" not in args:
        res = powershell(PS_STOP)
        if "RECORDING" in res:
            raise SystemExit("Сейчас идёт запись. Останови её и запусти установку ещё раз.")
        if res:
            print("Остановлена старая кнопка:", res.replace("STOPPED", "").strip())

    source = install_files(target, migrate_settings=real_install)
    print("Установлено в:", target)
    print("ffmpeg проверен:", source)

    if "--no-autostart" not in args:
        print(powershell(PS_INSTALL, RB_APP=str(target / "rec_button.pyw"), RB_DIR=str(target)))
    if "--no-launch" not in args:
        subprocess.Popen([str(PYW), "-I", str(target / "rec_button.pyw")], cwd=str(target),
                         creationflags=0x00000008 | 0x00000200)  # DETACHED_PROCESS | CREATE_NEW_PROCESS_GROUP
        print("Кнопка запущена.")


if __name__ == "__main__":
    main()
