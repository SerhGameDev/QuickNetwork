# Расширение Command Palette — предварительная версия

Собрано на официальном шаблоне Microsoft PowerToys **v0.93.0**, SDK
`Microsoft.CommandPalette.Extensions 0.2.0`, Windows App SDK `1.7.250513003`.
Стабильный .NET SDK 10.0.405 заменяет preview-параметры старого шаблона.
Используются штатные WinRT COM server и `com.microsoft.commandpalette`.

## Установка

Обычная установка требует **MSIX с доверенной подписью**. В этом preview такой подписи нет.
`QuickNetwork.CommandPalette.unsigned.msix` нельзя выдавать за готовый подписанный установщик.
Не устанавливайте неизвестные сертификаты и не отключайте проверку подписей.

Для разработчиков: распакуйте `QuickNetwork-CommandPalette-Dev-win-x64.zip`
в постоянную папку, например `%LOCALAPPDATA%\Programs\QuickNetwork-CommandPalette-Dev`.
Нужны Windows 11 x64, PowerToys с Command Palette и самостоятельно включённый
режим разработчика Windows. Скрипт не включает его автоматически.

```powershell
.\Install-QuickNetwork-CommandPalette.ps1 -Development
```

Это штатная регистрация через `Add-AppxPackage -Register app\AppxManifest.xml`.
Не перемещайте папку после регистрации. Откройте Command Palette, выполните
`Reload`, найдите `QuickNetwork` / `Network Status`.
Для обычного подписанного выпуска:

```powershell
.\Install-QuickNetwork-CommandPalette.ps1 -SignedPackage .\QuickNetwork.CommandPalette.msix
```

Подписывать должен владелец сертификата, соответствующего `CN=SerhGameDev`.
`signtool sign` требует сертификат издателя и timestamp-сервис;
ключи и сертификаты в репозитории отсутствуют. Скрипт проверяет доверие и identity.

## Команды

- Network Status — страна, скрытый или явно открытый IP, текущий трафик.
- Network Hide IP / Show IP / Toggle IP — единая видимость Desktop.
- Network Copy IP — подтверждение перед копированием; видимость не меняется.
- Network Refresh — обновление геолокации Desktop, без Speedtest.
- Network Settings — настройки Desktop.
- Network Start — запуск только из штатного каталога установки Desktop.

Навигация: поиск, стрелки, Enter, Escape. Названия являются поисковыми командами,
а не обещанием отдельного синтаксиса `net ...` или глобальных алиасов.
Расширение не делает HTTP-запросов и не измеряет трафик самостоятельно.
После первого открытия страницы статус опрашивается раз в секунду до освобождения
расширения хостом. SDK 0.2.0 не предоставляет событие закрытия страницы;
это ограничение предварительной версии. Скрытие в Desktop отражается при следующем
опросе (обычно до секунды); уже отправленный ответ IPC нельзя отозвать.

## Удаление

```powershell
.\Uninstall-QuickNetwork-CommandPalette.ps1
```

Удаляется только точный пакет `SerhGameDev.QuickNetwork.CommandPalette`, publisher
`CN=SerhGameDev`. PowerToys и Desktop остаются. Затем выполните Reload.
После удаления регистрации dev-папку можно удалить вручную.
Windows может удалить изолированные данные пакета; расширение там не хранит настройки.

## Источники

- [Официальный шаблон v0.93.0](https://github.com/microsoft/PowerToys/tree/v0.93.0/src/modules/cmdpal/ExtensionTemplate/TemplateCmdPalExtension)
- [Создание и Deploy](https://learn.microsoft.com/en-us/windows/powertoys/command-palette/creating-an-extension)
- [Публикация](https://learn.microsoft.com/en-us/windows/powertoys/command-palette/publish-extension)
