# Spiral Clock · Спиральные часы

![Ten styles / Десять стилей](docs/preview.png)

> *Beauty logs in as administrator.*<br>
> *Красота заходит сразу с правами администратора.*

[English](#english) · [Русский](#русский)

## English

A round desktop clock for Windows. The numbers 0 to 24 run along a spiral, and the hour hand slowly gets shorter through the day, its tip following that spiral. At midnight it springs from 24 back out to 0. Ten styles, from Roman marble to a galaxy.

### Download and run

1. On the main page of the collection, press **Download** under Spiral Clock.
2. Open Downloads, right-click the archive and choose **Extract All**. Don't run the clock from inside the ZIP: your settings won't be saved.
3. Move the extracted folder to where you want to keep it, for example Documents.
4. Open the folder and run **SpiralClock.exe**.

No installation or administrator rights needed. Works on 64-bit Windows 10 and 11.

**If Windows shows a warning.** The file is not digitally signed, so SmartScreen may say "Windows protected your PC". If you trust this repository, click **More info → Run anyway**. If you would rather not run a ready-made file, build it yourself from the source (see below).

### Controls

| Action | Result |
|---|---|
| Double-click | next era |
| Mouse wheel | size |
| Drag | move |
| Right-click | menu: style, language, size, opacity, autostart, exit |

To see the idea quickly, choose **Live a day in 30 seconds** in the menu.

### Update and remove

- **Update:** close the clock from its menu, download the ZIP again and replace `SpiralClock.exe`. Keep `настройки.ini`, which holds your style and position.
- **Remove:** untick "Start with Windows" in the menu if you turned it on, close the clock and delete the folder. The clock does not use the registry.

### Build from source

You only need the compiler that already comes with Windows. Open PowerShell in the clock folder and run:

```powershell
powershell -ExecutionPolicy Bypass -File .\src\build.ps1
```

### Authors

Vitali Colesnicenco: idea and concept. Claude (Anthropic's AI): design and code.

### License

Free to use, change and share, including commercially, under the [MIT License](LICENSE).

## Русский

Круглые часы для рабочего стола Windows. Цифры от 0 до 24 идут по спирали, а часовая стрелка за сутки постепенно укорачивается и ведёт кончиком по этой спирали. В полночь она вылетает от 24 обратно к 0. Десять стилей: от римского мрамора до галактики.

### Как скачать и запустить

1. На главной странице подборки нажмите **Скачать** в разделе «Спиральные часы».
2. Откройте «Загрузки», нажмите на архив правой кнопкой и выберите **Извлечь все**. Не запускайте часы прямо из архива: настройки не сохранятся.
3. Переместите распакованную папку туда, где она будет жить, например в «Документы».
4. Откройте папку и запустите **SpiralClock.exe**.

Установка и права администратора не нужны. Подходит 64-разрядная Windows 10 или 11.

**Если Windows показывает предупреждение.** Файл не имеет цифровой подписи, поэтому SmartScreen может написать «Система Windows защитила ваш компьютер». Если вы доверяете этому репозиторию, нажмите **Подробнее → Выполнить в любом случае**. Если не хотите запускать готовый файл, соберите его сами из исходников (см. ниже).

### Управление

| Действие | Что делает |
|---|---|
| Двойной клик | следующая эпоха |
| Колесо мыши | размер |
| Перетаскивание | перемещение |
| Правая кнопка | меню: стиль, язык, размер, прозрачность, автозапуск, выход |

Чтобы быстро увидеть принцип, выберите в меню **«Прожить сутки за 30 секунд»**.

### Обновление и удаление

- **Обновить:** закройте часы через меню, скачайте архив заново и замените `SpiralClock.exe`. Файл `настройки.ini` оставьте, в нём ваш стиль и положение часов.
- **Удалить:** снимите в меню галочку «Запускать вместе с Windows», если включали её, закройте часы и удалите папку. Реестр часы не используют.

### Сборка из исходников

Нужен только компилятор, который уже есть в Windows. Откройте PowerShell в папке с часами и выполните:

```powershell
powershell -ExecutionPolicy Bypass -File .\src\build.ps1
```

### Авторы

Vitali Colesnicenco: идея и концепция. Claude (ИИ компании Anthropic): дизайн и код.

### Лицензия

Часы можно свободно использовать, менять и распространять, в том числе в коммерческих целях: [лицензия MIT](LICENSE).
