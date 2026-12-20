# Крупный шрифт (KrupnyShrift)

Программа для людей с плохим зрением: меняет размер/вид системных шрифтов Windows (имена файлов в Проводнике и на рабочем столе, меню, заголовки, сообщения, подсказки). Один .exe на C# WinForms, .NET Framework 4.x (есть в любой Windows), без установки.

## Файлы
- `src/NativeFonts.cs` — SystemParametersInfo: NONCLIENTMETRICS + шрифт значков; `Compute` (чистый расчёт), `Apply`, резервная копия в `%APPDATA%\KrupnyShrift\backup_*`.
- `src/ExplorerRestart.cs` — перезапуск Проводника через Restart Manager (кнопка после применения): открытые папки не пересчитывают высоту строк под новый шрифт.
- `src/MainForm.cs` — интерфейс (крупный, всё на FlowLayoutPanel), кнопки «Помощь проекту» и «Контакты».
- `src/Updater.cs` — самообновление: `releases/latest` репозитория `OlegChe77/krupny-shrift`, ZIP качается в `update\` рядом с программой, свой .exe переименовывается в `.old`, новые файлы кладутся на место, новая версия запускается и при старте удаляет `.old` и `update\`. `/apply-update` — только для обновления со старой 1.0. Ключ `/update` — обновиться без окна (для проверки).
- `src/Program.cs` — вход; `/selftest <папка>` — проверка без записи в систему (report.txt + form.png).
- `VERSION` → при сборке пишется `src/Version.g.cs`.
- `tools/make_icon.ps1` — рисует `assets/app.ico`.

## Команды
- Сборка: `powershell -ExecutionPolicy Bypass -File build.ps1` → `dist\KrupnyShrift\` и `dist\KrupnyShrift-<версия>.zip`.
- Проверка: `dist\KrupnyShrift\KrupnyShrift.exe /selftest <папка>`.
- Релиз: тег `v<VERSION>`, к релизу приложить ZIP из `dist`.

## Подводные камни
- csc из .NET 4 — только C# 5 (нет `$"..."`, `?.`, `nameof`, `=>`-членов).
- Процесс DPI-aware (манифест) — высоты шрифтов в пикселях при системном DPI. Формулы `Compute` при 9 пт Segoe UI дают ровно стандарт Win10 (заголовок 22, меню 19) — selftest это сверяет.
- SPI_GET возвращает iCaptionWidth=36 (поправка темы), а в реестре хранится 22 — ставим ширину = высоте, как в реестре.
- У CheckBox с Appearance.Button AutoSize считает неверно — размер задаётся вручную.
- build.ps1 и tools/*.ps1 — только ASCII (PowerShell 5.1 читает без BOM как ANSI).
- SPIF_SENDCHANGE не использовать: рассылка ждёт каждое окно без таймаута и навсегда виснет на зависшем (приостановленные «Параметры»). Пишем с SPIF_UPDATEINIFILE, затем `Notify` — SendMessageTimeout с SMTO_ABORTIFHUNG. Шрифт значков пишется первым (SPI_SETICONMETRICS — вместе с расстоянием между значками, `Spacing`: при 9 пт = 75x75).
- SPI_SETNONCLIENTMETRICS сама перерисовывает все окна и может висеть на чужом зависшем окне — каждый шаг идёт в отдельном потоке с ограничением по времени (`Step`), ход пишется в `%APPDATA%\KrupnyShrift\log.txt`.
- Из Git Bash ключ `/selftest` превращается в путь Git — запускать из PowerShell.
- Bitdefender (ATC) удалял программу при старой схеме обновления: .exe из %TEMP% ждёт чужой процесс и перезаписывает его .exe. Не возвращать её; не запускать .exe из %TEMP%. Сведения о файле — `src/AssemblyInfo.cs`.
- Не тестировать Apply на машине разработчика без спроса — меняет шрифты системы.
