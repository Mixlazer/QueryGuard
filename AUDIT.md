# QueryGuard 0.3.2 · Functional audit / Проверка работоспособности

## English

The Windows x64 client and test runner now use the same Ollama JSON schema, SQL validator and single repair attempt. Expected terms are evaluated separately and are never given to the model. The live suite runs 30 tasks on a synthetic five-table schema for each dialect. It records generated SQL, errors and repairs. The separate offline suite accepts 30 valid statements and rejects 10 invalid or unsafe statements per dialect. All 280 offline cases and the additional regression checks passed.

- A cold local request took 2 minutes 50 seconds and returned HTTP 200. Subsequent early responses took about 1–2 seconds. The earlier run had no per-request timing, so it could not establish a five-minute timeout.
- Tested Russian generation, English language switching, cancellation, retry, the missing-model notice, and invalidation of existing SQL on model or question changes in WinUI. Switching language refreshes validator messages. Generated explanations keep their original language until the next generation.
- Fixed schema resolution in joins, nested queries, CTEs and function arguments. Added checks for mixed aggregation, SQL Server pagination and Oracle time units. Unrequested row limits and possible loss of detail trigger warnings.
- The release build and Inno Setup compilation succeeded without a local icon file. The model setup script recognized the installed tag and skipped downloading it. A clean Windows install, a multi-gigabyte download, and the other three model options were outside this run.

## Русский

Клиент Windows x64 и программа тестирования используют общую схему JSON, общий валидатор и одну попытку исправления. Тест сверяет ожидаемые элементы SQL отдельно и не передаёт их модели. Для каждого диалекта предусмотрено 30 задач по схеме из пяти вымышленных таблиц. Отдельный автономный набор проверяет по 30 корректных и 10 ошибочных или опасных запросов. Все 280 проверок и дополнительные регрессионные тесты прошли.

- Первый запрос к локальной модели завершился с HTTP 200 за 2 минуты 50 секунд. Несколько следующих ответов заняли около 1–2 секунд. В прежнем прогоне время отдельных запросов не фиксировалось, поэтому вывод о пятиминутном тайм-ауте был преждевременным.
- В окне WinUI проверены генерация по русскому вопросу, переключение на английский, отмена, повторный запуск, сообщение об отсутствующей модели и сброс устаревшего SQL после смены модели или правки вопроса. При смене языка обновляются сообщения валидатора. Язык пояснения модели меняется при следующей генерации.
- Исправлена проверка полей в соединениях, подзапросах, CTE и аргументах функций. Добавлены проверки группировки, пагинации SQL Server и единиц времени Oracle. Если модель ограничила выборку или могла свернуть отдельные строки в общий итог, приложение выдаёт предупреждение.
- Приложение и установщик собрались без локального файла иконки. Сценарий установки распознал уже загруженную модель и пропустил скачивание. Установка на чистую Windows, повторная загрузка многогигабайтной модели и остальные три модели не проверялись.

## Live results / Результаты с локальной моделью

| Dialect / Диалект | qwen3.5:4b | Rows and values / Строки и значения |
|---|---:|---:|
| PostgreSQL | 30/30 | — |
| MySQL | 30/30 | — |
| MariaDB | 30/30 | — |
| SQL Server | 30/30 | — |
| SQLite | 30/30 | 30/30 |
| Oracle | 30/30 | — |
| DuckDB | 30/30 | 30/30 |

`OLLAMA qwen3.5:4b (all): 210/210 passed, 7 repaired, 0 failed in 0:04:03,9025647.`

The benchmark checks response format, the validator and required SQL terms. A prior DuckDB query copied a placeholder instead of replacing two null emails with the requested literal. We removed the placeholder from the prompt and tightened the exact-literal check. For SQLite 3.50.4 and DuckDB 2.0.1 we separately ran the generated queries in memory on synthetic records, checking row counts and selected values. No other database server was used. These results do not certify business correctness.

One example of the limit is Oracle task 11. The model inferred `'PAID'` from “paid order”. The DDL does not define status values. A database storing `'paid'` with case-sensitive comparison would return different results. Specify the exact value and case in the question.

The UI rejected a DDL containing only a comment and kept copying disabled. Simulated test and publish failures stopped packaging under both Windows PowerShell and PowerShell 7.

Тест проверяет формат ответа модели, ошибки валидатора и наличие ожидаемых элементов SQL. В предыдущем прогоне DuckDB модель скопировала пример из подсказки вместо нужной строки для двух пустых адресов. Убрали пример и добавили проверку точного значения. Для SQLite 3.50.4 и DuckDB 2.0.1 отдельно выполнили запросы на вымышленных данных в памяти и сверили количество строк и контрольные значения. К остальным СУБД не подключались. Тесты не гарантируют соответствие бизнес-задаче.

Пример ограничения — задача № 11 для Oracle. По словам «оплаченный заказ» модель выбрала статус `'PAID'`. В DDL список статусов не задан. Если в базе хранится `'paid'` и сравнение учитывает регистр, результат будет другим. В таких случаях указывайте точное значение и регистр в вопросе.

Интерфейс отклонил схему из одного комментария и оставил копирование выключенным. В Windows PowerShell и PowerShell 7 имитация ошибок тестов и публикации остановила сборку до создания установщика.

## 0.3.1 · Previous audit / Предыдущий аудит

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

- Deep validator matrix: 280/280 checks passed — 30 accepted and 10 rejected queries for each of PostgreSQL, MySQL, MariaDB, Microsoft SQL Server, SQLite, Oracle, and DuckDB, plus boundary regressions.
- The matrix covers joins, CTEs, aggregates, windows, date functions, pagination, quoting, dialect-specific syntax, unknown tables/columns, multi-statement output, unsafe DML/DDL, external-source functions, literal/comment masking, Oracle `DUAL`, and oversized SQL.
- Release x64 WinUI build: passed with 0 warnings and 0 errors.
- WinUI process smoke test: window opened, remained responsive, and exited cleanly.
- NuGet advisory check against nuget.org: no vulnerable direct or transitive packages reported.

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

- Глубокая матрица валидатора: 280/280 проверок — по 30 допустимых и 10 отклоняемых запросов для PostgreSQL, MySQL, MariaDB, Microsoft SQL Server, SQLite, Oracle и DuckDB, а также граничные регрессии.
- Матрица покрывает JOIN, CTE, агрегации, оконные функции, даты, пагинацию, кавычки и диалектный синтаксис, неизвестные таблицы и поля, несколько операторов, опасные DML/DDL, внешние источники, маскирование литералов/комментариев, Oracle `DUAL` и слишком длинный SQL.
- Release-сборка WinUI x64: 0 предупреждений, 0 ошибок.
- Smoke-тест процесса WinUI: окно открылось, отвечало системе и корректно завершилось.
- Проверка NuGet по актуальной базе nuget.org: уязвимых прямых и транзитивных пакетов не найдено.

QueryGuard по-прежнему не исполняет SQL и не подключается к базе данных. Валидация — консервативный защитный слой, но не доказательство корректности бизнес-смысла; для рабочих систем необходимы проверка специалистом и учётная запись БД с минимальными правами только на чтение.
