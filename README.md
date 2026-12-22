# QueryGuard

[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

[English](#english) · [Русский](#russian)

<a id="english"></a>

## English

QueryGuard is a local Windows application that converts natural-language questions into SQL with Ollama and then validates the generated query independently. It uses a native WinUI 3 interface and keeps database schemas and prompts on the user's computer when a local Ollama model is selected.

![QueryGuard interface](preview.png)

## Why QueryGuard exists

Text-to-SQL output must not be trusted merely because it looks plausible. A query can be syntactically valid and still reference invented columns, mix SQL dialects, return duplicate rows, or modify data unexpectedly. QueryGuard therefore treats the model response as an untrusted candidate and only exposes it for copying after a separate validation pipeline.

QueryGuard does not connect to a production database and never executes the generated SQL.

## Features

- Native WinUI 3 interface with Mica, Fluent controls, Windows theme support, DPI scaling, and subtle transitions.
- In-app Russian/English language switch; model explanations follow the selected language.
- Local generation through the Ollama HTTP API.
- Model selector with independent availability checks and downloads.
- Explicit prompt contracts for every supported SQL dialect.
- Structured JSON output with deterministic generation settings.
- AST parsing in the selected dialect.
- Table and column checks within each SELECT, including aliases, subqueries, CTEs and ambiguous names.
- Cancel generation or a model download without closing the window. Changing the model or editing the input clears stale SQL.
- Read-only mode that accepts one `SELECT`/CTE and additionally blocks `SELECT INTO`, nested write operations, and known file, network, or external-source functions.
- Detection of common cross-dialect constructs such as `TOP`, `LIMIT`, `ILIKE`, PostgreSQL casts, and incompatible date functions.
- One automatic repair attempt: validator errors are returned to the model, and the corrected result is validated again.
- Copying remains disabled while blocking errors exist.
- Self-contained Windows build and an Inno Setup installer.

## Supported SQL dialects

| Database | Identifier style | Row limiting | Dialect-specific guidance |
|---|---|---|---|
| PostgreSQL | `"name"` | `LIMIT / OFFSET` | `ILIKE`, `DATE_TRUNC`, interval literals, PostgreSQL casts |
| MySQL | `` `name` `` | `LIMIT / OFFSET` | `DATE_SUB`, `DATE_FORMAT`, `GROUP_CONCAT` |
| MariaDB | `` `name` `` | `LIMIT / OFFSET` | MariaDB-compatible functions without MySQL-only assumptions |
| Microsoft SQL Server | `[name]` | `TOP` or `OFFSET … FETCH` | `GETDATE`, `DATEADD`, `DATEDIFF`, `BIT` booleans |
| SQLite | `"name"` | `LIMIT / OFFSET` | `date`, `datetime`, `strftime`, dynamic typing |
| Oracle | `"name"` | `FETCH FIRST` or `OFFSET … FETCH` | `SYSDATE`, `TRUNC`, `ADD_MONTHS`, `LISTAGG` |
| DuckDB | `"name"` | `LIMIT / OFFSET` | `QUALIFY`, `FILTER`, `GROUP BY ALL`, analytical functions |

## Supported Ollama models

| Model tag | Approximate download | Notes |
|---|---:|---|
| `qwen3.5:4b` | 3.4 GB | Default balanced option |
| `gemma4:e2b` | 7.2 GB | Larger local model |
| `nemotron-3-nano:4b` | 2.8 GB | Compact reasoning model |
| `qwen3.5:2b` | 2.7 GB | New compact Qwen 3.5 option for low-memory systems |

Models are downloaded separately. Installing one model does not download or replace the others.

## Validation pipeline

```text
Natural-language task + DDL schema
              │
              ▼
Dialect-specific system prompt
              │
              ▼
Ollama structured JSON response
              │
              ▼
Selected-dialect AST parser
              │
              ├── exactly one statement
              ├── SELECT-only policy
              ├── table and column checks against DDL
              └── cross-dialect heuristics
              │
              ▼
One repair attempt when errors exist
              │
              ▼
Validated SQL or a blocked result
```

The checks reduce syntax and schema hallucinations but cannot prove that a query expresses the intended business meaning. Review critical queries manually and test them against a non-production database with a read-only account.

## Installation

### Installer

Download [QueryGuard 0.3.2 for Windows x64](https://github.com/Mixlazer/QueryGuard/releases/download/v0.3.2/QueryGuard-Setup-0.3.2.exe) or build the installer locally. Run it to complete these steps.

1. installs QueryGuard for the current user;
2. downloads the official Ollama Windows installer when Ollama is absent, verifies its Authenticode publisher, and only then runs it;
3. downloads `qwen3.5:4b` if the model is missing and setup was started without `/SKIPMODEL=1`.

If Ollama is already installed, QueryGuard uses the existing local service. Missing models can be downloaded from the model selector.

### Run from source

Requirements:

- Windows 10 version 1809 or newer;
- x64 processor;
- .NET SDK 10;
- Ollama for generation;
- Inno Setup 6 only when building the installer.

```powershell
git clone https://github.com/Mixlazer/QueryGuard.git
cd QueryGuard
dotnet run --project .\QueryGuard.WinUI\QueryGuard.WinUI.csproj -p:Platform=x64
```

## Build and test

The complete build script runs the validator checks, publishes a self-contained x64 application, and invokes Inno Setup when it is available:

```powershell
.\build.ps1
```

Outputs:

- `dist\QueryGuard\QueryGuard.exe` — self-contained application;
- `installer-output\QueryGuard-Setup-0.3.2.exe` — installer.

Run only the lightweight validation checks:

```powershell
dotnet run --project .\QueryGuard.Checks\QueryGuard.Checks.csproj -c Release
```

To run the 210 live tasks, start Ollama with the local model installed. Append `--dialect duckdb` to run just one dialect. The runner prints generated SQL and checks the response format, validator findings and expected SQL terms. It never executes SQL. See [the audit](AUDIT.md) for execution tests and limitations.

```powershell
dotnet run --project .\QueryGuard.Checks -c Release -- --ollama qwen3.5:4b
```

## Project structure

```text
QueryGuard.WinUI/       WinUI 3 application, Ollama client, prompts, validator
QueryGuard.Checks/      Small executable regression check suite
installer.iss           Inno Setup definition
install-model.ps1       Ollama model bootstrap used by the installer
install-ollama.ps1      Verified Ollama installer bootstrap
build.ps1               Test, publish, and installer build
AUDIT.md                Current implementation audit
```

## Security and privacy

- Ollama requests are sent only to `127.0.0.1:11434`.
- QueryGuard never opens a database connection and never executes SQL.
- DDL and task text are explicitly marked as untrusted data in the model prompt to reduce prompt-injection risk.
- Ollama responses and generated SQL have explicit size limits; malformed status responses fail safely.
- Read-only mode is enabled by default and rejects known `SELECT`-form side effects and external data-access functions.
- The bundled installer never pipes a remote script into PowerShell; it verifies the downloaded Ollama installer's Authenticode signature.
- Generated SQL remains untrusted input even after validation; human review is required for high-impact use cases.

## Roadmap

- Optional read-only `EXPLAIN` validation against a user-provided test connection.
- Importing schemas directly from database metadata.
- Saved query history with local-only storage.
- Android companion after the Windows version is stable; Android will require a remote Ollama endpoint because Ollama does not provide an official Android runtime.

## License

QueryGuard is distributed under the [MIT License](LICENSE).

---

<a id="russian"></a>

## Русский

QueryGuard — локальное приложение для Windows, которое преобразует сформулированную обычным языком задачу в SQL при помощи Ollama, а затем независимо проверяет полученный запрос. Программа использует нативный интерфейс WinUI 3; при выборе локальной модели схема базы данных и пользовательская задача не покидают компьютер.

![Интерфейс QueryGuard](preview.png)

### Зачем нужен QueryGuard

Результату Text-to-SQL нельзя доверять лишь потому, что он выглядит правдоподобно. Синтаксически корректный запрос способен обращаться к несуществующим столбцам, смешивать особенности разных СУБД, порождать дубликаты строк или неожиданно изменять данные. Поэтому QueryGuard считает ответ модели непроверенным кандидатом и разрешает копирование только после прохождения независимой цепочки проверок.

QueryGuard не подключается к рабочей базе данных и никогда не исполняет созданный SQL.

### Возможности

- Нативный интерфейс WinUI 3 с Mica, Fluent-компонентами, поддержкой системной темы Windows, масштабирования DPI и ненавязчивыми анимациями.
- Переключение русского и английского языков внутри приложения; объяснение модели формируется на выбранном языке.
- Локальная генерация через HTTP API Ollama.
- Выбор модели с отдельной проверкой доступности и загрузкой только выбранной модели.
- Самостоятельный промпт-контракт для каждого поддерживаемого диалекта SQL.
- Структурированный JSON-ответ и детерминированные параметры генерации.
- Построение AST в синтаксисе выбранной СУБД.
- Проверка таблиц и столбцов в каждом SELECT с учётом псевдонимов, подзапросов, CTE и неоднозначных имён.
- Отмена генерации и загрузки модели. При смене модели и редактировании входных данных приложение убирает устаревший SQL.
- Безопасный режим, допускающий один `SELECT`/CTE и дополнительно блокирующий `SELECT INTO`, вложенные изменения, файловые, сетевые и внешние источники данных.
- Обнаружение смешанного синтаксиса: например, `TOP`, `LIMIT`, `ILIKE`, PostgreSQL-приведения типов и несовместимые функции дат.
- Одна автоматическая попытка исправления: найденные ошибки передаются модели, после чего исправленный запрос проверяется заново.
- Копирование остаётся недоступным, пока существуют блокирующие ошибки.
- Автономная Windows-сборка и установщик Inno Setup.

### Поддерживаемые диалекты SQL

| СУБД | Оформление идентификаторов | Ограничение строк | Учитываемые особенности |
|---|---|---|---|
| PostgreSQL | `"name"` | `LIMIT / OFFSET` | `ILIKE`, `DATE_TRUNC`, интервалы, приведения PostgreSQL |
| MySQL | `` `name` `` | `LIMIT / OFFSET` | `DATE_SUB`, `DATE_FORMAT`, `GROUP_CONCAT` |
| MariaDB | `` `name` `` | `LIMIT / OFFSET` | Функции MariaDB без предположений о возможностях только MySQL |
| Microsoft SQL Server | `[name]` | `TOP` либо `OFFSET … FETCH` | `GETDATE`, `DATEADD`, `DATEDIFF`, логический тип `BIT` |
| SQLite | `"name"` | `LIMIT / OFFSET` | `date`, `datetime`, `strftime`, динамическая типизация |
| Oracle | `"name"` | `FETCH FIRST` либо `OFFSET … FETCH` | `SYSDATE`, `TRUNC`, `ADD_MONTHS`, `LISTAGG` |
| DuckDB | `"name"` | `LIMIT / OFFSET` | `QUALIFY`, `FILTER`, `GROUP BY ALL`, аналитические функции |

### Поддерживаемые модели Ollama

| Тег модели | Примерный объём | Назначение |
|---|---:|---|
| `qwen3.5:4b` | 3,4 ГБ | Сбалансированный вариант по умолчанию |
| `gemma4:e2b` | 7,2 ГБ | Более крупная локальная модель |
| `nemotron-3-nano:4b` | 2,8 ГБ | Компактная модель с рассуждением |
| `qwen3.5:2b` | 2,7 ГБ | Новая компактная модель Qwen 3.5 для компьютеров с малым объёмом памяти |

Модели загружаются независимо. Установка одной модели не приводит к загрузке или замене остальных.

### Как проверяется запрос

```text
Задача на обычном языке + DDL-схема
                   │
                   ▼
Промпт-контракт выбранного диалекта
                   │
                   ▼
Структурированный JSON-ответ Ollama
                   │
                   ▼
AST-парсер выбранного диалекта
                   │
                   ├── ровно один оператор
                   ├── политика «только SELECT»
                   ├── сверка таблиц и столбцов с DDL
                   └── эвристики смешения диалектов
                   │
                   ▼
Одна попытка исправления при наличии ошибок
                   │
                   ▼
Проверенный SQL либо заблокированный результат
```

Эти меры снижают вероятность синтаксических ошибок и вымышленных элементов схемы, однако не способны доказать правильность бизнес-смысла запроса. Критически важный SQL следует проверить вручную и испытать на нерабочей базе под учётной записью только для чтения.

### Установка

#### Установщик

Скачайте [QueryGuard 0.3.2 для Windows x64](https://github.com/Mixlazer/QueryGuard/releases/download/v0.3.2/QueryGuard-Setup-0.3.2.exe) или соберите установщик самостоятельно. Запустите его. Установка проходит в три этапа.

1. устанавливает QueryGuard для текущего пользователя;
2. при отсутствии Ollama загружает официальный установщик для Windows, проверяет издателя Authenticode и лишь затем запускает его;
3. загружает `qwen3.5:4b`, если модель отсутствует и установка запущена без параметра `/SKIPMODEL=1`.

Если Ollama уже установлена, QueryGuard использует существующую локальную службу. Недостающую модель можно загрузить непосредственно из списка моделей.

#### Запуск из исходного кода

Требования:

- Windows 10 версии 1809 или новее;
- процессор x64;
- .NET SDK 10;
- Ollama для генерации;
- Inno Setup 6 только для сборки установщика.

```powershell
git clone https://github.com/Mixlazer/QueryGuard.git
cd QueryGuard
dotnet run --project .\QueryGuard.WinUI\QueryGuard.WinUI.csproj -p:Platform=x64
```

### Сборка и проверки

Основной сценарий запускает проверки валидатора, публикует автономное x64-приложение и вызывает Inno Setup, если он установлен:

```powershell
.\build.ps1
```

Результаты:

- `dist\QueryGuard\QueryGuard.exe` — автономное приложение;
- `installer-output\QueryGuard-Setup-0.3.2.exe` — установщик.

Запуск только лёгких регрессионных проверок:

```powershell
dotnet run --project .\QueryGuard.Checks\QueryGuard.Checks.csproj -c Release
```

Для проверки на 210 задачах запустите Ollama с установленной локальной моделью. Чтобы ограничиться одним диалектом, добавьте к команде, например, `--dialect duckdb`. Тест выводит SQL и проверяет формат ответа, выводы валидатора и наличие ожидаемых элементов запроса. SQL при этом не исполняется. Результаты отдельных испытаний на тестовых данных и ограничения описаны в [отчёте](AUDIT.md).

```powershell
dotnet run --project .\QueryGuard.Checks -c Release -- --ollama qwen3.5:4b
```

### Структура проекта

```text
QueryGuard.WinUI/       приложение WinUI 3, клиент Ollama, промпты и валидатор
QueryGuard.Checks/      компактный исполняемый набор регрессионных проверок
installer.iss           сценарий Inno Setup
install-model.ps1       подготовка модели Ollama при установке
install-ollama.ps1      загрузка и проверка установщика Ollama
build.ps1               проверки, публикация и сборка установщика
AUDIT.md                актуальный аудит реализации
```

### Безопасность и конфиденциальность

- Запросы к Ollama направляются только на `127.0.0.1:11434`.
- QueryGuard не открывает подключений к базам данных и не исполняет SQL.
- DDL и текст задачи явно помечаются в промпте как недоверенные данные, что снижает риск внедрения инструкций.
- Размер ответа Ollama и создаваемого SQL ограничен; повреждённый статус Ollama обрабатывается безопасно.
- Режим «только чтение» включён по умолчанию и блокирует известные побочные эффекты в форме `SELECT`, а также внешние источники данных.
- Установщик не передаёт сетевой скрипт напрямую в PowerShell: загруженный установщик Ollama проверяется по подписи Authenticode.
- Даже после валидации сгенерированный SQL остаётся недоверенным вводом; в сценариях с серьёзными последствиями необходима проверка специалистом.

### Дальнейшее развитие

- Необязательная проверка `EXPLAIN` через предоставленное пользователем тестовое подключение только для чтения.
- Импорт схемы непосредственно из метаданных базы данных.
- Локальная история сохранённых запросов.
- Android-компаньон после стабилизации Windows-версии; ему потребуется удалённая точка Ollama, поскольку официального Android-runtime у Ollama нет.

### Лицензия

QueryGuard распространяется по условиям [лицензии MIT](LICENSE).
