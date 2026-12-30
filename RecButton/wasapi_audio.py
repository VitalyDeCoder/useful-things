"""Захват звука Windows через WASAPI — без сторонних библиотек.

AudioCapture(loopback=True)  — всё, что играет в колонках/наушниках (звук компьютера)
AudioCapture(loopback=False) — микрофон: выбранный (device_id) или по умолчанию
list_microphones()           — подключённые микрофоны, включая Bluetooth и USB

Если устройство пропало посреди записи (сел Bluetooth, выдернули USB) или Windows переключила звук
на другое устройство, захват сам открывается заново, а перерыв заполняется тишиной.

Синхронизация с видео: у каждого пакета звука есть метка времени от Windows (QPC).
Звук отдаётся в ffmpeg начиная ровно с момента start_pc (time.perf_counter()),
пропуски внутри записи заполняются тишиной нужной длины — так звук не «уплывает».
Данные идут в именованный канал, который ffmpeg читает как обычный файл.
Канал защищён: случайное имя, доступ только у текущего пользователя и системы,
подключения по сети запрещены, заранее созданный кем-то канал с тем же именем не примем.
"""
import _winapi
import array
import collections
import ctypes
import ctypes.wintypes as wt
import secrets
import threading
import time
import uuid

ole32 = ctypes.OleDLL("ole32")       # функции, возвращающие HRESULT (ошибка → исключение)
ole32_void = ctypes.WinDLL("ole32")  # функции без результата
advapi32 = ctypes.WinDLL("advapi32", use_last_error=True)
kernel32 = ctypes.WinDLL("kernel32", use_last_error=True)
HRESULT = ctypes.HRESULT
REFTIME = ctypes.c_longlong
PVOID_P = ctypes.POINTER(ctypes.c_void_p)
U32_P = ctypes.POINTER(ctypes.c_uint32)

CLSCTX_ALL = 0x17
E_RENDER, E_CAPTURE, E_CONSOLE = 0, 1, 0
SHAREMODE_SHARED = 0
STREAMFLAGS_LOOPBACK = 0x00020000
STREAMFLAGS_AUTOCONVERTPCM = 0x80000000
STREAMFLAGS_SRC_DEFAULT_QUALITY = 0x08000000
BUFFERFLAGS_SILENT = 0x2
PIPE_ACCESS_OUTBOUND = 0x00000002
FILE_FLAG_FIRST_PIPE_INSTANCE = 0x00080000
PIPE_REJECT_REMOTE_CLIENTS = 0x00000008
ERROR_PIPE_CONNECTED = 535
INVALID_HANDLE_VALUE = ctypes.c_void_p(-1).value


class SECURITY_ATTRIBUTES(ctypes.Structure):
    _fields_ = [("nLength", wt.DWORD), ("lpSecurityDescriptor", ctypes.c_void_p), ("bInheritHandle", wt.BOOL)]


kernel32.GetCurrentProcess.restype = wt.HANDLE
kernel32.CreateNamedPipeW.restype = wt.HANDLE
kernel32.CreateNamedPipeW.argtypes = [wt.LPCWSTR, wt.DWORD, wt.DWORD, wt.DWORD, wt.DWORD, wt.DWORD, wt.DWORD,
                                      ctypes.POINTER(SECURITY_ATTRIBUTES)]
kernel32.LocalFree.argtypes = [ctypes.c_void_p]
advapi32.OpenProcessToken.argtypes = [wt.HANDLE, wt.DWORD, ctypes.POINTER(wt.HANDLE)]
advapi32.GetTokenInformation.argtypes = [wt.HANDLE, ctypes.c_int, ctypes.c_void_p, wt.DWORD, ctypes.POINTER(wt.DWORD)]
advapi32.ConvertSidToStringSidW.argtypes = [ctypes.c_void_p, ctypes.POINTER(ctypes.c_wchar_p)]
advapi32.ConvertStringSecurityDescriptorToSecurityDescriptorW.argtypes = [
    wt.LPCWSTR, wt.DWORD, ctypes.POINTER(ctypes.c_void_p), ctypes.c_void_p]


def _current_user_sid() -> str:
    token = wt.HANDLE()
    if not advapi32.OpenProcessToken(kernel32.GetCurrentProcess(), 0x0008, ctypes.byref(token)):  # TOKEN_QUERY
        raise ctypes.WinError(ctypes.get_last_error())
    try:
        size = wt.DWORD()
        advapi32.GetTokenInformation(token, 1, None, 0, ctypes.byref(size))  # TokenUser
        buf = ctypes.create_string_buffer(size.value)
        if not advapi32.GetTokenInformation(token, 1, buf, size, ctypes.byref(size)):
            raise ctypes.WinError(ctypes.get_last_error())
        psid = ctypes.cast(buf, ctypes.POINTER(ctypes.c_void_p))[0]  # TOKEN_USER.User.Sid
        s = ctypes.c_wchar_p()
        if not advapi32.ConvertSidToStringSidW(psid, ctypes.byref(s)):
            raise ctypes.WinError(ctypes.get_last_error())
        try:
            return s.value
        finally:
            kernel32.LocalFree(s)
    finally:
        kernel32.CloseHandle(token)


def create_private_pipe(path: str) -> int:
    """Именованный канал только для текущего пользователя (и системы), без сетевых клиентов."""
    sddl = f"D:P(A;;GA;;;{_current_user_sid()})(A;;GA;;;SY)"
    psd = ctypes.c_void_p()
    if not advapi32.ConvertStringSecurityDescriptorToSecurityDescriptorW(sddl, 1, ctypes.byref(psd), None):
        raise ctypes.WinError(ctypes.get_last_error())
    try:
        sa = SECURITY_ATTRIBUTES(ctypes.sizeof(SECURITY_ATTRIBUTES), psd, False)
        h = kernel32.CreateNamedPipeW(path, PIPE_ACCESS_OUTBOUND | FILE_FLAG_FIRST_PIPE_INSTANCE,
                                      PIPE_REJECT_REMOTE_CLIENTS, 1, 1 << 20, 1 << 20, 0, ctypes.byref(sa))
        if h is None or h == INVALID_HANDLE_VALUE:
            raise ctypes.WinError(ctypes.get_last_error())
        return h
    finally:
        kernel32.LocalFree(psd)


GAP_FILL = 0.04    # пропуск длиннее 40 мс заполняем тишиной
PAD_DELAY = 0.5    # пока устройства нет, тишину пишем с таким отставанием от часов
RETRY_CHOSEN = 30  # выбранный микрофон есть, но не открылся — снова пробуем его через столько секунд
HEARD = 1e-5       # громче этого — микрофон точно живой (закрытый доступ Windows отдаёт чистые нули)
DEVICE_ACTIVE = 1


class GUID(ctypes.Structure):
    _fields_ = [("d1", wt.DWORD), ("d2", wt.WORD), ("d3", wt.WORD), ("d4", ctypes.c_ubyte * 8)]

    @classmethod
    def of(cls, s):
        u = uuid.UUID(s)
        return cls(u.time_low, u.time_mid, u.time_hi_version, (ctypes.c_ubyte * 8)(*u.bytes[8:]))


CLSID_MMDeviceEnumerator = GUID.of("BCDE0395-E52F-467C-8E3D-C4579291692E")
IID_IMMDeviceEnumerator = GUID.of("A95664D2-9614-4F35-A746-DE8DB63617E6")
IID_IAudioClient = GUID.of("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2")
IID_IAudioCaptureClient = GUID.of("C8ADBD64-E71E-48A0-A4DE-185C395CD317")
IID_IAudioRenderClient = GUID.of("F294ACFC-3146-4483-A7BF-ADDCA7C260E2")
KSDATAFORMAT_SUBTYPE_IEEE_FLOAT = GUID.of("00000003-0000-0010-8000-00AA00389B71")


class WAVEFORMATEX(ctypes.Structure):
    _pack_ = 1
    _fields_ = [("wFormatTag", wt.WORD), ("nChannels", wt.WORD), ("nSamplesPerSec", wt.DWORD),
                ("nAvgBytesPerSec", wt.DWORD), ("nBlockAlign", wt.WORD), ("wBitsPerSample", wt.WORD),
                ("cbSize", wt.WORD)]


class WAVEFORMATEXTENSIBLE(ctypes.Structure):
    _pack_ = 1
    _fields_ = [("Format", WAVEFORMATEX), ("wValidBitsPerSample", wt.WORD), ("dwChannelMask", wt.DWORD),
                ("SubFormat", GUID)]


class Com:
    """Минимальная обёртка над COM-интерфейсом: вызов метода по номеру в таблице."""

    def __init__(self, ptr):
        self.ptr = ptr

    def __call__(self, index, argtypes, *args, restype=HRESULT):
        vtbl = ctypes.cast(self.ptr, ctypes.POINTER(ctypes.POINTER(ctypes.c_void_p)))[0]
        fn = ctypes.WINFUNCTYPE(restype, ctypes.c_void_p, *argtypes)(vtbl[index])
        return fn(self.ptr, *args)

    def release(self):
        if self.ptr:
            self(2, [], restype=ctypes.c_ulong)
            self.ptr = None


class PROPERTYKEY(ctypes.Structure):
    _fields_ = [("fmtid", GUID), ("pid", wt.DWORD)]


class PROPVARIANT(ctypes.Structure):
    _fields_ = [("vt", wt.WORD), ("r1", wt.WORD), ("r2", wt.WORD), ("r3", wt.WORD),
                ("ptr", ctypes.c_void_p), ("pad", ctypes.c_void_p)]


_DEVICE_PROPS = "a45c254e-df1c-4efd-8020-67d146a850e0"
PKEY_FriendlyName = PROPERTYKEY(GUID.of(_DEVICE_PROPS), 14)
PKEY_EnumeratorName = PROPERTYKEY(GUID.of(_DEVICE_PROPS), 24)  # шина: BTHHFENUM — Bluetooth, USB, HDAUDIO…
Microphone = collections.namedtuple("Microphone", "id name bluetooth default")


def _enumerator():
    enum = ctypes.c_void_p()
    ole32.CoCreateInstance(ctypes.byref(CLSID_MMDeviceEnumerator), None, CLSCTX_ALL,
                           ctypes.byref(IID_IMMDeviceEnumerator), ctypes.byref(enum))
    return Com(enum)


def _default_device(enum, flow):
    dev = ctypes.c_void_p()
    enum(4, [ctypes.c_int, ctypes.c_int, PVOID_P], flow, E_CONSOLE, ctypes.byref(dev))  # GetDefaultAudioEndpoint
    return Com(dev)


def _active_device(enum, device_id):
    """Устройство по его номеру, если оно сейчас подключено, иначе None."""
    dev = ctypes.c_void_p()
    try:
        enum(5, [wt.LPCWSTR, PVOID_P], device_id, ctypes.byref(dev))  # GetDevice
    except OSError:
        return None
    dev, state = Com(dev), wt.DWORD()
    try:
        dev(6, [ctypes.POINTER(wt.DWORD)], ctypes.byref(state))  # GetState
    except OSError:
        state.value = 0
    if state.value == DEVICE_ACTIVE:
        return dev
    dev.release()
    return None


def _device_id(dev) -> str:
    p = ctypes.c_void_p()
    dev(5, [PVOID_P], ctypes.byref(p))  # GetId
    try:
        return ctypes.wstring_at(p.value)
    finally:
        ole32_void.CoTaskMemFree(p)


def _device_text(dev, key) -> str:
    """Текстовое свойство устройства (имя, шина) или пустая строка."""
    store, value = ctypes.c_void_p(), PROPVARIANT()
    try:
        dev(4, [wt.DWORD, PVOID_P], 0, ctypes.byref(store))  # OpenPropertyStore, только чтение
        store = Com(store)
        try:
            store(5, [ctypes.POINTER(PROPERTYKEY), ctypes.POINTER(PROPVARIANT)], ctypes.byref(key), ctypes.byref(value))
            return ctypes.wstring_at(value.ptr) if value.vt == 31 and value.ptr else ""  # VT_LPWSTR
        finally:
            ole32_void.PropVariantClear(ctypes.byref(value))
            store.release()
    except OSError:
        return ""


def _list_microphones():
    enum = _enumerator()
    try:
        try:
            dev = _default_device(enum, E_CAPTURE)
            default = _device_id(dev)
            dev.release()
        except OSError:
            default = None  # микрофонов нет совсем
        coll, count, out = ctypes.c_void_p(), ctypes.c_uint32(), []
        enum(3, [ctypes.c_int, wt.DWORD, PVOID_P], E_CAPTURE, DEVICE_ACTIVE, ctypes.byref(coll))  # EnumAudioEndpoints
        coll = Com(coll)
        try:
            coll(3, [U32_P], ctypes.byref(count))  # GetCount
            for i in range(count.value):
                dev = ctypes.c_void_p()
                coll(4, [ctypes.c_uint32, PVOID_P], i, ctypes.byref(dev))  # Item
                dev = Com(dev)
                try:
                    ident = _device_id(dev)
                    out.append(Microphone(ident, _device_text(dev, PKEY_FriendlyName) or "Микрофон",
                                          _device_text(dev, PKEY_EnumeratorName).upper().startswith("BTH"),
                                          ident == default))
                finally:
                    dev.release()
        finally:
            coll.release()
        return out
    finally:
        enum.release()


def list_microphones(timeout=2.0):
    """Подключённые сейчас микрофоны. Сами микрофоны при этом не включаются."""
    result = []

    def work():  # отдельный поток: COM здесь не мешает окну кнопки, а зависший драйвер её не подвесит
        ole32.CoInitializeEx(None, 0)
        try:
            result.extend(_list_microphones())
        except OSError:
            pass
        finally:
            ole32_void.CoUninitialize()
    th = threading.Thread(target=work, daemon=True)
    th.start()
    th.join(timeout)
    return list(result)


def _activate_client(dev):
    cli = ctypes.c_void_p()
    dev(3, [ctypes.POINTER(GUID), wt.DWORD, ctypes.c_void_p, PVOID_P],
        ctypes.byref(IID_IAudioClient), CLSCTX_ALL, None, ctypes.byref(cli))  # Activate
    return Com(cli)


def _initialize(cli, flags, fmt_ptr, buffer_hns):
    cli(3, [ctypes.c_int, wt.DWORD, REFTIME, REFTIME, ctypes.c_void_p, ctypes.c_void_p],
        SHAREMODE_SHARED, flags, buffer_hns, 0, fmt_ptr, None)


class AudioCapture:
    RATE, CHANNELS = 48000, 2

    def __init__(self, loopback: bool, start_pc: float, device_id=None):
        self.loopback = loopback
        self.device_id = device_id        # None — устройство Windows по умолчанию
        self.fallback = False             # выбранного микрофона нет, пишем с устройства по умолчанию
        self.lost = False                 # устройства сейчас нет, ждём его и пишем тишину
        self.reopened = 0                 # сколько раз устройство открывали заново
        self.level = 0.0                  # громкость прямо сейчас, 0..1
        self.heard = False                # был ли хоть какой-то звук
        self.device_name = ""
        self._lock = threading.Lock()
        self._fixed = False               # формат звука уже отдан ffmpeg, менять его нельзя
        self._skip_chosen_until = 0.0
        self.pipe_path = "\\\\.\\pipe\\recbtn_" + secrets.token_hex(16)  # непредсказуемое имя
        self.start_pc = start_pc          # с этого момента (time.perf_counter) звук идёт в запись
        self.rate, self.channels, self.fmt, self.block = self.RATE, self.CHANNELS, "f32le", self.CHANNELS * 4
        self.error = None
        self.frames_out = 0               # сколько кадров звука отдано в ffmpeg
        self.gaps_filled = 0
        self._ready = threading.Event()
        self._stop = False
        self.stop_pc = None               # момент остановки: звук дописывается ровно до него
        self._done = False                # захват отдал всё — писатель может закрывать канал
        self._connected = False
        self._pipe = None
        self._queue = collections.deque()
        self._has_data = threading.Event()
        self._started = False
        self._capture_thread = threading.Thread(target=self._capture, daemon=True)
        self._writer_thread = threading.Thread(target=self._writer, daemon=True)

    # ---------- управление ----------
    def open(self, timeout=3.0):
        """Открывает устройство и запускает захват. True — звук готов."""
        self._capture_thread.start()
        self._ready.wait(timeout)
        with self._lock:
            if not self._ready.is_set() and self.error is None:
                if self._pipe is None:
                    self.error = TimeoutError("звуковое устройство не ответило")
                    self._stop = True     # не оставляем устройство включённым без записи
                else:                     # Bluetooth подключается дольше: пока идёт тишина, звук подхватится сам
                    self.lost = self._fixed = True
        if self.error is None:
            self._writer_thread.start()
        return self.error is None

    def ffmpeg_input(self):
        """Аргументы ffmpeg для этого входа. Время звука в записи начинается с нуля = момент start_pc."""
        return ["-thread_queue_size", "4096",
                "-f", self.fmt, "-ar", str(self.rate), "-ac", str(self.channels), "-i", self.pipe_path]

    def stop(self, stop_pc=None):
        """Останавливает захват. Звук дописывается до stop_pc (time.perf_counter), канал закрывается
        только после того, как ffmpeg получил всё до последнего кусочка."""
        self.stop_pc = stop_pc if stop_pc is not None else time.perf_counter()
        self._stop = True
        self._has_data.set()
        if not self._connected and self._pipe is not None:
            try:  # ffmpeg так и не подключился — подключимся сами, чтобы поток не висел
                h = _winapi.CreateFile(self.pipe_path, _winapi.GENERIC_READ, 0, _winapi.NULL,
                                       _winapi.OPEN_EXISTING, 0, _winapi.NULL)
                _winapi.CloseHandle(h)
            except OSError:
                pass

    def join(self, timeout=2.0):
        for t in (self._capture_thread, self._writer_thread):
            if t.is_alive():
                t.join(timeout)

    # ---------- канал в ffmpeg ----------
    def _writer(self):
        try:
            _winapi.ConnectNamedPipe(self._pipe, False)
        except OSError as e:
            if e.winerror != ERROR_PIPE_CONNECTED:
                return
        self._connected = True
        try:
            while True:
                self._has_data.wait(0.5)
                self._has_data.clear()
                while self._queue:
                    _winapi.WriteFile(self._pipe, self._queue.popleft())
                if self._done and not self._queue:
                    break
        except OSError:
            pass  # ffmpeg закрыл канал — запись окончена
        finally:
            try:
                _winapi.CloseHandle(self._pipe)
            except OSError:
                pass

    def _emit(self, data: bytes):
        if not data:
            return  # пустая запись в канал выглядит для ffmpeg как конец звука
        self._queue.append(data)
        self.frames_out += len(data) // self.block
        self._has_data.set()

    # ---------- устройство ----------
    def _use_format(self, rate, channels, fmt, block):
        """Запоминает формат звука. Когда ffmpeg уже работает, другой формат не принимаем."""
        with self._lock:
            if self._fixed and (rate, channels, fmt) != (self.rate, self.channels, self.fmt):
                raise OSError("устройство отдаёт звук в другом формате")
            self.rate, self.channels, self.fmt, self.block = rate, channels, fmt, block

    def _open_client(self, dev):
        """Пробуем 48 кГц стерео float (Windows сама переведёт), иначе — родной формат устройства."""
        extra = STREAMFLAGS_LOOPBACK if self.loopback else 0
        cli = _activate_client(dev)
        wf = WAVEFORMATEXTENSIBLE()
        wf.Format.wFormatTag = 0xFFFE
        wf.Format.nChannels = self.CHANNELS
        wf.Format.nSamplesPerSec = self.RATE
        wf.Format.wBitsPerSample = 32
        wf.Format.nBlockAlign = self.CHANNELS * 4
        wf.Format.nAvgBytesPerSec = self.RATE * self.CHANNELS * 4
        wf.Format.cbSize = 22
        wf.wValidBitsPerSample = 32
        wf.dwChannelMask = 0x3
        wf.SubFormat = KSDATAFORMAT_SUBTYPE_IEEE_FLOAT
        try:
            _initialize(cli, extra | STREAMFLAGS_AUTOCONVERTPCM | STREAMFLAGS_SRC_DEFAULT_QUALITY,
                        ctypes.byref(wf), 5_000_000)
            self._use_format(self.RATE, self.CHANNELS, "f32le", self.CHANNELS * 4)
            return cli
        except OSError:
            cli.release()
        cli = _activate_client(dev)
        pwf = ctypes.c_void_p()
        try:
            cli(8, [PVOID_P], ctypes.byref(pwf))  # GetMixFormat
            mix = ctypes.cast(pwf, ctypes.POINTER(WAVEFORMATEX)).contents
            _initialize(cli, extra, pwf, 5_000_000)
            self._use_format(mix.nSamplesPerSec, mix.nChannels,
                             {32: "f32le", 16: "s16le", 24: "s24le"}.get(mix.wBitsPerSample, "f32le"), mix.nBlockAlign)
        except OSError:
            cli.release()
            raise
        finally:
            ole32_void.CoTaskMemFree(pwf)
        return cli

    def _open_silence_player(self, dev):
        """Тишина в колонки: без неё Windows не присылает звук, пока ничего не играет."""
        cli = _activate_client(dev)
        pwf = ctypes.c_void_p()
        cli(8, [PVOID_P], ctypes.byref(pwf))
        try:
            _initialize(cli, 0, pwf, 2_000_000)
        finally:
            ole32_void.CoTaskMemFree(pwf)
        size = ctypes.c_uint32()
        cli(4, [U32_P], ctypes.byref(size))  # GetBufferSize
        rc = ctypes.c_void_p()
        cli(14, [ctypes.POINTER(GUID), PVOID_P], ctypes.byref(IID_IAudioRenderClient), ctypes.byref(rc))
        return cli, Com(rc), size.value

    @staticmethod
    def _feed_silence(cli, rc, size):
        pad = ctypes.c_uint32()
        cli(6, [U32_P], ctypes.byref(pad))  # GetCurrentPadding
        n = size - pad.value
        if n > 0:
            buf = ctypes.c_void_p()
            rc(3, [ctypes.c_uint32, PVOID_P], n, ctypes.byref(buf))
            rc(4, [ctypes.c_uint32, wt.DWORD], n, BUFFERFLAGS_SILENT)

    def _wanted_id(self):
        """Номер устройства, с которого звук должен идти сейчас, или None, если узнать не вышло."""
        enum = _enumerator()
        try:
            if self.device_id and time.monotonic() >= self._skip_chosen_until:
                dev = _active_device(enum, self.device_id)
                if dev:
                    dev.release()
                    return self.device_id
            dev = _default_device(enum, E_RENDER if self.loopback else E_CAPTURE)
            try:
                return _device_id(dev)
            finally:
                dev.release()
        except OSError:
            return None
        finally:
            enum.release()

    def _open_session(self):
        """Включает выбранное устройство, а если его нет — устройство по умолчанию."""
        enum = _enumerator()
        try:
            if self.device_id and time.monotonic() >= self._skip_chosen_until:
                dev = _active_device(enum, self.device_id)
                if dev:
                    try:
                        sess = _Session(self, dev)
                        self.fallback = False
                        return sess
                    except OSError:  # подключено, но не открывается (занято другой программой)
                        self._skip_chosen_until = time.monotonic() + RETRY_CHOSEN
            sess = _Session(self, _default_device(enum, E_RENDER if self.loopback else E_CAPTURE))
            self.fallback = bool(self.device_id) and sess.id != self.device_id
            return sess
        finally:
            enum.release()

    # ---------- поток захвата ----------
    def _measure(self, pcm):
        """Громкость куска звука — для значка микрофона на кнопке."""
        if self.fmt == "f32le":
            peak = max(map(abs, array.array("f", pcm)[::4]), default=0.0)
        elif self.fmt == "s16le":
            peak = max(map(abs, array.array("h", pcm)[::4]), default=0) / 32768
        else:
            peak = 1.0  # редкий формат: громкость не считаем
        self.level = max(peak, self.level * 0.9)
        self.heard = self.heard or peak > HEARD

    def _drain(self, sess):
        """Забирает всё, что накопилось в устройстве, и раскладывает по времени записи."""
        rate, block, cap = self.rate, self.block, sess.cap
        frames, flags, data, nxt = ctypes.c_uint32(), wt.DWORD(), ctypes.c_void_p(), ctypes.c_uint32()
        devpos, qpc = ctypes.c_uint64(), ctypes.c_uint64()
        cap(5, [U32_P], ctypes.byref(nxt))  # GetNextPacketSize
        while nxt.value:
            cap(3, [PVOID_P, U32_P, ctypes.POINTER(wt.DWORD), ctypes.POINTER(ctypes.c_uint64),
                    ctypes.POINTER(ctypes.c_uint64)],
                ctypes.byref(data), ctypes.byref(frames), ctypes.byref(flags),
                ctypes.byref(devpos), ctypes.byref(qpc))  # GetBuffer
            n = frames.value
            pcm = bytes(n * block) if flags.value & BUFFERFLAGS_SILENT else ctypes.string_at(data, n * block)
            cap(4, [ctypes.c_uint32], n)  # ReleaseBuffer
            if not self.loopback:
                self._measure(pcm)
            t = qpc.value / 1e7 if qpc.value else time.perf_counter() - n / rate
            end = self.stop_pc
            if end is not None and t >= end:
                break  # это уже после остановки
            if end is not None and t + n / rate > end:
                n = max(0, round((end - t) * rate))
                pcm = pcm[:n * block]
            # где по времени должен начаться этот пакет в записи
            expected = self.start_pc + self.frames_out / rate
            if not self._started:
                if t + n / rate > self.start_pc:  # пакеты до начала записи пропускаем
                    skip = max(0, round((self.start_pc - t) * rate))
                    lead = max(0, round((t - self.start_pc) * rate))
                    if lead:
                        self._emit(bytes(lead * block))
                    self._emit(pcm[skip * block:])
                    self._started = True
            else:
                gap = t - expected
                if gap > GAP_FILL:  # пропуск в звуке — вставляем тишину нужной длины
                    self._emit(bytes(round(gap * rate) * block))
                    self.gaps_filled += 1
                self._emit(pcm)
            cap(5, [U32_P], ctypes.byref(nxt))

    def _pad_silence(self, until):
        """Дописывает тишину до момента until, чтобы звук не отставал от картинки."""
        n = round((until - self.start_pc) * self.rate) - self.frames_out
        if n > 0:
            self._emit(bytes(n * self.block))
            self._started = True

    def _capture(self):
        ole32.CoInitializeEx(None, 0)
        sess, self._started = None, False
        try:
            try:
                self._pipe = create_private_pipe(self.pipe_path)
                sess = self._open_session()
            except Exception as e:  # нет устройства, нет доступа и т.п.
                with self._lock:
                    self._ready.set()
                    if not self.lost:  # запись ещё не пошла — честно сообщаем, что звука нет
                        self.error = e
                        if self._pipe is not None:
                            _winapi.CloseHandle(self._pipe)
                            self._pipe = None
                        return
            with self._lock:
                self._ready.set()
                self._fixed = True
                self.lost = sess is None

            next_check = time.monotonic() + 1
            while not self._stop:
                try:
                    if sess is None:
                        self._pad_silence(time.perf_counter() - PAD_DELAY)
                        time.sleep(0.25)
                        if self._stop:
                            break
                        sess = self._open_session()
                        self.reopened += 1
                        self.lost = False
                    sess.feed_silence()
                    self._drain(sess)
                    if time.monotonic() >= next_check:  # Windows переключила звук или вернулся выбранный микрофон
                        next_check = time.monotonic() + 1
                        wanted = self._wanted_id()
                        if wanted and wanted != sess.id:
                            raise OSError("устройство сменилось")
                    time.sleep(0.004)
                except OSError:  # устройство пропало посреди записи — ищем его снова
                    if sess:
                        sess.close()
                    sess, self.lost, self.level = None, True, 0.0
            # остановка: забираем хвост до момента stop_pc и добиваем тишиной до него же,
            # чтобы звук в файле был ровно той же длины, что и запись
            if sess:
                time.sleep(0.03)
                try:
                    self._drain(sess)
                except OSError:
                    pass
            if self.stop_pc is not None:
                self._pad_silence(self.stop_pc)
        except Exception as e:
            self.error = e
        finally:
            self._stop = True
            self._done = True
            self._has_data.set()
            if sess:
                sess.close()
            ole32_void.CoUninitialize()


class _Session:
    """Одно включённое устройство: от Start до Stop. close() обязательно выключает его."""

    def __init__(self, owner, dev):
        self.objs, self.silence, self.cli = [dev], None, None
        try:
            self.id = _device_id(dev)
            owner.device_name = _device_text(dev, PKEY_FriendlyName)
            self.cli = owner._open_client(dev)
            self.objs.append(self.cli)
            cap = ctypes.c_void_p()
            self.cli(14, [ctypes.POINTER(GUID), PVOID_P], ctypes.byref(IID_IAudioCaptureClient), ctypes.byref(cap))
            self.cap = Com(cap)
            self.objs.append(self.cap)
            if owner.loopback:
                cli, render, size = owner._open_silence_player(dev)
                self.objs += [cli, render]
                self.silence = (cli, render, size)
                self.feed_silence()
                cli(10, [])  # Start
            self.cli(10, [])  # Start
        except BaseException:
            self.close()
            raise

    def feed_silence(self):
        if self.silence:
            AudioCapture._feed_silence(*self.silence)

    def close(self):
        for cli in (self.cli, self.silence and self.silence[0]):
            try:
                if cli:
                    cli(11, [])  # Stop
            except OSError:
                pass
        for o in reversed(self.objs):
            try:
                o.release()
            except Exception:
                pass
        self.objs, self.silence, self.cli = [], None, None
