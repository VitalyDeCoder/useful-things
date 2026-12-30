# Clean Desktop · Чистый стол

![Desktop 1 with icons, desktop 2 without](docs/preview.svg)

[English](#english) · [Русский](#русский)

## English

Windows shows the same icons on every virtual desktop. This small program gives you a really clean second desktop: switch to it and the icons disappear, switch back and they return.

Your files are not touched. Only the icons are hidden from view.

### Run

1. Press **Download** under Clean Desktop on the main page of the collection, then right-click the archive and choose **Extract All**.
2. Run **CleanDesktop.exe**. No installation or administrator rights needed; 64-bit Windows 10 or 11.
3. A small blue monitor appears near the clock, usually under the **^** arrow.

The file is not digitally signed, so Windows may show a warning. If you trust the source, click **More info → Run anyway**, or build it yourself (see below).

### Use

| Action | Result |
|---|---|
| **Win+Ctrl+D** | create a new desktop |
| **Win+Ctrl+→** / **Win+Ctrl+←** | switch between desktops |
| Left-click the blue monitor | show or hide the icons for now, until the next switch |
| Right-click the blue monitor | menu |

In the menu, tick the desktops that should be clean. By default it is every desktop except the first. The menu also has **Start with Windows**, the language, and **Exit**.

### Good to know

- **Exit** brings the icons back.
- If the program was ended in Task Manager while the icons were hidden, just run it again and go to the first desktop.
- If you turned icons off yourself in Windows (**View → Show desktop icons**), the program leaves them off.
- It does not use the network. Settings are kept in `settings.ini` next to the program.
- **To remove it:** untick **Start with Windows** if you turned it on, choose **Exit**, delete the folder.

### Build from source

You only need the compiler that comes with Windows. In PowerShell, in this folder:

```powershell
powershell -ExecutionPolicy Bypass -File .\src\build.ps1
```

## Русский

Windows показывает одни и те же значки на всех рабочих столах. Эта маленькая программа делает второй стол по-настоящему чистым: переключились на него — значки исчезли, вернулись — снова на месте.

Файлы она не трогает, значки просто не видны.

### Запуск

1. На главной странице подборки нажмите **Скачать** в разделе «Чистый стол», затем правой кнопкой по архиву → **Извлечь все**.
2. Запустите **CleanDesktop.exe**. Установка и права администратора не нужны; подходит 64-разрядная Windows 10 или 11.
3. Возле часов появится маленький синий монитор, обычно он под стрелкой **^**.

Файл без цифровой подписи, поэтому Windows может показать предупреждение. Если доверяете источнику, нажмите **Подробнее → Выполнить в любом случае** или соберите программу сами (см. ниже).

### Как пользоваться

| Действие | Что делает |
|---|---|
| **Win+Ctrl+D** | создать новый стол |
| **Win+Ctrl+→** / **Win+Ctrl+←** | переключиться между столами |
| Щелчок по синему монитору | временно показать или спрятать значки, до следующего переключения |
| Правая кнопка по синему монитору | меню |

В меню отметьте галочками столы, которые должны быть чистыми. Сначала это все столы, кроме первого. Там же **Запускать вместе с Windows**, язык и **Выход**.

### Полезно знать

- **Выход** возвращает значки.
- Если программу завершили в диспетчере задач, пока значки были спрятаны, запустите её снова и перейдите на первый стол.
- Если вы сами отключили значки в Windows (**Вид → Отображать значки рабочего стола**), программа их не включает.
- Сетью она не пользуется. Настройки лежат рядом, в файле `settings.ini`.
- **Удалить:** снимите галочку **Запускать вместе с Windows**, если включали её, выберите **Выход** и удалите папку.

### Сборка из исходников

Нужен только компилятор, который уже есть в Windows. В PowerShell, в этой папке:

```powershell
powershell -ExecutionPolicy Bypass -File .\src\build.ps1
```
