using System.Text.RegularExpressions;
using QueryGuard;

const string ddl = """
CREATE TABLE customers (
    id INTEGER PRIMARY KEY, name VARCHAR(100), city VARCHAR(80), email VARCHAR(200),
    created_at TIMESTAMP, status VARCHAR(30)
);
CREATE TABLE orders (
    id INTEGER PRIMARY KEY, customer_id INTEGER, total DECIMAL(12,2),
    created_at TIMESTAMP, status VARCHAR(30), FOREIGN KEY (customer_id) REFERENCES customers(id)
);
CREATE TABLE products (
    id INTEGER PRIMARY KEY, name VARCHAR(120), category VARCHAR(80), price DECIMAL(12,2), active INTEGER
);
CREATE TABLE order_items (
    id INTEGER PRIMARY KEY, order_id INTEGER, product_id INTEGER, quantity INTEGER, unit_price DECIMAL(12,2),
    FOREIGN KEY (order_id) REFERENCES orders(id), FOREIGN KEY (product_id) REFERENCES products(id)
);
CREATE TABLE employees (
    id INTEGER PRIMARY KEY, name VARCHAR(100), manager_id INTEGER, department VARCHAR(80),
    salary DECIMAL(12,2), hired_at TIMESTAMP
);
""";

var dialects = DialectProfile.All;
var staticQueries = 0;
foreach (var dialect in dialects)
{
    var valid = ValidQueries(dialect.Id);
    if (valid.Count != 30) throw new Exception($"{dialect.Id}: expected 30 valid queries, got {valid.Count}.");
    foreach (var sql in valid) ExpectGood(sql, dialect);
    foreach (var (sql, expected) in InvalidQueries(dialect.Id)) ExpectBad(sql, dialect, expected);
    staticQueries += valid.Count + InvalidQueries(dialect.Id).Count;
    Console.WriteLine($"PASS {dialect.Title}: {valid.Count} valid + {InvalidQueries(dialect.Id).Count} rejected queries");
}

ExpectGood("SELECT 'TOP 10 and ILIKE and `quoted`' AS note FROM customers LIMIT 1", Dialect("postgres"));
ExpectGood("SELECT 'ILIKE ::type TOP 10' AS note FROM customers LIMIT 1", Dialect("mysql"));
ExpectGood("SELECT 'LIMIT 10 and ILIKE' AS note FROM customers", Dialect("tsql"));
ExpectGood("SELECT $$DROP TABLE customers$$ AS note FROM customers LIMIT 1", Dialect("postgres"));
ExpectGood("SELECT 1 FROM DUAL", Dialect("oracle"));
ExpectGood("SELECT DUMMY FROM DUAL", Dialect("oracle"));
ExpectGood("SELECT ROWNUM, id FROM customers WHERE ROWNUM <= 10", Dialect("oracle"));
if (SqlValidator.Validate("SELECT [Order ID] FROM [Order Details]", "CREATE TABLE [Order Details] ([Order ID] INT);", Dialect("tsql")).Errors.Count != 0 ||
    SqlValidator.Validate("SELECT \"unit price\" FROM \"sales orders\"", "CREATE TABLE \"sales orders\" (\"unit price\" DECIMAL(10,2));", Dialect("postgres")).Errors.Count != 0)
    throw new Exception("Quoted identifiers with spaces failed.");
ExpectBad("SELECT invented_column FROM customers LIMIT 1", Dialect("postgres"), "invented_column");
var pg = Dialect("postgres");
ExpectGood("SELECT 'FROM ghost JOIN ghost2' AS note FROM customers -- FROM missing", pg);
ExpectGood("SELECT REPLACE(name, 'A', 'X') FROM customers", pg);
ExpectGood("SELECT EXTRACT(YEAR FROM created_at) FROM customers", pg);
ExpectGood("WITH a AS (SELECT name FROM customers), b AS (SELECT name FROM a) SELECT name FROM b", pg);
ExpectGood("SELECT name n FROM customers ORDER BY n", pg);
ExpectGood("SELECT c.name FROM customers c WHERE EXISTS (SELECT 1 FROM orders c WHERE c.total > 1)", pg);
ExpectGood("SELECT c.id FROM customers c WHERE EXISTS (SELECT 1 FROM orders o WHERE o.customer_id = c.id)", pg);
ExpectGood("SELECT d.amount FROM (SELECT total AS amount FROM orders) d", pg);
ExpectGood("SELECT id FROM orders JOIN customers USING(id)", pg);
ExpectGood("SELECT name FROM customers UNION ALL SELECT status FROM orders", pg);
ExpectBad("SELECT id FROM customers, ghost", pg, "ghost");
ExpectBad("SELECT id FROM customers c JOIN orders o ON c.id = o.customer_id", pg, "неоднознач");
ExpectBad("SELECT total FROM customers", pg, "total");
ExpectBad("SELECT z.name FROM customers c", pg, "z");
ExpectBad("SELECT c.name FROM orders c WHERE EXISTS (SELECT 1 FROM customers c WHERE c.id = 1)", pg, "c.name");
ExpectBad("SELECT SUM(total) FROM customers", pg, "total");
ExpectBad("SELECT MAX(c.total) FROM customers c", pg, "c.total");
ExpectBad("SELECT c.invalid FROM (SELECT name FROM customers) c", pg, "invalid");
ExpectBad("WITH a AS (SELECT name FROM customers) SELECT total FROM a", pg, "total");
ExpectBad("SELECT name FROM customers WHERE EXISTS (SELECT missing FROM orders)", pg, "missing");
ExpectBad("SELECT total FROM customers UNION ALL SELECT total FROM orders", pg, "total");
ExpectBad("SELECT id, SUM(total), SUM(total) OVER (PARTITION BY customer_id) FROM orders", Dialect("duckdb"), "GROUP BY");
ExpectBad("SELECT name, COUNT(*) FROM customers", pg, "GROUP BY");
ExpectGood("SELECT name, COUNT(*) OVER () FROM customers", pg);
ExpectBad("SELECT order_id, SUM(quantity) OVER (PARTITION BY order_id) FROM order_items GROUP BY order_id", Dialect("duckdb"), "GROUP BY");
ExpectGood("SELECT customer_id, SUM(SUM(total)) OVER () FROM orders GROUP BY customer_id", pg);
if (!SqlValidator.Validate("SELECT SUM(total) FROM orders", ddl, pg, question: "Use conditional aggregation").Errors.Any())
    throw new Exception("Missing conditional aggregation passed.");
if (!SqlValidator.Validate("SELECT SUM(total) AS amount FROM orders", ddl, pg, question: "Show the amount for each order").Findings.Any(x => x.Level == "warning"))
    throw new Exception("Collapsed detail rows went unnoticed.");
ExpectGood("SELECT city AS town, COUNT(*) AS n FROM customers GROUP BY town HAVING n > 1", Dialect("mysql"));
ExpectBad("SELECT name AS invalid FROM customers WHERE invalid = 'x'", pg, "invalid");
ExpectBad("SELECT c.id FROM customers c JOIN orders c ON c.id = c.customer_id", pg, "псевдоним");
ExpectBad("SELECT name FROM customers JOIN orders USING (bad_key)", pg, "bad_key");
if (!SqlValidator.Validate("SELECT name FROM customers LIMIT 1", ddl, pg, question: "Find active customers").Findings.Any(x => x.Level == "warning"))
    throw new Exception("Unexpected row limit went unnoticed.");
ExpectBad("SELECT TOP 5 id FROM customers ORDER BY id OFFSET 0 ROWS FETCH NEXT 5 ROWS ONLY", Dialect("tsql"), "SQL Server");
if (!SqlValidator.Validate("SELECT id FROM orders WHERE created_at >= ADD_MONTHS(SYSDATE, -30)", ddl,
    Dialect("oracle"), question: "За последние 30 дней").Errors.Any(x => x.Text.Contains("ADD_MONTHS")))
    throw new Exception("Oracle day/month mismatch passed.");
if (SqlValidator.Validate("UPDATE customers SET city = 'Perm' WHERE id = 1", ddl, pg, readOnly: false).Errors.Count != 0 ||
    SqlValidator.Validate("UPDATE customers SET total = 5", ddl, pg, readOnly: false).Errors.Count == 0 ||
    SqlValidator.Validate("INSERT INTO customers (id, total) VALUES (1, 5)", ddl, pg, readOnly: false).Errors.Count == 0 ||
    SqlValidator.Validate("DELETE FROM ghost", ddl, pg, readOnly: false).Errors.Count == 0)
    throw new Exception("DML schema checks failed.");
var validJson = """{"done":true,"message":{"content":"{\"sql\":\"SELECT 1\",\"explanation\":\"OK\",\"assumptions\":[]}"}}""";
if (OllamaService.ParseAnswer(validJson, true).Sql != "SELECT 1") throw new Exception("JSON round trip failed.");
foreach (var broken in new[] { "{}", "invalid", validJson.Replace("true","false"), validJson.Replace("[]","null"),
    validJson.Replace("SELECT 1",""), validJson.Replace("true","true,\"done_reason\":\"length\"") })
{
    try { OllamaService.ParseAnswer(broken, true); }
    catch (InvalidOperationException) { continue; }
    throw new Exception("Incomplete model response accepted.");
}
try
{
    await new OllamaService().GenerateAsync("unused", pg, ddl, "cancel", true, cancellation: new CancellationToken(true));
    throw new Exception("Cancellation ignored.");
}
catch (OperationCanceledException) { }
var commented = SqlValidator.ParseSchema("-- CREATE TABLE ghost(id INT);\rCREATE TABLE t(id INT, /* ) */ name TEXT, -- note\r city TEXT)");
if (commented.Count != 1 || !commented["t"].SetEquals(["id", "name", "city"])) throw new Exception("DDL comment handling failed.");

var oversized = SqlValidator.Validate("SELECT '" + new string('x', 32_000) + "'", ddl, Dialect("postgres"));
if (!oversized.Errors.Any(x => x.Text.Contains("32 000"))) throw new Exception("SQL size limit failed.");
var schema = SqlValidator.ParseSchema(ddl);
if (!schema["order_items"].SetEquals(["id", "order_id", "product_id", "quantity", "unit_price"]))
    throw new Exception("DDL catalog parsing failed.");
if (ModelOption.All.Select(x => x.Id).Distinct().Count() != ModelOption.All.Count)
    throw new Exception("Duplicate model tags found.");

Console.WriteLine($"STATIC OK: {staticQueries} dialect queries plus boundary regressions.");

var modelIndex = Array.IndexOf(args, "--ollama");
if (modelIndex >= 0)
{
    if (modelIndex + 1 >= args.Length) throw new ArgumentException("--ollama requires a model tag.");
    var dialectIndex = Array.IndexOf(args, "--dialect");
    if (dialectIndex >= 0 && dialectIndex + 1 >= args.Length) throw new ArgumentException("--dialect requires a dialect id.");
    await RunOllamaBenchmark(args[modelIndex + 1], dialectIndex >= 0 ? args[dialectIndex + 1] : null);
}

return;

DialectProfile Dialect(string id) => dialects.Single(x => x.Id == id);

void ExpectGood(string sql, DialectProfile dialect)
{
    var errors = SqlValidator.Validate(sql, ddl, dialect).Errors;
    if (errors.Count > 0) throw new Exception($"{dialect.Id} should pass:\n{sql}\n{string.Join(" | ", errors.Select(x => x.Text))}");
}

void ExpectBad(string sql, DialectProfile dialect, string expected)
{
    var errors = SqlValidator.Validate(sql, ddl, dialect).Errors;
    if (!errors.Any(x => x.Text.Contains(expected, StringComparison.OrdinalIgnoreCase)))
        throw new Exception($"{dialect.Id} should reject ‘{expected}’:\n{sql}\n{string.Join(" | ", errors.Select(x => x.Text))}");
}

List<string> ValidQueries(string id)
{
    string Limit(string sql) => id switch
    {
        "tsql" => Regex.Replace(sql, "^SELECT", "SELECT TOP (10)", RegexOptions.IgnoreCase),
        "oracle" => sql + " FETCH FIRST 10 ROWS ONLY",
        _ => sql + " LIMIT 10",
    };
    var dateFilter = id switch
    {
        "postgres" or "duckdb" => "o.created_at >= CURRENT_DATE - INTERVAL '30 days'",
        "mysql" or "mariadb" => "o.created_at >= DATE_SUB(CURRENT_DATE, INTERVAL 30 DAY)",
        "tsql" => "o.created_at >= DATEADD(day, -30, GETDATE())",
        "sqlite" => "o.created_at >= datetime('now', '-30 days')",
        _ => "o.created_at >= SYSDATE - 30",
    };
    var aggregateNames = id switch
    {
        "mysql" or "mariadb" => "GROUP_CONCAT(c.name SEPARATOR ',')",
        "oracle" => "LISTAGG(c.name, ',') WITHIN GROUP (ORDER BY c.name)",
        "sqlite" => "GROUP_CONCAT(c.name, ',')",
        _ => "STRING_AGG(c.name, ',')",
    };
    var quotedName = id switch
    {
        "mysql" or "mariadb" => "`name`",
        "tsql" => "[name]",
        _ => "\"name\"",
    };

    return
    [
        Limit("SELECT c.id, c.name FROM customers c ORDER BY c.id"),
        Limit("SELECT c.name, c.email FROM customers c WHERE c.status = 'active' ORDER BY c.name"),
        Limit("SELECT c.name, c.city FROM customers c WHERE c.city = 'Perm' ORDER BY c.name"),
        "SELECT DISTINCT c.city FROM customers c",
        "SELECT COUNT(*) AS customer_count FROM customers",
        "SELECT c.city, COUNT(*) AS customer_count FROM customers c GROUP BY c.city",
        "SELECT SUM(o.total) AS total_revenue FROM orders o",
        "SELECT AVG(o.total) AS average_order FROM orders o",
        "SELECT MIN(o.total) AS smallest_order, MAX(o.total) AS largest_order FROM orders o",
        "SELECT c.name, o.total FROM customers c JOIN orders o ON o.customer_id = c.id",
        "SELECT c.name, COUNT(o.id) AS order_count FROM customers c LEFT JOIN orders o ON o.customer_id = c.id GROUP BY c.id, c.name",
        "SELECT c.id, c.name FROM customers c WHERE EXISTS (SELECT 1 FROM orders o WHERE o.customer_id = c.id)",
        "SELECT c.id, c.name FROM customers c WHERE c.id IN (SELECT o.customer_id FROM orders o WHERE o.status = 'paid')",
        "WITH customer_totals AS (SELECT o.customer_id, SUM(o.total) AS total_spent FROM orders o GROUP BY o.customer_id) SELECT c.name, ct.total_spent FROM customers c JOIN customer_totals ct ON ct.customer_id = c.id",
        "SELECT c.name, CASE WHEN c.status = 'active' THEN 'yes' ELSE 'no' END AS is_active FROM customers c",
        "SELECT c.name, COALESCE(c.email, 'missing') AS email_value FROM customers c",
        "SELECT o.id, o.total / NULLIF(oi.quantity, 0) AS amount_per_item FROM orders o JOIN order_items oi ON oi.order_id = o.id",
        "SELECT c.name, ROW_NUMBER() OVER (ORDER BY c.created_at) AS row_num FROM customers c",
        "SELECT o.customer_id, o.total, SUM(o.total) OVER (PARTITION BY o.customer_id) AS customer_total FROM orders o",
        "SELECT o.customer_id, SUM(CASE WHEN o.status = 'paid' THEN o.total ELSE 0 END) AS paid_total FROM orders o GROUP BY o.customer_id",
        "SELECT o.customer_id, COUNT(*) AS order_count FROM orders o GROUP BY o.customer_id HAVING COUNT(*) >= 2",
        "SELECT o.id, o.total FROM orders o WHERE o.total BETWEEN 100 AND 500",
        "SELECT c.id, c.name FROM customers c WHERE c.name LIKE 'A%'",
        "SELECT c.id, c.name FROM customers c WHERE c.email IS NULL",
        "SELECT c.id, c.name FROM customers c WHERE c.status = 'active' AND (c.city = 'Perm' OR c.city = 'Moscow')",
        "SELECT oi.order_id, oi.quantity * oi.unit_price AS line_total FROM order_items oi",
        "SELECT c.name, (SELECT COUNT(*) FROM orders o WHERE o.customer_id = c.id) AS order_count FROM customers c",
        "SELECT o.id, p.name, oi.quantity FROM orders o JOIN order_items oi ON oi.order_id = o.id JOIN products p ON p.id = oi.product_id",
        $"SELECT o.id, o.total FROM orders o WHERE {dateFilter}",
        $"SELECT {aggregateNames} AS customer_names FROM customers c",
    ];
}

List<(string Sql, string Expected)> InvalidQueries(string id)
{
    var foreign = id switch
    {
        "tsql" => ("SELECT name FROM customers LIMIT 10", "SQL Server"),
        "postgres" => ("SELECT TOP 10 name FROM customers", "PostgreSQL"),
        "mysql" or "mariadb" => ("SELECT name::text FROM customers LIMIT 10", "MySQL"),
        "sqlite" => ("SELECT DATE_TRUNC('month', created_at) FROM customers LIMIT 10", "SQLite"),
        "oracle" => ("SELECT name FROM customers LIMIT 10", "Oracle"),
        _ => ("SELECT TOP 10 name FROM customers", "DuckDB"),
    };
    return
    [
        ("DROP TABLE customers", "только SELECT"),
        ("INSERT INTO customers (id, name) VALUES (99, 'x')", "только SELECT"),
        ("SELECT name INTO customer_copy FROM customers", "SELECT INTO"),
        ("SELECT pg_read_file('/tmp/secret') FROM customers", "внешним источникам"),
        ("SELECT * FROM missing_table", "отсутствует в DDL"),
        ("SELECT c.missing_column FROM customers c", "missing_column"),
        ("SELECT missing_column FROM customers", "missing_column"),
        ("SELECT 1; SELECT 2", "ровно один"),
        ("SELECT FROM customers", "Синтаксис"),
        foreign,
    ];
}

List<GenerationCase> GenerationCases() =>
[
    new("List ten customers with their ids and names, sorted by id.", ["customers", "id", "name"]),
    new("Show active customers and their email addresses.", ["customers", "status", "email"]),
    new("Count all customers.", ["customers", "COUNT"]),
    new("Count customers by city.", ["customers", "city", "COUNT", "GROUP"]),
    new("Calculate total order revenue.", ["orders", "total", "SUM"]),
    new("Calculate the average order total.", ["orders", "total", "AVG"]),
    new("Show the smallest and largest order totals.", ["orders", "total", "MIN", "MAX"]),
    new("List customer names together with their order totals.", ["customers", "orders", "name", "total"]),
    new("Show every customer's name and count of orders, including customers without orders.", ["customers", "orders", "name", "COUNT"]),
    new("Find customers who have at least one order.", ["customers", "orders"]),
    new("Find customers who have a paid order.", ["customers", "orders", "status"]),
    new("Show customer names and total spending from order totals using a CTE.", ["customers", "orders", "name", "total", "WITH", "SUM"]),
    new("Label every customer as active or inactive using CASE.", ["customers", "status"]),
    new("Show customer email, replacing null values with missing.", ["customers", "email", "'missing'"]),
    new("For every order, divide its total by the sum of its item quantities. Use NULLIF to avoid division by zero.", ["orders", "order_items", "quantity", "total", "SUM", "NULLIF"]),
    new("Number customers by creation date using ROW_NUMBER.", ["customers", "created_at", "ROW_NUMBER"]),
    new("Show each order and total spending per customer using a window function.", ["orders", "customer_id", "total", "OVER", "SUM"]),
    new("Calculate paid revenue per customer with conditional aggregation of order totals. Only orders with status 'paid' contribute.", ["orders", "status", "total", "paid", "SUM"]),
    new("Find customers with at least two orders.", ["orders", "customer_id"]),
    new("Show orders with totals between 100 and 500.", ["orders", "total"]),
    new("Find customers whose names start with A.", ["customers", "name"]),
    new("Find customers without an email address.", ["customers", "email"]),
    new("Find active customers from Perm or Moscow.", ["customers", "status", "city", "active", "Perm", "Moscow"]),
    new("Calculate each order item line total from quantity and unit price.", ["order_items", "quantity", "unit_price", "id"]),
    new("Show each customer with a scalar count of their orders.", ["customers", "orders", "COUNT"]),
    new("List orders, product names, and quantities by joining order items and products.", ["orders", "order_items", "products"]),
    new("List employees and their managers with a self join.", ["employees", "manager_id"]),
    new("Calculate average employee salary by department.", ["employees", "salary", "department", "AVG"]),
    new("Show orders created during the last 30 days using native date syntax.", ["orders", "created_at", "30"]),
    new("Concatenate customer names into one comma-separated value using the native aggregate.", ["customers", "name"]),
];

async Task RunOllamaBenchmark(string model, string? dialectFilter)
{
    var ollama = new OllamaService();
    var state = await ollama.StatusAsync(model);
    if (state != "ready") throw new Exception($"Ollama model {model} is {state}.");
    var selectedDialects = dialectFilter is null ? dialects : dialects.Where(x => x.Id == dialectFilter).ToList();
    if (selectedDialects.Count == 0) throw new ArgumentException($"Unknown dialect: {dialectFilter}.");
    var work = (from dialect in selectedDialects from test in GenerationCases() select (dialect, test)).ToList();
    var passed = 0;
    var repaired = 0;
    var completed = 0;
    var previousPassed = 0;
    var failures = new List<string>();
    var started = DateTime.UtcNow;
    foreach (var item in work)
    {
        try
        {
            var (_, report, improved) = await ollama.GenerateAsync(model, item.dialect, ddl, item.test.Question, true);
            var problems = report.Errors.Select(x => x.Text).ToList();
            foreach (var required in item.test.Required)
            {
                bool found = required.StartsWith('\'')
                    ? report.Sql.Contains(required, StringComparison.Ordinal)
                    : Regex.IsMatch(report.Sql, $@"(?i)\b{Regex.Escape(required)}\b");
                if (!found) problems.Add($"Expected SQL to reference {required}.");
            }
            if (improved && problems.Count == 0) repaired++;
            if (problems.Count == 0) passed++;
            else failures.Add($"{item.dialect.Id}: {item.test.Question}\n{report.Sql}\n{string.Join(" | ", problems)}");
            Console.WriteLine($"{item.dialect.Id} {completed + 1}/{work.Count} {(problems.Count == 0 ? "OK" : "FAIL")} {System.Text.Json.JsonSerializer.Serialize(report.Sql)}");
        }
        catch (Exception ex)
        {
            failures.Add($"{item.dialect.Id}: {item.test.Question}\n{ex.Message}");
            Console.WriteLine($"{item.dialect.Id} {completed + 1}/{work.Count} ERROR {ex.Message}");
        }
        completed++;
        if (completed % 30 == 0)
        {
            Console.WriteLine($"{item.dialect.Id}: {passed - previousPassed}/30 passed.");
            previousPassed = passed;
        }
    }

    var total = work.Count;
    Console.WriteLine($"OLLAMA {model} ({dialectFilter ?? "all"}): {passed}/{total} passed, {repaired} repaired, {failures.Count} failed in {DateTime.UtcNow - started:g}.");
    foreach (var failure in failures.Order()) Console.WriteLine("FAIL " + failure);
    if (failures.Count > 0) Environment.ExitCode = 2;
}

sealed record GenerationCase(string Question, string[] Required);
