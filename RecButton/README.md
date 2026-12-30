# Rec Button · Кнопка записи

![The button: waiting and recording](docs/preview.png)

[English](#english) · [Русский](#русский)

## English

A small dark button that stays on top of all windows. The camera on the left takes a screenshot, the red dot on the right records the screen with sound. The button itself does not appear in your videos or screenshots.

The menu is in Russian; the names below are given with a translation.

### Install

You need 64-bit Windows 10 or 11 and [Python 3.11 or newer](https://www.python.org/downloads/) (x64).

1. Press **Download** under Rec Button on the main page of the collection, then right-click the archive and choose **Extract All**.
2. Install Python. If its installer offers **Add python.exe to PATH**, tick it.
3. Open the extracted folder, click its address bar, type `powershell` and press Enter.
4. In the window that opens, run:

```powershell
python install_autostart.py
```

The installer copies the button to `%LOCALAPPDATA%\Programs\RecButton`, adds it to Windows startup and starts it. If ffmpeg is not there yet, it downloads it once from pypi.org (37 MB).

### Use

| Action | Result |
|---|---|
| Red dot or **Ctrl+Alt+R** | start recording; press again to stop and save |
| Camera or **Ctrl+Alt+S** | screenshot: saved as PNG and copied, paste with Ctrl+V |
| Drag | move the button |
| Right-click | menu |

Files go to **Videos → Записи экрана** (Screen recordings).

### Choose a microphone

1. Connect the microphone. For Bluetooth, turn the headset on; if it is new, pair it with **Микрофон → Подключить Bluetooth…** (Microphone → Connect Bluetooth).
2. Right-click the button and open **Микрофон** (Microphone).
3. Pick one:
   - **Не записывать**: no microphone, computer sound only
   - **Как в Windows**: whatever Windows uses by default
   - a specific microphone; Bluetooth ones are marked **· Bluetooth**

The choice is remembered. You can't change it while recording.

While recording, a microphone icon is shown next to the timer. **It turns green when the microphone hears sound**, so say a word and check.

| Yellow text | Meaning |
|---|---|
| **другой микрофон** (another microphone) | the chosen one is not available, the Windows default is being recorded |
| **ищу микрофон** (looking for the microphone) | it is connecting or has dropped out; silence is written until it is back |
| **микрофон молчит** (microphone is silent) | no signal at all: check the mute button and Windows Settings → Privacy & security → Microphone |
| **без микрофона** (no microphone) | no microphone could be opened |

**Bluetooth and sound quality.** When a Bluetooth headset's microphone is on, many headsets switch to call mode, and music in them sounds worse. This is how Bluetooth works. For good sound in the headphones, record with the laptop's own microphone or a USB one.

### Safety

- Nothing is sent anywhere. The button does not use the network; only the installer does, once, to get ffmpeg.
- The microphone is on only while recording, and only if you chose one.
- ffmpeg is accepted only if its SHA-256 fingerprint matches the official package. It is checked at every start and cannot be replaced while the button runs.
- Screenshots are marked so that Windows does not upload them to the cloud clipboard.
- The screen is recorded as it is. Close passwords and private chats before you start.

### Update and remove

- **Update:** replace the files in this folder and run `python install_autostart.py` again. Settings are kept.
- **Remove:** choose **Выход** (Exit) in the menu, run the command below, then delete `%LOCALAPPDATA%\Programs\RecButton`. Your videos stay.

```powershell
python install_autostart.py --remove
```

## Русский

Маленькая тёмная кнопка поверх всех окон. Фотоаппарат слева делает снимок экрана, красная точка справа записывает экран со звуком. Сама кнопка в видео и на снимки не попадает.

### Установка

Нужны 64-разрядная Windows 10 или 11 и [Python 3.11 или новее](https://www.python.org/downloads/) (x64).

1. На главной странице подборки нажмите **Скачать** в разделе «Кнопка записи», затем правой кнопкой по архиву → **Извлечь все**.
2. Установите Python. Если установщик предложит **Add python.exe to PATH**, поставьте галочку.
3. Откройте распакованную папку, щёлкните по адресной строке, напишите `powershell` и нажмите Enter.
4. В открывшемся окне выполните:

```powershell
python install_autostart.py
```

Установщик скопирует кнопку в `%LOCALAPPDATA%\Programs\RecButton`, добавит её в автозагрузку и запустит. Если ffmpeg ещё нет, он один раз скачает его с pypi.org (37 МБ).

### Как пользоваться

| Действие | Что делает |
|---|---|
| Красная точка или **Ctrl+Alt+R** | начать запись; ещё раз — остановить и сохранить |
| Фотоаппарат или **Ctrl+Alt+S** | снимок экрана: сохраняется в PNG и копируется, вставить — Ctrl+V |
| Перетаскивание | передвинуть кнопку |
| Правая кнопка мыши | меню |

Файлы лежат в папке **Видео → Записи экрана**.

### Как выбрать микрофон

1. Подключите микрофон. Для Bluetooth включите гарнитуру; если она новая, сначала добавьте её через **Микрофон → Подключить Bluetooth…**
2. Нажмите на кнопку правой кнопкой мыши и откройте **Микрофон**.
3. Выберите:
   - **Не записывать**: только звук компьютера
   - **Как в Windows**: микрофон, который Windows использует по умолчанию
   - конкретный микрофон; Bluetooth-устройства помечены **· Bluetooth**

Выбор запоминается. Во время записи поменять его нельзя.

Во время записи рядом с таймером виден значок микрофона. **Он зеленеет, когда микрофон слышит звук**: скажите пару слов и проверьте.

| Жёлтая надпись | Что значит |
|---|---|
| **другой микрофон** | выбранный недоступен, пишется микрофон Windows по умолчанию |
| **ищу микрофон** | он подключается или пропал; пока его нет, пишется тишина |
| **микрофон молчит** | сигнала нет совсем: проверьте кнопку отключения звука и «Параметры Windows → Конфиденциальность и защита → Микрофон» |
| **без микрофона** | ни один микрофон открыть не удалось |

**Bluetooth и качество звука.** Когда включён микрофон Bluetooth-гарнитуры, многие гарнитуры переходят в режим звонка, и музыка в них звучит хуже. Так устроен Bluetooth. Если нужен хороший звук в наушниках, записывайте голос встроенным или USB-микрофоном.

### Безопасность

- Ничего никуда не отправляется. Кнопка не пользуется сетью; интернет нужен только установщику, один раз, для ffmpeg.
- Микрофон включён только во время записи и только если вы его выбрали.
- ffmpeg принимается, только если его отпечаток SHA-256 совпал с официальным пакетом. Отпечаток сверяется при каждом запуске, а пока кнопка работает, файл нельзя подменить.
- Снимки помечены так, чтобы Windows не отправляла их в облачный буфер обмена.
- Экран записывается как есть. Перед записью закройте пароли и личную переписку.

### Обновление и удаление

- **Обновить:** замените файлы в этой папке и снова выполните `python install_autostart.py`. Настройки сохранятся.
- **Удалить:** выберите в меню **Выход**, выполните команду ниже и удалите папку `%LOCALAPPDATA%\Programs\RecButton`. Видео останутся.

```powershell
python install_autostart.py --remove
```
