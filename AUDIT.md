# QueryGuard 0.3.1 audit / Аудит QueryGuard 0.3.1

## English

Audit scope: the WinUI application, Ollama boundary, prompt construction, SQL validation, UI state, build scripts, installer, and direct/transitive NuGet dependencies.

### Security fixes

- **Medium — read-only policy bypass:** the old check trusted the outer `Statement.Select` AST type. PostgreSQL/SQL Server `SELECT INTO` and privileged functions such as `pg_read_file`, DuckDB `read_csv`/`read_parquet`, and comparable external-source functions could pass. The validator now inspects a comment/string-masked statement and blocks write keywords, `SELECT INTO`, and known file/network/external-source functions. Regression checks cover allowed literals and rejected side effects.
- **Low — installer supply chain:** the old installer executed `irm https://ollama.com/install.ps1 | iex`. Version 0.3.1 downloads the official `OllamaSetup.exe`, requires a valid Authenticode signature whose publisher contains `Ollama`, runs it only after verification, and removes the temporary file.

### Reliability fixes

- Ollama responses are capped at 4 MiB and generated SQL at 32,000 characters.
- Malformed Ollama status JSON now produces a safe offline state instead of escaping an async UI event.
- Model detection uses an exact case-insensitive tag match.
- DDL/task values are JSON-escaped in the prompt, preventing delimiter injection.
- Generation captures the selected model, dialect, language, and safety mode and locks inputs until completion.
- Editing the DDL, task, dialect, or safety mode invalidates the previous result and disables copying.
- A repair result replaces the first result only when its validation score improves.
- The model picker no longer shows a persistent Ollama notice when the selected model is ready.

### Verification

- Validator regression executable: passed.
- Release x64 WinUI build: passed with 0 warnings and 0 errors.
- WinUI process smoke test: window opened, remained responsive, and exited cleanly.
- NuGet advisory check against nuget.org: no vulnerable direct or transitive packages reported.
- Local Ollama API: reachable. Only cloud model tags were installed during the audit, so a multi-gigabyte local model was not downloaded and a complete local generation round-trip was not run.

QueryGuard still does not execute SQL or connect to a database. Validation is a conservative safety layer, not proof of business correctness; production use should retain human review and a least-privilege read-only database role.

## Русский

Объём аудита: приложение WinUI, граница с Ollama, формирование промпта, проверка SQL, состояние интерфейса, сценарии сборки, установщик, прямые и транзитивные зависимости NuGet.

### Исправления безопасности

- **Средний риск — обход режима «только чтение»:** прежняя проверка доверяла внешнему типу AST `Statement.Select`. Поэтому `SELECT INTO` PostgreSQL/SQL Server и привилегированные функции наподобие `pg_read_file`, DuckDB `read_csv`/`read_parquet` и аналогичные внешние источники могли пройти проверку. Теперь валидатор анализирует запрос с замаскированными строками и комментариями и блокирует изменяющие операторы, `SELECT INTO`, файловые, сетевые и внешние функции. Добавлены регрессионные проверки опасных конструкций и допустимых строковых литералов.
- **Низкий риск — цепочка поставки установщика:** прежний установщик выполнял `irm https://ollama.com/install.ps1 | iex`. В 0.3.1 загружается официальный `OllamaSetup.exe`, проверяется действительная подпись Authenticode с издателем `Ollama`, и только после этого запускается файл; временная копия удаляется.

### Исправления надёжности

- Ответ Ollama ограничен 4 МиБ, создаваемый SQL — 32 000 символов.
- Повреждённый JSON статуса Ollama переводит приложение в безопасное состояние offline и не прерывает асинхронный обработчик UI.
- Наличие модели определяется точным сравнением тега без учёта регистра.
- DDL и задача передаются в промпт как JSON-экранированные значения, поэтому не могут закрыть служебный раздел промпта.
- При запуске фиксируются выбранные модель, диалект, язык и режим безопасности; элементы ввода блокируются до завершения.
- Изменение DDL, задачи, диалекта или режима безопасности помечает старый результат устаревшим и запрещает копирование.
- Исправленный моделью вариант заменяет первый только при улучшении оценки валидатора.
- При готовой выбранной модели уведомление Ollama полностью скрыто.

### Проверено

- Исполняемые регрессионные проверки валидатора: успешно.
- Release-сборка WinUI x64: 0 предупреждений, 0 ошибок.
- Smoke-тест процесса WinUI: окно открылось, отвечало системе и корректно завершилось.
- Проверка NuGet по актуальной базе nuget.org: уязвимых прямых и транзитивных пакетов не найдено.
- Локальный API Ollama доступен. Во время аудита были установлены только cloud-теги, поэтому многогигабайтная локальная модель не загружалась и полный локальный цикл генерации не выполнялся.

QueryGuard по-прежнему не исполняет SQL и не подключается к базе данных. Валидация — консервативный защитный слой, но не доказательство корректности бизнес-смысла; для рабочих систем необходимы проверка специалистом и учётная запись БД с минимальными правами только на чтение.
