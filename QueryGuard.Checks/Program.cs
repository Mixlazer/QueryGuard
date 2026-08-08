using QueryGuard;

const string ddl = """
CREATE TABLE customers (id INTEGER PRIMARY KEY, name VARCHAR(100), city VARCHAR(80));
CREATE TABLE orders (id INTEGER PRIMARY KEY, customer_id INTEGER, total DECIMAL(12,2), created_at TIMESTAMP);
""";

static DialectProfile Dialect(string id) => DialectProfile.All.Single(x => x.Id == id);
static void Good(string sql, string dialect, string ddl)
{
    var errors = SqlValidator.Validate(sql, ddl, Dialect(dialect)).Errors;
    if (errors.Count > 0) throw new Exception($"{dialect}: {string.Join(" | ", errors.Select(x => x.Text))}");
}
static void Bad(string sql, string dialect, string ddl, string expected)
{
    var errors = SqlValidator.Validate(sql, ddl, Dialect(dialect)).Errors;
    if (!errors.Any(x => x.Text.Contains(expected, StringComparison.OrdinalIgnoreCase)))
        throw new Exception($"{dialect}: ожидалась ошибка «{expected}», получено: {string.Join(" | ", errors.Select(x => x.Text))}");
}
static void BadEnglish(string sql, string dialect, string ddl, string expected)
{
    var errors = SqlValidator.Validate(sql, ddl, Dialect(dialect), english: true).Errors;
    if (!errors.Any(x => x.Text.Contains(expected, StringComparison.OrdinalIgnoreCase)))
        throw new Exception($"{dialect}: expected error ‘{expected}’, got: {string.Join(" | ", errors.Select(x => x.Text))}");
}

Good("SELECT c.name FROM customers c ORDER BY c.name LIMIT 10", "postgres", ddl);
Good("SELECT `name` FROM customers LIMIT 10", "mysql", ddl);
Good("SELECT name FROM customers LIMIT 10", "mariadb", ddl);
Good("SELECT TOP 10 name FROM customers ORDER BY name", "tsql", ddl);
Good("SELECT name FROM customers LIMIT 10", "sqlite", ddl);
Good("SELECT name FROM customers FETCH FIRST 10 ROWS ONLY", "oracle", ddl);
Good("SELECT city, COUNT(*) FROM customers GROUP BY city ORDER BY COUNT(*) DESC LIMIT 10", "duckdb", ddl);
Bad("SELECT TOP 10 name FROM customers", "postgres", ddl, "не из PostgreSQL");
Bad("SELECT name FROM customers LIMIT 10", "tsql", ddl, "SQL Server");
Bad("DROP TABLE customers", "postgres", ddl, "только SELECT");
Bad("SELECT * FROM missing", "duckdb", ddl, "отсутствует в DDL");
Bad("SELECT c.unknown FROM customers c LIMIT 1", "postgres", ddl, "отсутствует в таблице");
Bad("SELECT 1; SELECT 2", "sqlite", ddl, "ровно один");
Bad("SELECT name INTO stolen FROM customers", "postgres", ddl, "SELECT INTO");
Bad("SELECT pg_read_file('/etc/passwd') FROM customers LIMIT 1", "postgres", ddl, "файлам");
Bad("SELECT * FROM read_csv('secret.csv')", "duckdb", ddl, "внешним источникам");
BadEnglish("SELECT name INTO stolen FROM customers", "postgres", ddl, "blocks SELECT INTO");
Good("SELECT 'DROP TABLE customers' AS note FROM customers LIMIT 1", "postgres", ddl);
Good("SELECT $$DROP TABLE customers$$ AS note FROM customers LIMIT 1", "postgres", ddl);
var oversized = SqlValidator.Validate("SELECT '" + new string('x', 32_000) + "'", ddl, Dialect("postgres"));
if (!oversized.Errors.Any(x => x.Text.Contains("32 000"))) throw new Exception("Ограничение размера SQL не сработало.");

var schema = SqlValidator.ParseSchema(ddl);
if (!schema["orders"].SetEquals(["id", "customer_id", "total", "created_at"]))
    throw new Exception("DDL-каталог разобран неверно.");
if (ModelOption.All.Select(x => x.Id).Distinct().Count() != ModelOption.All.Count)
    throw new Exception("В списке моделей есть дубликаты.");
if (!DialectProfile.All.Any(x => x.Id == "duckdb")) throw new Exception("DuckDB отсутствует.");

Console.WriteLine("OK: 7 dialects, localization, read-only policy, DDL, limits, and models verified.");
