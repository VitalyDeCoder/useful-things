"""Кнопка записи экрана со звуком и снимка экрана.

Тёмная кнопка в углу экрана, всегда поверх окон: слева фотоаппарат, справа красная точка записи.
  • фотоаппарат или Ctrl+Alt+S — снимок экрана: файл PNG + сразу в буфере обмена (вставить — Ctrl+V);
                           работает и во время записи, запись при этом не прерывается
  • красная точка или Ctrl+Alt+R — запись пошла (кнопка превращается в таймер)
  • ещё раз              — запись остановлена, видео сохранено
  • перетащить           — передвинуть кнопку
  • правый клик          — меню (звук, микрофон, папка с видео, 30/60 кадров, выход)

Горячая клавиша работает всегда, даже когда плеер на весь экран закрывает кнопку.
Звук: всё, что играет в компьютере (+ микрофон, если включить в меню «Микрофон»: встроенный,
Bluetooth, USB — любой подключённый). Значок микрофона на таймере зеленеет, когда микрофон слышит звук.
Видео: «Видео\\Записи экрана\\Запись ГГГГ-ММ-ДД ЧЧ-ММ-СС.mp4» (на диске, не в облаке),
снимки там же: «Снимок ГГГГ-ММ-ДД ЧЧ-ММ-СС.png»; на рабочем столе — ярлык «Записи экрана».
Сама кнопка ни в видео, ни в снимок не попадает.
"""
import os
import sys

# Защита от подложенных модулей: не искать их в папке программы раньше стандартных.
_HERE = os.path.normcase(os.path.dirname(os.path.abspath(__file__)))
sys.path[:] = [p for p in sys.path if os.path.normcase(os.path.abspath(p or os.getcwd())) != _HERE]
sys.dont_write_bytecode = True

import collections  # noqa: E402
import ctypes  # noqa: E402
import ctypes.wintypes as wt  # noqa: E402
import hashlib  # noqa: E402
import importlib.util  # noqa: E402
import io  # noqa: E402
import json  # noqa: E402
import math  # noqa: E402
import re  # noqa: E402
import shutil  # noqa: E402
import struct  # noqa: E402
import subprocess  # noqa: E402
import threading
import time
import tkinter as tk
import tkinter.font as tkfont
import wave
import winsound
from datetime import datetime
from pathlib import Path
from tkinter import messagebox

APP_DIR = Path(__file__).resolve().parent
# Модуль звука грузим строго по полному пути из папки программы.
_spec = importlib.util.spec_from_file_location("wasapi_audio", APP_DIR / "wasapi_audio.py")
wasapi_audio = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(wasapi_audio)
AudioCapture = wasapi_audio.AudioCapture

FFMPEG_PATH = APP_DIR / "ffmpeg.exe"   # своя копия ffmpeg, кладёт установщик
PIN_PATH = APP_DIR / "ffmpeg.pin"      # её отпечаток SHA-256, записывает установщик
CONFIG_PATH = APP_DIR / "settings.json"
LOG_PATH = Path(os.environ.get("TEMP", str(APP_DIR))) / "rec_button_ffmpeg.log"
LEAD = 1.2         # столько после клика в файл точно не попадёт: ещё звучит сигнал старта
WARM_LIMIT = 20    # дольше этого разгона видеокарты не ждём — показываем таймер как есть
GAP = 0.15         # перерыв между кадрами длиннее — видеокарта ещё не разогналась
# пока идёт разгон — опорный кадр каждые полсекунды: с любого из них файл можно начать без перекодирования
KEYFRAMES = "expr:if(lt(t,30),if(isnan(prev_forced_t),1,gte(t,prev_forced_t+0.5)),0)"

user32 = ctypes.WinDLL("user32", use_last_error=True)
kernel32 = ctypes.WinDLL("kernel32", use_last_error=True)
gdi32 = ctypes.WinDLL("gdi32")
gdiplus = ctypes.WinDLL("gdiplus")

# ---------- только одна кнопка одновременно ----------
_mutex = kernel32.CreateMutexW(None, False, "Local\\RecButtonSingleInstance")
if ctypes.get_last_error() == 183:  # ERROR_ALREADY_EXISTS
    sys.exit(0)

# ---------- чёткая картинка на экране с масштабом 200% ----------
try:
    user32.SetProcessDpiAwarenessContext(ctypes.c_void_p(-4))  # per-monitor v2
except Exception:
    try:
        ctypes.windll.shcore.SetProcessDpiAwareness(2)
    except Exception:
        pass

user32.GetAncestor.argtypes = [wt.HWND, wt.UINT]
user32.GetAncestor.restype = wt.HWND
user32.GetWindowLongPtrW.argtypes = [wt.HWND, ctypes.c_int]
user32.GetWindowLongPtrW.restype = ctypes.c_ssize_t
user32.SetWindowLongPtrW.argtypes = [wt.HWND, ctypes.c_int, ctypes.c_ssize_t]
user32.SetWindowLongPtrW.restype = ctypes.c_ssize_t
user32.SetWindowPos.argtypes = [wt.HWND, wt.HWND, ctypes.c_int, ctypes.c_int, ctypes.c_int, ctypes.c_int, wt.UINT]
user32.SetWindowDisplayAffinity.argtypes = [wt.HWND, wt.DWORD]
user32.SetForegroundWindow.argtypes = [wt.HWND]
user32.RegisterHotKey.argtypes = [wt.HWND, ctypes.c_int, wt.UINT, wt.UINT]
user32.GetMessageW.argtypes = [ctypes.POINTER(wt.MSG), wt.HWND, wt.UINT, wt.UINT]
kernel32.CreateFileW.argtypes = [wt.LPCWSTR, wt.DWORD, wt.DWORD, ctypes.c_void_p, wt.DWORD, wt.DWORD, wt.HANDLE]
kernel32.CreateFileW.restype = wt.HANDLE
kernel32.GetWindowsDirectoryW.argtypes = [wt.LPWSTR, wt.UINT]
kernel32.CloseHandle.argtypes = [wt.HANDLE]
# для снимка экрана
user32.MonitorFromWindow.argtypes = [wt.HWND, wt.DWORD]
user32.MonitorFromWindow.restype = wt.HANDLE
user32.GetMonitorInfoW.argtypes = [wt.HANDLE, ctypes.c_void_p]
user32.GetDC.argtypes = [wt.HWND]
user32.GetDC.restype = wt.HDC
user32.ReleaseDC.argtypes = [wt.HWND, wt.HDC]
user32.OpenClipboard.argtypes = [wt.HWND]
user32.SetClipboardData.argtypes = [wt.UINT, wt.HANDLE]
user32.SetClipboardData.restype = wt.HANDLE
user32.RegisterClipboardFormatW.argtypes = [wt.LPCWSTR]
gdi32.CreateCompatibleDC.argtypes = [wt.HDC]
gdi32.CreateCompatibleDC.restype = wt.HDC
gdi32.CreateCompatibleBitmap.argtypes = [wt.HDC, ctypes.c_int, ctypes.c_int]
gdi32.CreateCompatibleBitmap.restype = wt.HBITMAP
gdi32.SelectObject.argtypes = [wt.HDC, wt.HGDIOBJ]
gdi32.SelectObject.restype = wt.HGDIOBJ
gdi32.BitBlt.argtypes = [wt.HDC] + [ctypes.c_int] * 4 + [wt.HDC, ctypes.c_int, ctypes.c_int, wt.DWORD]
gdi32.DeleteDC.argtypes = [wt.HDC]
gdi32.DeleteObject.argtypes = [wt.HGDIOBJ]
kernel32.GlobalAlloc.argtypes = [wt.UINT, ctypes.c_size_t]
kernel32.GlobalAlloc.restype = wt.HGLOBAL
kernel32.GlobalLock.argtypes = [wt.HGLOBAL]
kernel32.GlobalLock.restype = ctypes.c_void_p
kernel32.GlobalUnlock.argtypes = [wt.HGLOBAL]
kernel32.GlobalFree.argtypes = [wt.HGLOBAL]
gdiplus.GdiplusStartup.argtypes = [ctypes.POINTER(ctypes.c_size_t), ctypes.c_void_p, ctypes.c_void_p]
gdiplus.GdipCreateBitmapFromHBITMAP.argtypes = [wt.HBITMAP, wt.HANDLE, ctypes.POINTER(ctypes.c_void_p)]
gdiplus.GdipSaveImageToFile.argtypes = [ctypes.c_void_p, wt.LPCWSTR, ctypes.c_void_p, ctypes.c_void_p]
gdiplus.GdipDisposeImage.argtypes = [ctypes.c_void_p]

GWL_EXSTYLE = -20
WS_EX_TOOLWINDOW = 0x00000080
WS_EX_NOACTIVATE = 0x08000000
WDA_NONE, WDA_EXCLUDEFROMCAPTURE = 0x0, 0x11
HWND_TOPMOST = wt.HWND(-1)
SWP_NOSIZE, SWP_NOMOVE, SWP_NOACTIVATE = 0x1, 0x2, 0x10
CREATE_NO_WINDOW = 0x08000000
WM_HOTKEY = 0x0312
MOD_KEYS = {"alt": 0x1, "ctrl": 0x2, "control": 0x2, "shift": 0x4, "win": 0x8}
MOD_NOREPEAT = 0x4000

# ---------- цвета ----------
KEY = "#ff00fe"          # «прозрачный» цвет окна
BG = "#1c1c21"
BG_HOVER = "#2a2a31"
BORDER = "#3d3d46"
RED = "#ef4444"
RED_DIM = "#8f2a2a"
TEXT = "#f3f3f5"
MUTED = "#a1a1aa"
GREEN = "#22c55e"
WARN = "#f59e0b"


def videos_folder() -> Path:
    """Системная папка «Видео» на этом компьютере (не в облаке)."""
    try:
        class GUID(ctypes.Structure):
            _fields_ = [("a", wt.DWORD), ("b", wt.WORD), ("c", wt.WORD), ("d", ctypes.c_ubyte * 8)]
        fid = GUID(0x18989B1D, 0x99B5, 0x455B, (ctypes.c_ubyte * 8)(0x84, 0x1C, 0xAB, 0x7C, 0x74, 0xE4, 0xDD, 0xFC))
        p = ctypes.c_wchar_p()
        if ctypes.windll.shell32.SHGetKnownFolderPath(ctypes.byref(fid), 0, None, ctypes.byref(p)) == 0:
            path = Path(p.value)
            ctypes.windll.ole32.CoTaskMemFree(p)
            if "onedrive" not in str(path).lower():
                return path
    except Exception:
        pass
    return Path.home() / "Videos"


DEFAULTS = {
    "fps": 30,                       # 30 или 60 кадров в секунду
    "quality": 20,                   # меньше = качественнее и тяжелее (18–26)
    "monitor": 0,                    # номер монитора для записи
    "folder": str(videos_folder() / "Записи экрана"),  # на диске, не в OneDrive; ярлык — на рабочем столе
    "hide_button_in_video": True,    # не показывать саму кнопку на видео
    "system_audio": True,            # записывать звук компьютера
    "microphone": False,             # записывать микрофон
    "mic_id": "",                    # какой именно; пусто — микрофон Windows по умолчанию
    "mic_name": "",                  # его имя, чтобы показать в меню, даже когда он отключён
    "audio_bitrate": "320k",
    "sound_cue": True,               # короткий сигнал при старте/стопе (в запись не попадает)
    "hotkey": "Ctrl+Alt+R",
    "shot_hotkey": "Ctrl+Alt+S",     # снимок экрана
    "min_free_gb": 5,                # не начинать/остановить запись, если на диске меньше
    "right": None,                   # позиция кнопки (запоминается)
    "top": None,
}


def valid(key, v) -> bool:
    """Годится ли значение из settings.json. Файл могли поправить руками или испортить."""
    number = isinstance(v, (int, float)) and not isinstance(v, bool) and math.isfinite(v)
    if isinstance(DEFAULTS[key], bool):
        return isinstance(v, bool)
    if key in ("right", "top"):
        return v is None or (number and abs(v) < 100000)
    limits = {"fps": (1, 120), "quality": (1, 51), "monitor": (0, 15), "min_free_gb": (0, 100000)}
    if key in limits:
        return number and limits[key][0] <= v <= limits[key][1]
    if not isinstance(v, str):
        return False
    if key == "audio_bitrate":
        return bool(re.fullmatch(r"[1-9]\d{1,2}k", v))
    if key == "mic_id":
        return v == "" or bool(re.fullmatch(r"\{0\.0\.1\.[0-9a-fA-F]{8}\}\.\{[0-9a-fA-F-]{36}\}", v))
    if key == "folder":
        return os.path.isabs(v) and "\0" not in v
    return len(v) < 300


def load_config() -> dict:
    cfg = dict(DEFAULTS)
    try:
        saved = json.loads(CONFIG_PATH.read_text(encoding="utf-8"))
        cfg.update({k: v for k, v in saved.items() if k in DEFAULTS and valid(k, v)})
    except Exception:
        pass
    return cfg


def save_config(cfg: dict) -> None:
    try:
        CONFIG_PATH.write_text(json.dumps(cfg, ensure_ascii=False, indent=2), encoding="utf-8")
    except Exception:
        pass


def windows_dir() -> str:
    buf = ctypes.create_unicode_buffer(260)
    kernel32.GetWindowsDirectoryW(buf, 260)
    return buf.value or r"C:\Windows"


EXPLORER = os.path.join(windows_dir(), "explorer.exe")  # полный путь: не подхватить чужой explorer.exe


def lock_and_verify_ffmpeg():
    """Открывает ffmpeg.exe так, что пока кнопка работает, файл нельзя изменить или подменить,
    и сверяет его SHA-256 с отпечатком от установщика. Возвращает (handle, None) или (None, ошибка)."""
    try:
        expected = json.loads(PIN_PATH.read_text(encoding="utf-8"))["sha256"].lower()
    except Exception:
        return None, "Нет отпечатка ffmpeg.\nЗапусти install_autostart.py ещё раз."
    h = kernel32.CreateFileW(str(FFMPEG_PATH), 0x80000000, 0x1, None, 3, 0, None)  # GENERIC_READ, SHARE_READ
    if h is None or h == ctypes.c_void_p(-1).value:
        return None, f"Не удалось открыть {FFMPEG_PATH}"
    sha = hashlib.sha256()
    with open(FFMPEG_PATH, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            sha.update(chunk)
    if sha.hexdigest() != expected:
        kernel32.CloseHandle(h)
        return None, "ffmpeg.exe изменён — отпечаток не совпадает.\nЗапись отключена."
    return h, None


def free_gb(folder: Path) -> float:
    p = folder
    while not p.exists() and p.parent != p:
        p = p.parent
    return shutil.disk_usage(p).free / 2**30


def parse_hotkey(text: str):
    mods, vk = 0, None
    for part in (p.strip().lower() for p in text.split("+")):
        if part in MOD_KEYS:
            mods |= MOD_KEYS[part]
        elif len(part) == 1 and part.isalnum():
            vk = ord(part.upper())
        elif part.startswith("f") and part[1:].isdigit() and 1 <= int(part[1:]) <= 24:
            vk = 0x6F + int(part[1:])
    return mods, vk


def make_cue(freqs, part=0.085, vol=0.16) -> bytes:
    """Короткий мягкий сигнал (WAV в памяти)."""
    rate, out = 48000, bytearray()
    n = int(part * rate)
    for f in freqs:
        for i in range(n):
            env = math.sin(math.pi * i / n) ** 2
            out += struct.pack("<h", int(32767 * vol * env * math.sin(2 * math.pi * f * i / rate)))
    buf = io.BytesIO()
    with wave.open(buf, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(rate)
        w.writeframes(bytes(out))
    return buf.getvalue()


CUE_START = make_cue((660, 990))
CUE_STOP = make_cue((990, 660))


def play_cue(data: bytes):
    threading.Thread(target=winsound.PlaySound, args=(data, winsound.SND_MEMORY), daemon=True).start()


# ---------- снимок экрана ----------
CUE_SHOT = make_cue((1320,), part=0.06)


class MonitorInfo(ctypes.Structure):
    _fields_ = [("size", wt.DWORD), ("monitor", wt.RECT), ("work", wt.RECT), ("flags", wt.DWORD)]


class GdiplusInput(ctypes.Structure):
    _fields_ = [("version", ctypes.c_uint32), ("callback", ctypes.c_void_p),
                ("no_thread", wt.BOOL), ("no_codecs", wt.BOOL)]


_gdiplus_token = ctypes.c_size_t()
gdiplus.GdiplusStartup(ctypes.byref(_gdiplus_token), ctypes.byref(GdiplusInput(1, None, False, False)), None)
PNG_ENCODER = (ctypes.c_ubyte * 16).from_buffer_copy(   # {557CF406-1A04-11D3-9A73-0000F81EF32E}
    struct.pack("<LHH8B", 0x557CF406, 0x1A04, 0x11D3, 0x9A, 0x73, 0x00, 0x00, 0xF8, 0x1E, 0xF3, 0x2E))


def grab_monitor(hwnd):
    """Картинка монитора, на котором стоит кнопка (HBITMAP), или None."""
    mi = MonitorInfo()
    mi.size = ctypes.sizeof(mi)
    if not user32.GetMonitorInfoW(user32.MonitorFromWindow(hwnd, 2), ctypes.byref(mi)):  # 2 = ближайший монитор
        return None
    r = mi.monitor
    w, h = r.right - r.left, r.bottom - r.top
    screen = user32.GetDC(None)
    mem = gdi32.CreateCompatibleDC(screen)
    bmp = gdi32.CreateCompatibleBitmap(screen, w, h)
    ok = False
    if mem and bmp:
        old = gdi32.SelectObject(mem, bmp)
        ok = bool(gdi32.BitBlt(mem, 0, 0, w, h, screen, r.left, r.top, 0x00CC0020))  # SRCCOPY
        gdi32.SelectObject(mem, old)
    if mem:
        gdi32.DeleteDC(mem)
    user32.ReleaseDC(None, screen)
    if not ok and bmp:
        gdi32.DeleteObject(bmp)
    return bmp if ok else None


def save_png(bmp, path: Path):
    """Сохраняет картинку в PNG. Сначала под временным именем: недописанный снимок не останется под настоящим."""
    path.parent.mkdir(parents=True, exist_ok=True)
    part = path.with_name("~" + path.name + ".part")
    img = ctypes.c_void_p()
    if gdiplus.GdipCreateBitmapFromHBITMAP(bmp, None, ctypes.byref(img)):
        raise OSError("GDI+ не принял картинку")
    try:
        code = gdiplus.GdipSaveImageToFile(img, str(part), PNG_ENCODER, None)
    finally:
        gdiplus.GdipDisposeImage(img)
    try:
        if code:
            raise OSError(f"GDI+ не записал файл, код {code}")
        part.replace(path)
    except OSError:
        part.unlink(missing_ok=True)
        raise


def copy_to_clipboard(hwnd, bmp, png: bytes) -> bool:
    """Кладёт снимок в буфер обмена: как обычную картинку и как PNG (его берут браузеры и мессенджеры).
    При успехе картинкой владеет Windows, удалять её самим уже нельзя."""
    for _ in range(10):  # буфер может быть на миг занят другой программой
        if user32.OpenClipboard(hwnd):
            break
        time.sleep(0.02)
    else:
        return False
    try:
        user32.EmptyClipboard()
        if not user32.SetClipboardData(2, bmp):  # CF_BITMAP
            return False
        mem = kernel32.GlobalAlloc(0x2, len(png))  # GMEM_MOVEABLE
        if mem:
            ctypes.memmove(kernel32.GlobalLock(mem), png, len(png))
            kernel32.GlobalUnlock(mem)
            if not user32.SetClipboardData(user32.RegisterClipboardFormatW("PNG"), mem):
                kernel32.GlobalFree(mem)
        # на снимке могут быть личные данные: просим Windows не отправлять его в облачный буфер обмена
        flag = kernel32.GlobalAlloc(0x42, 4)  # GMEM_MOVEABLE | GMEM_ZEROINIT: число 0 — «нельзя»
        if flag and not user32.SetClipboardData(user32.RegisterClipboardFormatW("CanUploadToCloudClipboard"), flag):
            kernel32.GlobalFree(flag)
        return True
    finally:
        user32.CloseClipboard()


def pipelines(cfg: dict):
    """Способы записи видео по порядку: видеокарта Intel → процессор → старый GDI.
    Каждый: (название, входные аргументы, хвост цепочки фильтров, аргументы кодировщика)."""
    fps, q, mon = int(cfg["fps"]), int(cfg["quality"]), int(cfg["monitor"])
    dda = ["-f", "lavfi", "-i", f"ddagrab=output_idx={mon}:framerate={fps}"]
    gdi = ["-f", "gdigrab", "-framerate", str(fps), "-i", "desktop"]
    tags = ["-color_range", "tv", "-colorspace", "bt709", "-color_primaries", "bt709", "-color_trc", "bt709"]
    x264 = ["-c:v", "libx264", "-preset", "ultrafast", "-crf", str(q), "-forced-idr", "1"] + tags
    to_yuv = "scale=out_color_matrix=bt709:out_range=tv,format=yuv420p"
    qsv_chain = ("hwmap=derive_device=qsv,format=qsv,vpp_qsv=format=nv12:out_range=tv:"
                 "out_color_matrix=bt709:out_color_primaries=bt709:out_color_transfer=bt709")
    qsv = ["-c:v", "h264_qsv", "-preset", "veryfast", "-global_quality", str(q), "-forced_idr", "1"]
    return [
        # быстрый аппаратный блок кодирования — не мешает 3D-графике и успевает даже под нагрузкой
        ("видеокарта Intel (быстрый блок)", dda, qsv_chain, qsv + ["-low_power", "1"] + tags),
        ("видеокарта Intel", dda, qsv_chain, qsv + tags),
        ("процессор", dda, "hwdownload,format=bgra," + to_yuv, x264),
        ("GDI", gdi, to_yuv, x264),
    ]


class RecButton:
    def __init__(self):
        self.cfg = load_config()
        self.ffmpeg = str(FFMPEG_PATH)

        self.root = tk.Tk()
        self.root.withdraw()
        self.root.title("Кнопка записи")
        self.root.overrideredirect(True)
        self.root.configure(bg=KEY)
        self.root.attributes("-topmost", True)
        self.root.attributes("-transparentcolor", KEY)

        self.ffmpeg_lock, problem = lock_and_verify_ffmpeg()  # держим файл открытым до выхода
        if problem:
            messagebox.showerror("Кнопка записи", problem)
            sys.exit(1)

        dpi = user32.GetDpiForSystem() if hasattr(user32, "GetDpiForSystem") else 96
        self.s = dpi / 96
        self.h = round(46 * self.s)
        self.font = tkfont.Font(family="Segoe UI Semibold", size=-round(16 * self.s))
        self.font_small = tkfont.Font(family="Segoe UI Semibold", size=-round(14 * self.s))

        self.canvas = tk.Canvas(self.root, bg=KEY, highlightthickness=0, bd=0, cursor="hand2")
        self.canvas.pack(fill="both", expand=True)

        # состояние
        self.state = "idle"            # idle | recording | saving | saved | error
        self.hover = None              # None | "shot" | "rec" — над какой половиной мышь
        self.proc = None               # ffmpeg видео
        self.aproc = None              # ffmpeg звука
        self.mproc = None              # ffmpeg склейки после остановки
        self.vpart = self.apart = None
        self.phase = ""
        self.had_audio = self.audio_ok = False
        self.log = None
        self.path = None
        self.caps = []                 # активные захваты звука
        self.audio_warning = ""        # что сейчас не так со звуком — жёлтая надпись на таймере
        self.audio_failed = ""         # что не открылось при старте
        self.audio_dead = False        # ffmpeg звука завершился раньше времени
        self.mic_on = False            # микрофон действительно пишется → значок на таймере
        self.pipe_idx = 0
        self.good_idx = 0
        self.attempt = 0
        self.t0 = 0.0
        self.live = False              # видеокарта разогналась, запись идёт ровно → показываем таймер
        self.live_at = None            # на какой секунде от общего начала S это случилось
        self.pipe_t0 = 0.0
        self.stop_deadline = 0.0
        self.flash_until = 0.0
        self.message = ""
        self.quit_after_save = False
        self.press = None
        self.press_zone = "rec"
        self.cam_w = round(self.h * 0.88)  # левая часть кнопки — фотоаппарат
        self.width = self.cam_w + self.h
        self.hotkey_hits = collections.deque()
        self.hotkey_ok = self.shot_key_ok = None
        self.shot_thread = None        # пишет PNG, чтобы кнопка и запись не ждали
        self.shot_results = collections.deque()
        self.shot_path = None
        self.shot_flash = ""           # "ok" | "bad" — галочка или крестик вместо фотоаппарата
        self.shot_until = 0.0
        self.next_space_check = 0.0
        self.low_space = False

        self.right, self.top = self.initial_position()

        self.canvas.bind("<ButtonPress-1>", self.on_press)
        self.canvas.bind("<B1-Motion>", self.on_drag)
        self.canvas.bind("<ButtonRelease-1>", self.on_release)
        self.canvas.bind("<Button-3>", self.on_menu)
        self.canvas.bind("<Enter>", lambda e: self.set_hover(self.zone(e.x)))
        self.canvas.bind("<Motion>", lambda e: self.set_hover(self.zone(e.x)))
        self.canvas.bind("<Leave>", lambda e: self.set_hover(None))

        self.draw()
        self.root.deiconify()
        self.root.update_idletasks()
        self.hwnd = user32.GetAncestor(self.root.winfo_id(), 2)  # GA_ROOT
        ex = user32.GetWindowLongPtrW(self.hwnd, GWL_EXSTYLE)
        user32.SetWindowLongPtrW(self.hwnd, GWL_EXSTYLE, ex | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW)
        self.apply_capture_affinity()
        self.keep_on_top()
        threading.Thread(target=self.hotkey_loop, daemon=True).start()
        self.poll_hotkey()
        self.tick()

    # ---------- окно ----------
    def work_area(self):
        r = wt.RECT()
        user32.SystemParametersInfoW(0x30, 0, ctypes.byref(r), 0)  # SPI_GETWORKAREA
        return r

    def initial_position(self):
        right, top = self.cfg.get("right"), self.cfg.get("top")
        vx, vy = user32.GetSystemMetrics(76), user32.GetSystemMetrics(77)
        vw, vh = user32.GetSystemMetrics(78), user32.GetSystemMetrics(79)
        if right is not None and top is not None and vx + self.h <= right <= vx + vw and vy - self.h // 2 <= top <= vy + vh - self.h:
            return int(right), int(top)
        return self.corner_position()

    def corner_position(self):
        wa = self.work_area()
        m = round(18 * self.s)
        return wa.right - m, wa.bottom - m - self.h

    def place(self):
        x = max(user32.GetSystemMetrics(76), self.right - self.width)  # не уезжать за левый край
        self.root.geometry(f"{self.width}x{self.h}+{x}+{self.top}")

    def apply_capture_affinity(self):
        mode = WDA_EXCLUDEFROMCAPTURE if self.cfg.get("hide_button_in_video", True) else WDA_NONE
        user32.SetWindowDisplayAffinity(self.hwnd, mode)

    def keep_on_top(self):
        user32.SetWindowPos(self.hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE)
        self.root.after(2000, self.keep_on_top)

    # ---------- горячая клавиша ----------
    def hotkey_loop(self):
        self.hotkey_tid = kernel32.GetCurrentThreadId()
        def register(num, text):
            mods, vk = parse_hotkey(text)
            return bool(vk) and bool(user32.RegisterHotKey(None, num, mods | MOD_NOREPEAT, vk))
        self.hotkey_ok = register(1, self.cfg.get("hotkey", "Ctrl+Alt+R"))
        self.shot_key_ok = register(2, self.cfg.get("shot_hotkey", "Ctrl+Alt+S"))
        if not (self.hotkey_ok or self.shot_key_ok):
            return
        msg = wt.MSG()
        while user32.GetMessageW(ctypes.byref(msg), None, 0, 0) > 0:
            if msg.message == WM_HOTKEY:
                self.hotkey_hits.append(msg.wParam)  # 1 — запись, 2 — снимок

    def poll_hotkey(self):
        while self.hotkey_hits:
            self.shot() if self.hotkey_hits.popleft() == 2 else self.toggle()
        while self.shot_results:
            self.shot_done(*self.shot_results.popleft())
        self.root.after(80, self.poll_hotkey)

    # ---------- рисование ----------
    def pill(self, x0, y0, x1, y1, fill):
        c = self.canvas
        d = y1 - y0
        c.create_oval(x0, y0, x0 + d, y1, fill=fill, outline=fill)
        c.create_oval(x1 - d, y0, x1, y1, fill=fill, outline=fill)
        if x1 - x0 > d:
            c.create_rectangle(x0 + d / 2, y0, x1 - d / 2, y1, fill=fill, outline=fill)

    def content(self):
        """(текст, шрифт, цвет текста) для текущего состояния."""
        if self.state == "recording" and not self.live:
            return "Готовлюсь…", self.font_small, MUTED
        if self.state == "recording":
            sec = max(0, int(time.monotonic() - self.t0))
            t = f"{sec // 3600}:{sec // 60 % 60:02d}:{sec % 60:02d}" if sec >= 3600 else f"{sec // 60:02d}:{sec % 60:02d}"
            return t, self.font, TEXT
        if self.state == "saving":
            return "Сохраняю…", self.font_small, MUTED
        if self.state == "saved":
            return "Сохранено", self.font_small, TEXT
        if self.state == "error":
            return self.message or "Ошибка", self.font_small, TEXT
        return None, None, None

    def draw(self):
        c = self.canvas
        c.delete("all")
        h, s = self.h, self.s
        text, font, color = self.content()
        icon = round(h * 0.36)
        pad = round(13 * s)
        gap = round(9 * s)
        warn = self.audio_warning if self.state == "recording" else ""
        mic = self.state == "recording" and self.mic_on
        mic_w = round(icon * 0.62)
        if text is None:
            self.width = self.cam_w + h
        else:
            self.width = self.cam_w + pad + icon + gap + font.measure(text) + round(16 * s)
            if mic:
                self.width += gap + mic_w
            if warn:
                self.width += gap + self.font_small.measure(warn)
        c.configure(width=self.width, height=h)
        self.place()

        w, b = self.width, max(1, round(1.5 * s))
        self.pill(0, 0, w - 1, h - 1, BORDER)
        self.pill(b, b, w - 1 - b, h - 1 - b, BG)
        r, div = (h - 1 - 2 * b) / 2, self.cam_w
        if self.hover == "shot":  # светлеет та половина, над которой мышь
            c.create_oval(b, b, b + 2 * r, h - 1 - b, fill=BG_HOVER, outline=BG_HOVER)
            c.create_rectangle(b + r, b, div, h - 1 - b, fill=BG_HOVER, outline=BG_HOVER)
            c.create_rectangle(div, b, max(div, b + 2 * r) + 1, h - 1 - b, fill=BG, outline=BG)  # круг чуть шире половины
        elif self.hover == "rec":
            c.create_oval(w - 1 - b - 2 * r, b, w - 1 - b, h - 1 - b, fill=BG_HOVER, outline=BG_HOVER)
            c.create_rectangle(div, b, w - 1 - b - r, h - 1 - b, fill=BG_HOVER, outline=BG_HOVER)
        c.create_line(div, h * 0.27, div, h * 0.73, fill=BORDER, width=b)

        cy = h / 2
        self.draw_camera(h * 0.49, cy, h * 0.44)
        if text is None:  # idle: круг с красной точкой
            r = h * 0.21
            cx = w - h / 2
            c.create_oval(cx - r, cy - r, cx + r, cy + r, fill=RED, outline=RED)
            return

        ix = self.cam_w + pad
        if self.state == "recording":  # мигающий квадрат «стоп»
            on = int((time.monotonic() - self.t0) * 2) % 2 == 0
            col = MUTED if not self.live else RED if on else RED_DIM
            q = icon * 0.86
            y0 = cy - q / 2
            rr = round(3 * s)
            c.create_rectangle(ix + rr, y0, ix + q - rr, y0 + q, fill=col, outline=col)
            c.create_rectangle(ix, y0 + rr, ix + q, y0 + q - rr, fill=col, outline=col)
            for ox, oy in ((ix, y0), (ix + q - 2 * rr, y0), (ix, y0 + q - 2 * rr), (ix + q - 2 * rr, y0 + q - 2 * rr)):
                c.create_oval(ox, oy, ox + 2 * rr, oy + 2 * rr, fill=col, outline=col)
        elif self.state == "saving":
            r = icon * 0.12
            phase = int(time.monotonic() * 4) % 3
            for i in range(3):
                col = TEXT if i == phase else BORDER
                x = ix + r + i * (icon - 2 * r) / 2
                c.create_oval(x - r, cy - r, x + r, cy + r, fill=col, outline=col)
        elif self.state == "saved":
            lw = max(2, round(2.6 * s))
            c.create_line(ix + icon * 0.08, cy, ix + icon * 0.4, cy + icon * 0.3, ix + icon * 0.95, cy - icon * 0.32,
                          fill=GREEN, width=lw, capstyle="round", joinstyle="round")
        elif self.state == "error":
            c.create_oval(ix, cy - icon / 2, ix + icon, cy + icon / 2, fill=RED, outline=RED)
            c.create_text(ix + icon / 2, cy, text="!", fill=TEXT, font=self.font_small)

        tx = ix + icon + gap
        c.create_text(tx, cy, text=text, fill=color, font=font, anchor="w")
        x = tx + font.measure(text)
        if mic:
            loud = any(not cap.loopback and cap.level > 0.01 for cap in self.caps)
            self.draw_mic(x + gap, cy, mic_w, icon, GREEN if loud else TEXT)
            x += gap + mic_w
        if warn:
            c.create_text(x + gap, cy, text=warn, fill=WARN, font=self.font_small, anchor="w")

    def draw_camera(self, cx, cy, w):
        """Фотоаппарат; на пару секунд после снимка — зелёная галочка или красный крестик."""
        c, s = self.canvas, self.s
        lw = max(2, round(2.6 * s))
        if self.shot_flash == "ok":
            c.create_line(cx - w * 0.42, cy, cx - w * 0.12, cy + w * 0.29, cx + w * 0.42, cy - w * 0.31,
                          fill=GREEN, width=lw, capstyle="round", joinstyle="round")
            return
        if self.shot_flash == "bad":
            q = w * 0.3
            c.create_line(cx - q, cy - q, cx + q, cy + q, fill=RED, width=lw, capstyle="round")
            c.create_line(cx - q, cy + q, cx + q, cy - q, fill=RED, width=lw, capstyle="round")
            return
        hgt, rr = w * 0.66, w * 0.12
        x0, x1, y0, y1 = cx - w / 2, cx + w / 2, cy - hgt / 2 + w * 0.06, cy + hgt / 2 + w * 0.06
        c.create_rectangle(x0 + rr, y0, x1 - rr, y1, fill=TEXT, outline=TEXT)
        c.create_rectangle(x0, y0 + rr, x1, y1 - rr, fill=TEXT, outline=TEXT)
        for ox, oy in ((x0, y0), (x1 - 2 * rr, y0), (x0, y1 - 2 * rr), (x1 - 2 * rr, y1 - 2 * rr)):
            c.create_oval(ox, oy, ox + 2 * rr, oy + 2 * rr, fill=TEXT, outline=TEXT)
        c.create_polygon(cx - w * 0.22, y0, cx - w * 0.14, y0 - w * 0.13, cx + w * 0.14, y0 - w * 0.13, cx + w * 0.22, y0,
                         fill=TEXT, outline=TEXT)
        my, r1, r2 = (y0 + y1) / 2, w * 0.21, w * 0.11
        c.create_oval(cx - r1, my - r1, cx + r1, my + r1, fill=BG, outline=BG)
        c.create_oval(cx - r2, my - r2, cx + r2, my + r2, fill=TEXT, outline=TEXT)

    def draw_mic(self, x, cy, w, hgt, col):
        """Значок микрофона: капсула, дужка-подставка, ножка и основание."""
        c, s = self.canvas, self.s
        lw = max(2, round(1.6 * s))
        mx, top = x + w / 2, cy - hgt / 2
        cw, ch = w * 0.5, hgt * 0.56
        c.create_oval(mx - cw / 2, top, mx + cw / 2, top + cw, fill=col, outline=col)
        c.create_oval(mx - cw / 2, top + ch - cw, mx + cw / 2, top + ch, fill=col, outline=col)
        c.create_rectangle(mx - cw / 2, top + cw / 2, mx + cw / 2, top + ch - cw / 2, fill=col, outline=col)
        ra = w / 2 - lw / 2
        ay = top + ch - cw / 2
        c.create_arc(mx - ra, ay - ra, mx + ra, ay + ra, start=180, extent=180, style="arc", outline=col, width=lw)
        bottom = top + hgt - lw / 2
        c.create_line(mx, ay + ra, mx, bottom, fill=col, width=lw, capstyle="round")
        c.create_line(mx - w * 0.28, bottom, mx + w * 0.28, bottom, fill=col, width=lw, capstyle="round")

    def zone(self, x):
        return "shot" if x < self.cam_w else "rec"

    def set_hover(self, v):
        if v != self.hover:
            self.hover = v
            self.draw()

    # ---------- мышь ----------
    def on_press(self, e):
        self.press = (e.x_root, e.y_root, self.right, self.top, False)
        self.press_zone = self.zone(e.x)

    def on_drag(self, e):
        if not self.press:
            return
        px, py, r0, t0, moved = self.press
        dx, dy = e.x_root - px, e.y_root - py
        if not moved and abs(dx) + abs(dy) < 5 * self.s:
            return
        self.press = (px, py, r0, t0, True)
        self.right, self.top = r0 + dx, t0 + dy
        self.place()

    def on_release(self, e):
        if not self.press:
            return
        moved = self.press[4]
        self.press = None
        if moved:
            self.cfg["right"], self.cfg["top"] = self.right, self.top
            save_config(self.cfg)
        elif self.press_zone == "shot":
            self.shot()
        else:
            self.toggle()

    def on_menu(self, e):
        m = tk.Menu(self.root, tearoff=False)
        hk = self.cfg.get("hotkey", "Ctrl+Alt+R")
        if self.state == "recording":
            m.add_command(label=f"■  Остановить запись    {hk}", command=self.toggle)
        elif self.state != "saving":
            m.add_command(label=f"●  Начать запись    {hk}", command=self.toggle)
        if self.hotkey_ok is False:
            m.add_command(label=f"Клавиша {hk} занята другой программой", state="disabled")
        sk = self.cfg.get("shot_hotkey", "Ctrl+Alt+S")
        # чуть ждём, чтобы само меню успело исчезнуть и не попало в снимок
        m.add_command(label=f"Снимок экрана    {sk}", command=lambda: self.root.after(300, self.shot))
        if self.shot_key_ok is False:
            m.add_command(label=f"Клавиша {sk} занята другой программой", state="disabled")
        m.add_command(label="Открыть папку с видео и снимками", command=self.open_folder)
        m.add_separator()
        busy = "disabled" if self.state in ("recording", "saving") else "normal"
        v_sys = tk.BooleanVar(value=self.cfg.get("system_audio", True))
        v_cue = tk.BooleanVar(value=self.cfg.get("sound_cue", True))
        v_hide = tk.BooleanVar(value=self.cfg.get("hide_button_in_video", True))
        v_fps = tk.IntVar(value=int(self.cfg["fps"]))
        self._menu_vars = (v_sys, v_cue, v_hide, v_fps)  # чтобы переменные меню не удалились раньше времени
        m.add_checkbutton(label="Записывать звук компьютера", variable=v_sys, state=busy,
                          command=lambda: self.flip("system_audio", True))
        label, sub = self.mic_menu(m)
        m.add_cascade(label=label, menu=sub, state=busy)
        m.add_checkbutton(label="Сигнал при старте и стопе", variable=v_cue,
                          command=lambda: self.flip("sound_cue", True))
        m.add_separator()
        for v in (30, 60):
            m.add_radiobutton(label=f"{v} кадров в секунду", variable=v_fps, value=v, state=busy,
                              command=lambda v=v: self.set_cfg("fps", v))
        m.add_checkbutton(label="Прятать кнопку на видео и снимках", variable=v_hide,
                          command=lambda: self.flip("hide_button_in_video", True))
        m.add_command(label="Вернуть кнопку в угол", command=self.reset_position)
        if self.state == "error" or LOG_PATH.exists():
            m.add_command(label="Журнал последней записи", command=lambda: os.startfile(LOG_PATH))
        m.add_separator()
        m.add_command(label="Выход", command=self.quit)
        user32.SetForegroundWindow(self.hwnd)
        try:
            m.tk_popup(e.x_root, e.y_root)
        finally:
            m.grab_release()

    def mic_menu(self, parent):
        """Подменю выбора микрофона. Список собирается заново при каждом открытии меню."""
        mics = wasapi_audio.list_microphones()
        chosen = self.cfg["mic_id"] if self.cfg["microphone"] else None  # None — микрофон не пишем
        v = self._mic_var = tk.StringVar(value="off" if chosen is None else chosen or "default")
        sub = tk.Menu(parent, tearoff=False)
        sub.add_radiobutton(label="Не записывать", variable=v, value="off", command=lambda: self.pick_mic(None))
        main = next((x.name for x in mics if x.default), "")
        sub.add_radiobutton(label="Как в Windows" + (f"  ({main})" if main else ""), variable=v, value="default",
                            command=lambda: self.pick_mic(""))
        sub.add_separator()
        for x in mics:
            sub.add_radiobutton(label=x.name + ("  · Bluetooth" if x.bluetooth else ""), variable=v, value=x.id,
                                command=lambda x=x: self.pick_mic(x.id, x.name))
        if not mics:
            sub.add_command(label="Подключённых микрофонов нет", state="disabled")
        now = next((x.name for x in mics if x.id == chosen), "")
        if chosen and not now:  # выбран раньше, но сейчас отключён — показываем, чтобы было понятно
            now = (self.cfg["mic_name"] or "выбранный") + " — не подключён"
            sub.add_radiobutton(label=now, variable=v, value=chosen, state="disabled")
        sub.add_separator()
        sub.add_command(label="Подключить Bluetooth…", command=lambda: os.startfile("ms-settings:bluetooth"))
        sub.add_command(label="Настройки звука Windows…", command=lambda: os.startfile("ms-settings:sound"))
        short = "не записывать" if chosen is None else now or "как в Windows"
        return f"Микрофон: {short}", sub

    def pick_mic(self, mic_id, name=""):
        """None — не записывать, пустая строка — по умолчанию, иначе номер устройства."""
        self.cfg["microphone"] = mic_id is not None
        if mic_id is not None:
            self.cfg["mic_id"], self.cfg["mic_name"] = mic_id, name
        save_config(self.cfg)

    def flip(self, key, default):
        self.set_cfg(key, not self.cfg.get(key, default))

    def set_cfg(self, key, value):
        self.cfg[key] = value
        save_config(self.cfg)
        if key == "hide_button_in_video":
            self.apply_capture_affinity()

    def reset_position(self):
        self.right, self.top = self.corner_position()
        self.cfg["right"] = self.cfg["top"] = None
        save_config(self.cfg)
        self.place()

    def open_folder(self):
        folder = Path(self.cfg["folder"])
        folder.mkdir(parents=True, exist_ok=True)
        done = [p for p in (self.path, self.shot_path) if p and p.exists()]
        if done:  # выделяем самое свежее
            subprocess.Popen([EXPLORER, "/select,", str(max(done, key=lambda p: p.stat().st_mtime))])
        else:
            os.startfile(folder)

    # ---------- снимок экрана ----------
    def shot(self):
        """Снимает экран сразу, а файл пишет в отдельном потоке — запись видео и звука этого не замечает."""
        if self.shot_thread and self.shot_thread.is_alive():
            return
        bmp = grab_monitor(self.hwnd)
        base = Path(self.cfg["folder"]) / datetime.now().strftime("Снимок %Y-%m-%d %H-%M-%S.png")
        path, n = base, 2
        while path.exists():
            path, n = base.with_name(f"{base.stem} ({n}).png"), n + 1

        def work():
            png = None
            try:
                save_png(bmp, path)
                png = path.read_bytes()
            except Exception:
                pass
            self.shot_results.append((bmp, path, png))
        if not bmp:
            return self.shot_done(None, path, None)
        self.shot_thread = threading.Thread(target=work, daemon=True)
        self.shot_thread.start()

    def shot_done(self, bmp, path, png):
        if bmp and not (png and copy_to_clipboard(self.hwnd, bmp, png)):
            gdi32.DeleteObject(bmp)  # в буфер не попала — освобождаем сами
        self.shot_flash = "ok" if png else "bad"
        self.shot_until = time.monotonic() + 2
        if png:
            self.shot_path = path
            if self.cfg.get("sound_cue", True) and self.state != "recording":  # в запись сигнал попасть не должен
                play_cue(CUE_SHOT)
        elif self.state == "idle":
            return self.fail("Снимок не сохранён")
        self.draw()

    # ---------- запись ----------
    def toggle(self):
        if self.state == "recording":
            self.stop()
        elif self.state != "saving":
            self.start()

    def log_line(self, text):
        if self.log:
            self.log.write((text + "\n").encode("utf-8"))
            self.log.flush()

    def open_audio(self, start_pc):
        """Запускает захват звука. Возвращает список открытых источников."""
        caps, failed, wanted = [], [], []
        # микрофон первым: Bluetooth-гарнитура при его включении переключает и наушники,
        # звук компьютера надо брать уже после этого
        if self.cfg.get("microphone", False):
            wanted.append(("микрофон", False, self.cfg["mic_id"] or None))
        if self.cfg.get("system_audio", True):
            wanted.append(("звук компьютера", True, None))
        for name, loopback, device in wanted:
            cap = AudioCapture(loopback, start_pc, device)
            if cap.open():
                caps.append(cap)
                self.log_line(f"звук: {name} — {cap.device_name or 'подключается'}, {cap.rate} Гц, {cap.channels} кан."
                              + (" (выбранный микрофон не подключён)" if cap.fallback else ""))
            else:
                failed.append(name)
                self.log_line(f"звук: {name} — НЕ открылся: {cap.error}")
        self.mic_on = any(not cap.loopback for cap in caps)
        self.audio_dead = False
        if wanted and not caps:
            self.audio_failed = "без звука"
        elif failed:
            self.audio_failed = "без " + ("микрофона" if "микрофон" in failed else "звука ПК")
        else:
            self.audio_failed = ""
        self.audio_warning = self.audio_failed
        return caps

    def audio_state(self) -> str:
        """Что сейчас не так со звуком: короткая надпись для таймера или пустая строка."""
        if self.audio_dead:
            return "без звука"
        if self.audio_failed:
            return self.audio_failed
        for cap in self.caps:
            if cap.loopback:
                continue
            if cap.lost:
                return "ищу микрофон"
            if cap.fallback:
                return "другой микрофон"
            if self.live and not cap.heard and time.monotonic() - self.t0 > 3:
                return "микрофон молчит"
        return ""

    def close_audio(self):
        for cap in self.caps:
            cap.stop()
        self.caps = []

    def start(self, idx=None):
        fresh = idx is None
        idx = self.good_idx if fresh else idx
        name, vin, chain, vcodec = pipelines(self.cfg)[idx]
        folder = Path(self.cfg["folder"])
        try:
            folder.mkdir(parents=True, exist_ok=True)
        except OSError:
            return self.fail("Нет доступа к папке")
        if free_gb(folder) < float(self.cfg.get("min_free_gb", 5)):
            return self.fail("Мало места на диске")
        if fresh:
            self.low_space = False
            self.next_space_check = 0.0
            self.path = folder / datetime.now().strftime("Запись %Y-%m-%d %H-%M-%S.mp4")
            if self.cfg.get("sound_cue", True):
                play_cue(CUE_START)  # отзвучит раньше, чем начнётся запись

        self.close_log()
        self.log = open(LOG_PATH, "wb" if fresh else "ab")
        self.log_line(f"[{datetime.now():%H:%M:%S}] способ записи видео: {name}")

        # Общее начало отсчёта S для картинки и звука. Сам файл начнётся чуть позже, с опорного кадра,
        # после которого видео идёт ровно (find_start), — и картинка, и звук режутся по этой одной точке.
        start_pc = time.perf_counter() + 0.1
        start_epoch = start_pc + (time.time() - time.perf_counter())
        self.close_audio()
        self.state, self.live = "recording", False  # «Готовлюсь…» — пока открывается звук (Bluetooth небыстрый)
        self.mic_on, self.audio_warning, self.t0 = False, "", time.monotonic()
        self.draw()
        self.root.update_idletasks()
        self.caps = self.open_audio(start_pc)

        # Видео и звук пишутся двумя отдельными ffmpeg — так тяжёлое видео не может задержать звук.
        # После остановки они склеиваются в один файл без перекодирования (секунды).
        self.vpart = self.path.with_name("~" + self.path.stem + ".video.part.mp4")
        self.apart = self.path.with_name("~" + self.path.stem + ".audio.part.m4a")
        base = [self.ffmpeg, "-hide_banner", "-nostats", "-loglevel", "warning", "-y"]
        # Кадры идут в кодировщик ровно такими, какими их сняли, без досыпания повторов:
        # если кодировщик не успевает, кадров станет чуть меньше, но картинка не «встанет».
        # Каждый кадр встаёт в ближайшую свободную ячейку сетки 1/fps от момента S —
        # кадры, забранные у захвата парой, не налезают друг на друга, а видео выходит с ровной частотой.
        # Кадр, которому пришлось бы встать дальше чем на ячейку от своего времени, отбрасывается —
        # так картинка не уползает от звука, даже если захват отдаёт чуть больше fps кадров.
        fps = int(self.cfg["fps"])
        S = f"{start_epoch:.6f}"
        place = "st(2,round(({t}-" + S + f")*{fps}));st(1,max(ld(0),ld(2)))"
        keep = place.format(t="t") + ";if(lte(ld(1)-ld(2),1),st(0,ld(1)+1)*0+1,0)"   # в select время — t
        slot = place.format(t="PTS*TB") + f";st(0,ld(1)+1);ld(1)/({fps}*TB)"           # в setpts — PTS*TB
        vf = f"trim=start={S},select='{keep}',setpts='{slot}',settb=1/{fps},{chain}"
        vcmd = base + ["-use_wallclock_as_timestamps", "1", *vin, "-copyts", "-map", "0:v", "-vf", vf,
                       "-fps_mode", "passthrough", "-force_key_frames", KEYFRAMES, *vcodec,
                       "-progress", "pipe:1", "-stats_period", "0.25", str(self.vpart)]
        acmd = None
        if self.caps:
            acmd = base[:]
            for cap in self.caps:
                acmd += cap.ffmpeg_input()
            if len(self.caps) == 2:
                acmd += ["-filter_complex", "[0:a][1:a]amix=inputs=2:duration=longest:normalize=0[aout]",
                         "-map", "[aout]"]
            else:
                acmd += ["-map", "0:a"]
            acmd += ["-c:a", "aac", "-b:a", str(self.cfg.get("audio_bitrate", "320k")), str(self.apart)]
        self.aproc = None
        try:
            self.log_line(subprocess.list2cmdline(vcmd) + "\n")
            self.proc = subprocess.Popen(vcmd, stdin=subprocess.PIPE, stdout=subprocess.PIPE,
                                         stderr=self.log, creationflags=CREATE_NO_WINDOW)
        except OSError:
            self.close_audio()
            return self.fail("ffmpeg не запустился")
        if acmd:
            try:
                self.log_line(subprocess.list2cmdline(acmd) + "\n")
                self.aproc = subprocess.Popen(acmd, stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL,
                                              stderr=self.log, creationflags=CREATE_NO_WINDOW)
            except OSError:
                self.close_audio()
                self.audio_dead, self.mic_on = True, False
        self.had_audio = acmd is not None
        self.pipe_idx = idx
        self.pipe_t0 = time.monotonic()
        self.t0 = self.pipe_t0
        self.live, self.live_at = False, None
        threading.Thread(target=self.watch_progress, args=(self.proc, start_pc), daemon=True).start()
        self.state = "recording"
        self.draw()

    def watch_progress(self, proc, start_pc):
        """Читает отчёты ffmpeg и ловит момент, когда видео пошло ровно: отставание кодировщика от часов
        (обычно около секунды — это его буфер) перестало расти."""
        lates = collections.deque(maxlen=3)
        for line in proc.stdout:
            if not line.startswith(b"out_time_us="):
                continue
            try:
                out = int(line[12:]) / 1e6
            except ValueError:  # кадров ещё не было
                continue
            lates.append(time.perf_counter() - start_pc - out)
            steady = len(lates) == 3 and max(lates) - min(lates) < 0.3 and out > 0.5
            if steady and proc is self.proc and self.live_at is None:
                self.live_at = out

    def stop(self):
        self.state = "saving"
        self.phase = "finish"
        self.draw()
        # звук дописывается ровно до этого момента — сигнал «стоп» звучит позже и в запись не попадёт
        stop_pc = time.perf_counter()
        for cap in self.caps:
            cap.stop(stop_pc)
        self.caps = []
        try:
            self.proc.stdin.write(b"q")
            self.proc.stdin.flush()
            self.proc.stdin.close()
        except OSError:
            pass
        if self.cfg.get("sound_cue", True):
            self.root.after(150, lambda: play_cue(CUE_STOP))
        self.stop_deadline = time.monotonic() + 30

    def kill_audio_proc(self):
        if self.aproc and self.aproc.poll() is None:
            self.aproc.kill()
            try:
                self.aproc.wait(5)
            except subprocess.TimeoutExpired:
                pass

    def remove_parts(self):
        for p in (self.vpart, self.apart):
            try:
                p.unlink(missing_ok=True)
            except OSError:
                pass

    def find_start(self):
        """Откуда начать файл: (время первого кадра, время опорного кадра, после которого видео идёт ровно).
        Время — от S, общего со звуком. Первый кадр может прийти на секунды позже S, если видеокарта занята."""
        limit = self.live_at if self.live_at is not None else 10
        try:
            r = subprocess.run([self.ffmpeg, "-hide_banner", "-nostats", "-loglevel", "error", "-copyts",
                                "-i", str(self.vpart), "-map", "0:v", "-c", "copy", "-to", f"{limit + 3:.3f}",
                                "-f", "framecrc", "-"], stdin=subprocess.DEVNULL, stdout=subprocess.PIPE,
                               stderr=subprocess.DEVNULL, timeout=20, creationflags=CREATE_NO_WINDOW)
            tb, frames = None, []
            for line in r.stdout.decode("ascii", "replace").splitlines():
                if line.startswith("#tb 0:"):
                    num, den = line.split(":")[1].split("/")
                    tb = int(num) / int(den)
                elif line and not line.startswith("#"):
                    frames.append((int(line.split(",")[2]) * tb, "F=0x" not in line))  # без F= — опорный кадр
            frames.sort()
            first = frames[0][0]
            ready = LEAD
            for (a, _), (b, _) in zip(frames, frames[1:]):
                if b - a > GAP and a < limit:
                    ready = max(ready, b)
            keys = [t for t, key in frames if key]
            return first, next((t for t in keys if t >= ready), keys[0])
        except (OSError, ValueError, TypeError, IndexError, subprocess.SubprocessError):
            return None

    def start_mux(self):
        """Видео и звук готовы — склеиваем их в один файл без перекодирования."""
        def good(proc, part):
            return proc is not None and proc.returncode == 0 and part.exists() and part.stat().st_size > 0
        if not good(self.proc, self.vpart):
            self.remove_parts()
            return self.finish_save(False)
        self.audio_ok = good(self.aproc, self.apart)
        begin = self.find_start()
        self.log_line(f"начало файла (первый кадр, опорный кадр): {begin}")

        def cut(t):  # округляем вверх, иначе ffmpeg возьмёт предыдущий опорный кадр
            return ["-ss", f"{math.ceil(max(0.0, t) * 1e6) / 1e6:.6f}"] if begin else []
        first, key = begin or (0, 0)
        cmd = [self.ffmpeg, "-hide_banner", "-nostats", "-loglevel", "warning", "-y"]
        if not begin:
            cmd += ["-copyts"]  # не разобрали кадры — хотя бы не даём ffmpeg сдвинуть видео относительно звука
        # -ss отсчитывается от начала каждого файла: видео начинается с первого кадра, звук — ровно с S
        cmd += [*cut(key - first), "-i", str(self.vpart)]
        if self.audio_ok:  # звук кончается ровно в момент остановки — по нему и обрезаем
            cmd += [*cut(key), "-i", str(self.apart), "-map", "0:v", "-map", "1:a", "-shortest"]
        cmd += ["-c", "copy", "-movflags", "+faststart", str(self.path)]
        self.log_line(subprocess.list2cmdline(cmd) + "\n")
        try:
            self.mproc = subprocess.Popen(cmd, stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL,
                                          stderr=self.log, creationflags=CREATE_NO_WINDOW)
        except OSError:
            return self.finish_save(False)
        self.phase = "mux"
        self.stop_deadline = time.monotonic() + 600

    def finish_save(self, ok):
        now = time.monotonic()
        ok = ok and self.path.exists() and self.path.stat().st_size > 0
        if ok:
            self.remove_parts()
        else:  # склеить не вышло — ничего не теряем: кладём части под понятными именами
            for part, dst in ((self.vpart, self.path), (self.apart, self.path.with_suffix(".m4a"))):
                try:
                    if part.exists() and not dst.exists():
                        part.replace(dst)
                except OSError:
                    pass
        self.close_log()
        if ok and self.low_space:
            self.fail("Мало места — запись сохранена и остановлена")
            self.flash_until = now + 8
        elif ok and self.had_audio and not self.audio_ok:
            self.fail("Сохранено, но без звука")
        elif ok:
            self.state = "saved"
            self.flash_until = now + 2.5
        else:
            self.fail("Ошибка сохранения")
        if self.quit_after_save:
            self.root.destroy()

    def fail(self, msg):
        self.state = "error"
        self.message = msg
        self.flash_until = time.monotonic() + 5
        self.draw()

    def close_log(self):
        if self.log:
            try:
                self.log.close()
            except OSError:
                pass
            self.log = None

    def tick(self):
        now = time.monotonic()
        if self.shot_flash and now > self.shot_until:
            self.shot_flash = ""
            self.draw()
        if self.state == "recording":
            if self.proc.poll() is not None:  # ffmpeg неожиданно завершился
                quick = now - self.pipe_t0 < 5
                self.close_audio()
                self.kill_audio_proc()
                if quick and self.pipe_idx + 1 < len(pipelines(self.cfg)):
                    self.remove_parts()
                    self.start(self.pipe_idx + 1)  # пробуем следующий способ
                else:
                    self.phase = "finish"
                    self.state = "saving"     # сохраним то, что успело записаться
                    self.stop_deadline = now + 10
            else:
                if self.aproc and self.aproc.poll() is not None and not self.audio_dead:
                    self.close_audio()        # звук отвалился — видео продолжаем писать
                    self.audio_dead, self.mic_on = True, False
                self.audio_warning = self.audio_state()
                if not self.live and (self.live_at is not None or now - self.pipe_t0 > WARM_LIMIT):
                    self.live, self.t0 = True, now  # можно показывать: дальше в файл попадёт всё
                if now - self.pipe_t0 > 5:
                    self.good_idx = self.pipe_idx  # этот способ работает — запомним
                if now >= self.next_space_check:
                    self.next_space_check = now + 5
                    if free_gb(self.path.parent) < float(self.cfg.get("min_free_gb", 5)):
                        self.low_space = True
                        return self.stop() or self.root.after(250, self.tick)
                self.draw()
        elif self.state == "saving":
            if self.phase == "finish":  # ждём, пока оба ffmpeg допишут свои части
                busy = False
                for p in (self.proc, self.aproc):
                    if p is not None and p.poll() is None:
                        if now > self.stop_deadline:
                            p.kill()
                            p.wait()
                        else:
                            busy = True
                if not busy:
                    self.start_mux()
            elif self.phase == "mux":
                rc = self.mproc.poll()
                if rc is None and now > self.stop_deadline:
                    self.mproc.kill()
                    rc = -1
                if rc is not None:
                    self.finish_save(rc == 0)
            if self.quit_after_save and self.state != "saving":
                return
            self.draw()
        elif self.state in ("saved", "error") and now > self.flash_until:
            self.state = "idle"
            self.draw()
        self.root.after(250, self.tick)

    def quit(self):
        if self.state == "recording":
            self.quit_after_save = True
            self.stop()
        elif self.state == "saving":
            self.quit_after_save = True
        else:
            self.root.destroy()

    def run(self):
        self.root.mainloop()
        if self.shot_thread:
            self.shot_thread.join(5)  # выход сразу после снимка: дать файлу дописаться


if __name__ == "__main__":
    RecButton().run()
