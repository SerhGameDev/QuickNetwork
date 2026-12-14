# QuickNetwork

Лёгкий сетевой монитор для **Windows 11 x64**: текущая скорость приёма и отдачи,
публичный IP и предполагаемая страна выхода в интернет. Работает в системном
трее; по выбору показывает компактную мини-панель **над** панелью задач.
Дополнительное расширение PowerToys Command Palette управляет тем же Desktop через локальный IPC.

**Предварительный выпуск 0.1.0.** Desktop запускается и устанавливается без прав
администратора. Расширение собрано и упаковано, но не имеет доверенной подписи MSIX:
для него предоставляется отдельный dev-дистрибутив. Полный список проверок и
ограничений — [Testing.md](docs/Testing.md).

## Скачать и установить

**[Скачать установщик QuickNetwork-Setup-win-x64.exe](https://github.com/SerhGameDev/QuickNetwork/releases/download/v0.1.0/QuickNetwork-Setup-win-x64.exe)**

Все файлы и SHA-256: **[GitHub Releases](https://github.com/SerhGameDev/QuickNetwork/releases/tag/v0.1.0)**.

1. Скачайте установщик, сравните SHA-256 с `SHA256SUMS.txt` из релиза.
2. Запустите EXE и подтвердите установку в его окне. Это самостоятельная сборка:
   устанавливать .NET, Visual Studio или PowerToys для Desktop не нужно.
3. Программа устанавливается в `%LOCALAPPDATA%\Programs\QuickNetwork` и создаёт
   ярлык **QuickNetwork** в меню «Пуск». Откройте его.
4. В настройках выберите `Tray only`, `Compact` или `Expanded`.
   Автозапуск включается отдельно, по умолчанию выключен.

Альтернатива: распакуйте `QuickNetwork-Desktop-win-x64.zip`, затем запустите
`Install-QuickNetwork.cmd` или в PowerShell:

```powershell
.\Install-QuickNetwork.ps1 -Launch
# По желанию:
.\Install-QuickNetwork.ps1 -AutoStart -Launch
# Предварительный просмотр действий:
.\Install-QuickNetwork.ps1 -WhatIf
```

EXE — оболочка того же проверяемого PowerShell-установщика. Он не меняет Execution
Policy и не обходит её. Если Windows блокирует загруженный файл, сначала проверьте
источник и контрольную сумму; решение о разрешении запуска принимает пользователь.
При политике, запрещающей неподписанные скрипты, потребуется подписанный выпуск
или разрешённый администратором способ запуска. **Релиз не подписан Authenticode**;
SmartScreen может сообщить о неизвестном издателе. Защиту Windows отключать не нужно.

Повторная установка обновляет собственные файлы с проверкой SHA-256 и staging,
сохраняет настройки. Понижение версии блокируется. Чужие файлы в каталоге установки
не перезаписываются. ZIP можно также использовать без установки: `app\QuickNetwork.exe`.

## Что делает приложение

- Считает реальный трафик одного сетевого интерфейса по системным счётчикам,
  включая трафик локальной сети. Это **не Speedtest** и не скорость тарифа.
- Auto выбирает интерфейс через Windows `GetBestInterfaceEx`; Manual позволяет
  выбрать VPN или другой адаптер, Physical — Ethernet/Wi-Fi. Трафик VPN и
  физического адаптера не суммируется. Если маршрут не определён, выводится `—`.
- Показывает Б/с, КБ/с, МБ/с, ГБ/с либо биты/с. Используется основание 1000.
- Получает внешний IP и страну через HTTPS `ipwho.is` при запуске и затем раз
  в 5 минут; интервал настраивается. Ручное обновление ограничено одним запросом
  в минуту; ошибки вызывают backoff, `Retry-After` учитывается.
- Страна — география IP выхода, а не физическое местоположение. При split-tunnel
  VPN или прокси выход других приложений может отличаться.
- При недоступных данных показывает `—`, `stale` или `unavailable`, не подставляет
  выдуманные значения.

## Приватность и управление

IP **скрыт при каждом запуске**, даже если в предыдущем сеансе был открыт.
Скрытие немедленно убирает его из окон Desktop и новых обычных ответов IPC.
IP не записывается в настройки или логи; в памяти сохраняется максимум на час
без успешного обновления. Геосервис видит внешний IP запроса; запросы можно отключить
в настройках независимо от видимости адреса. Дополнительные идентификаторы не отправляются.

Левый клик по значку открывает сведения, правый — меню. Копирование скрытого IP
требует подтверждения; буфер обмена после этого доступен другим приложениям.
Программа не очищает уже сделанные скриншоты или ранее скопированный адрес.

По умолчанию: `Ctrl+Alt+Shift+I` — видимость IP, `Ctrl+Alt+Shift+N` — настройки.
Буквы можно изменить или отключить хоткеи; конфликты показываются в настройках.
Окна поддерживают Tab, Shift+Tab, Enter и Escape. Значок трея доступен через Win+B.
Если Windows скрыла значок, включите его через **Параметры → Персонализация →
Панель задач → Другие значки панели задач**.

Мини-панель пассивна: не перехватывает мышь и фокус, не изменяет Explorer,
не резервирует рабочую область. При автоскрытии панели задач она консервативно
скрывается полностью. В полноэкранных приложениях тоже скрывается. Только основной
монитор; безопасного автоматического встраивания между часами и кнопками нет.

## Удалить

**Параметры Windows → Приложения → Установленные приложения → QuickNetwork → Удалить**,
или выполните установленный скрипт:

```powershell
& "$env:LOCALAPPDATA\Programs\QuickNetwork\Uninstall-QuickNetwork.ps1"
# Для автоматизированного удаления с явным согласием:
& "$env:LOCALAPPDATA\Programs\QuickNetwork\Uninstall-QuickNetwork.ps1" -Confirm:$false
# Удалить также настройки:
& "$env:LOCALAPPDATA\Programs\QuickNetwork\Uninstall-QuickNetwork.ps1" -RemoveUserData
```

Также есть `Uninstall-QuickNetwork.cmd` в ZIP. Настройки
`%LOCALAPPDATA%\QuickNetwork\settings.json` по умолчанию сохраняются.
Удаление не затрагивает PowerToys, расширение Command Palette или общие runtime.
Повторное удаление безопасно. Для удаления **исходного проекта** отдельно удалите
папку `C:\GitHub\QuickNetwork`; это не удаляет установленную программу и репозиторий GitHub.

## PowerToys Command Palette

Отдельный архив `QuickNetwork-CommandPalette-Dev-win-x64.zip` содержит расширение,
unsigned MSIX и собственные Install/Uninstall-скрипты.
**[Подробная инструкция и ограничения](docs/CommandPalette.md)**.
Desktop не зависит от расширения. Команды: Network Status, Hide IP, Show IP,
Toggle IP, Copy IP, Refresh, Settings, Start. При выключенном Desktop расширение
показывает недоступность и предлагает запуск.

## Сборка

Исходники: `QuickNetwork.sln`, `src`, `tests`, `scripts`. SDK зафиксирован в
`global.json`: **.NET 10.0.405**, без preview. Desktop — WPF/WinForms tray,
расширение — официальный WinRT SDK PowerToys 0.2.0. Windows SDK metadata нужен
только для сборки расширения; инструменты упаковки приходят из NuGet.

```powershell
dotnet build QuickNetwork.sln -c Release
dotnet run --project tests/QuickNetwork.Tests -c Release
.\scripts\Build-QuickNetwork.ps1
.\scripts\Build-QuickNetwork-CommandPalette.ps1
# При запущенном Desktop:
dotnet run --project tests/QuickNetwork.Tests -c Release -- --integration
```

Mock-тесты запускайте при остановленном Desktop, поскольку используют тот же pipe.
Расширение собирается отдельным скриптом, чтобы отсутствие Windows SDK не мешало
сборке Desktop. Общие модели и клиент находятся в `QuickNetwork.Core`.
[Протокол IPC](docs/IPC-v1.md), [проверки](docs/Testing.md).

## Внешние источники

- [Документация ipwho.is](https://ipwhois.io/documentation): HTTPS, лимиты и условия;
  на момент разработки free endpoint — 1000 запросов/сутки на IP, без SLA.
- [Системные сетевые счётчики](https://learn.microsoft.com/en-us/dotnet/api/system.net.networkinformation.networkinterface.getipstatistics)
- [Выбор маршрута Windows](https://learn.microsoft.com/en-us/windows/win32/api/iphlpapi/nf-iphlpapi-getbestinterfaceex)
- [Официальный шаблон PowerToys](https://github.com/microsoft/PowerToys/tree/v0.93.0/src/modules/cmdpal/ExtensionTemplate/TemplateCmdPalExtension)

Лицензия MIT; атрибуция исходного шаблона — [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
