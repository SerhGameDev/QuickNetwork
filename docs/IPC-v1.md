# QuickNetwork.IPC.v1

Локальный Windows named pipe `QuickNetwork.IPC.v1`, server `.`.
Desktop — единственный владелец измерений, геолокации и настройки видимости.
Сервер создаёт канал с DACL текущего SID и `PIPE_REJECT_REMOTE_CLIENTS`;
клиент использует `PipeOptions.CurrentUserOnly`. Процессы работают с одинаковыми
правами обычного пользователя. До 4 клиентов, 3 секунды на запрос, 16 КиБ,
UTF-8 NDJSON без BOM, LF или CRLF, один запрос и ответ на соединение.

```json
{"version":1,"id":"req-1","method":"getStatus","params":{}}
{"version":1,"id":"req-1","ok":true,"result":{"protocolVersion":1,"ipVisible":false,"publicIp":null,"countryCode":null,"countryName":null,"downBytesPerSecond":null,"upBytesPerSecond":null,"lastUpdatedUtc":null,"connectionState":"unknown","dataState":"unavailable"}}
{"version":1,"id":"req-1","ok":false,"error":{"code":"BAD_REQUEST","message":"BAD_REQUEST"}}
```

`id`: 1–64 символа; глубина JSON до 8. Неизвестные/лишние поля отклоняются.
При malformed JSON `id` может быть null. Oversize, неверный UTF-8 и timeout закрывают соединение.

| method | params | result |
|---|---|---|
| getStatus | `{}` | Snapshot без внешнего запроса |
| refresh | `{}` | Текущий snapshot, обновление асинхронно и с rate limit |
| setIpVisibility | `{"visible":false}` | Snapshot после изменения текущего сеанса |
| getPublicIp | `{}` | `{publicIp,lastUpdatedUtc}` только при fresh; иначе NOT_AVAILABLE |
| openSettings | `{}` | `{"opened":true}` |

`startSpeedTest` и неизвестные методы возвращают UNKNOWN_METHOD.
Коды: BAD_REQUEST, UNSUPPORTED_VERSION, UNKNOWN_METHOD, NOT_AVAILABLE.
BUSY/INTERNAL_ERROR зарезервированы; при занятых четырёх экземплярах клиент
ограничивает время подключения. Сырые запросы и ответы не логируются.

Числа скорости — конечные неотрицательные байты/сек либо null. Нулевой трафик — 0.
`lastUpdatedUtc` относится к геолокации, ISO 8601 UTC либо null.
`connected` означает успешный HTTPS-запрос геолокации; наличие адаптера само по
себе не подтверждает интернет. `disconnected` — нет выбранного активного интерфейса;
`unknown` — доступ в интернет не подтверждён. `fresh/stale/unavailable` — возраст IP/страны.

Когда `ipVisible=false`, publicIp в snapshot всегда null. Клиент дополнительно
редактирует даже ошибочный ответ сервера. `getPublicIp` — только для явного действия
с подтверждением, никогда для фонового обновления. Это визуальная приватность,
не защита от доверенного процесса того же пользователя. Уже отправленные IPC-ответы
невозможно отозвать; клиент обновляет видимый статус примерно раз в секунду.
