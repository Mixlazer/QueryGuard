using System.Globalization;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics;

namespace QueryGuard;

public sealed partial class MainWindow : Window
{
    private readonly OllamaService _ollama = new();
    private string _modelState = "checking";
    private bool _initialized;
    private ModelResult? _lastAnswer;
    private bool _lastRepaired;
    private bool _closed;
    private int _statusVersion;
    private CancellationTokenSource? _operation;

    public MainWindow()
    {
        InitializeComponent();
        Title = "QueryGuard";
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        TrySetMica();
        ConfigureWindow();

        LanguageBox.ItemsSource = new[] { "Русский", "English" };
        LanguageBox.SelectedIndex = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru" ? 0 : 1;
        DialectBox.ItemsSource = DialectProfile.All;
        DialectBox.DisplayMemberPath = nameof(DialectProfile.Title);
        DialectBox.SelectedIndex = 0;
        ModelBox.ItemsSource = ModelOption.All;
        ModelBox.DisplayMemberPath = nameof(ModelOption.Title);
        ModelBox.SelectedIndex = 0;
        DdlBox.Text = "CREATE TABLE customers (\n    id INTEGER PRIMARY KEY,\n    name VARCHAR(100),\n" +
            "    city VARCHAR(80),\n    created_at TIMESTAMP\n);\n\nCREATE TABLE orders (\n" +
            "    id INTEGER PRIMARY KEY,\n    customer_id INTEGER,\n    total DECIMAL(12, 2),\n" +
            "    created_at TIMESTAMP,\n    FOREIGN KEY (customer_id) REFERENCES customers(id)\n);";
        _initialized = true;
        ApplyLanguage();
        Activated += async (_, args) =>
        {
            if (args.WindowActivationState != WindowActivationState.Deactivated && _operation == null && _modelState != "ready")
                await RefreshModelStatus();
        };
        Closed += (_, _) => { _closed = true; _operation?.Cancel(); };
    }

    private bool English => LanguageBox.SelectedIndex == 1;
    private ModelOption SelectedModel => (ModelOption)ModelBox.SelectedItem;
    private DialectProfile SelectedDialect => (DialectProfile)DialectBox.SelectedItem;
    private string T(string russian, string english) => English ? english : russian;

    private void ConfigureWindow()
    {
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        var id = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(hwnd);
        var appWindow = AppWindow.GetFromWindowId(id);
        var area = DisplayArea.GetFromWindowId(id, DisplayAreaFallback.Primary).WorkArea;
        appWindow.Resize(new SizeInt32(Math.Min(1360, area.Width), Math.Min(900, area.Height)));
        var icon = Path.Combine(AppContext.BaseDirectory, "icon.ico");
        if (File.Exists(icon)) appWindow.SetIcon(icon);
    }

    private void TrySetMica()
    {
        try { SystemBackdrop = new MicaBackdrop(); }
        catch { /* Windows 10 fallback uses the theme background. */ }
    }

    private void ApplyLanguage()
    {
        HeroTitle.Text = T("Текст → SQL", "Text → SQL");
        HeroSubtitle.Text = T("Локальные модели, строгий диалект и проверка по вашей DDL-схеме", "Local models, strict dialect rules, and validation against your DDL schema");
        LocalDataText.Text = T("Данные остаются на компьютере", "Your data stays on this computer");
        ContextTitle.Text = T("Контекст запроса", "Query context");
        ContextHint.Text = T("Оставьте в DDL только связанные таблицы — это повышает точность.", "Keep only relevant tables in the DDL to improve accuracy.");
        DialectBox.Header = T("Диалект SQL", "SQL dialect");
        ModelBox.Header = T("Модель Ollama", "Ollama model");
        ReadOnlyToggle.Header = T("Безопасность", "Safety");
        ReadOnlyToggle.OnContent = T("Только SELECT", "SELECT only");
        ReadOnlyToggle.OffContent = T("Разрешить изменение данных", "Allow data changes");
        DdlTitle.Text = T("Схема базы данных (DDL)", "Database schema (DDL)");
        QuestionTitle.Text = T("Что нужно получить?", "What should the query return?");
        QuestionBox.PlaceholderText = T("Например: 10 клиентов с наибольшей суммой заказов за последний месяц", "Example: the 10 customers with the highest order total last month");
        ResultTitle.Text = T("Результат", "Result");
        ResultHint.Text = T("Проверяем SQL без выполнения. Сверьте результат с задачей.", "SQL is checked without execution. Review it against your task.");
        SqlTitle.Text = T("SQL-запрос", "SQL query");
        CancelButton.Content = T("Отмена", "Cancel");
        SqlBox.PlaceholderText = T("Здесь появится SQL после генерации и проверки", "Generated and validated SQL will appear here");
        CopyButton.Content = T("Копировать SQL", "Copy SQL");
        QualityTitle.Text = T("Контроль качества", "Quality checks");
        ExplanationTitle.Text = T("Как построен запрос", "How the query was built");
        GenerateButtonText.Text = T("Создать и проверить SQL", "Generate and validate SQL");
        if (_lastAnswer == null)
        {
            ScoreText.Text = T("Ожидание", "Waiting");
            FindingsText.Text = T("Ошибки и предупреждения появятся здесь.", "Errors and warnings will appear here.");
            ExplanationText.Text = T("Краткое объяснение модели появится здесь.", "A short model explanation will appear here.");
        }
        else
        {
            var report = SqlValidator.Validate(_lastAnswer.Sql, DdlBox.Text.Trim(), SelectedDialect, ReadOnlyToggle.IsOn, English, QuestionBox.Text.Trim());
            ShowResult(_lastAnswer, report, _lastRepaired, English);
        }
        if (_modelState != "checking" && ModelBox.SelectedItem is ModelOption model) ShowModelState(model, _modelState);
    }

    private async Task RefreshModelStatus()
    {
        if (ModelBox.SelectedItem is not ModelOption model) return;
        var version = ++_statusVersion;
        var state = await _ollama.StatusAsync(model.Id);
        if (_closed || version != _statusVersion || ModelBox.SelectedItem is not ModelOption selected || selected.Id != model.Id) return;
        _modelState = state;
        ShowModelState(model, state);
    }

    private void ShowModelState(ModelOption model, string state)
    {
        if (state == "ready")
        {
            ModelInfoBar.IsOpen = false;
            return;
        }

        if (state == "missing")
        {
            var size = model.SizeGb.ToString("0.0", English ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo("ru-RU"));
            ModelInfoBar.Title = English ? $"Model {model.Id} is not installed" : $"Модель {model.Id} не загружена";
            ModelInfoBar.Message = English ? $"The download is approximately {size} GB and does not affect other models." : $"Потребуется скачать около {size} ГБ. Остальные модели это не затронет.";
            ModelInfoBar.Severity = InfoBarSeverity.Warning;
            ModelActionButton.Content = T("Загрузить модель", "Download model");
        }
        else
        {
            ModelInfoBar.Title = T("Нет подключения к Ollama", "Cannot connect to Ollama");
            ModelInfoBar.Message = T("Запустите Ollama из меню Пуск, затем повторите проверку.", "Start Ollama from the Start menu, then check again.");
            ModelInfoBar.Severity = InfoBarSeverity.Error;
            ModelActionButton.Content = T("Проверить снова", "Check again");
        }
        ModelInfoBar.IsOpen = true;
    }

    private void LanguageBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initialized) ApplyLanguage();
    }

    private async void ModelBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initialized)
        {
            InvalidateResult();
            ModelInfoBar.IsOpen = false;
            _modelState = "checking";
            await RefreshModelStatus();
        }
    }

    private void DialectBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_initialized) return;
        InvalidateResult();
        FindingsText.Text = English
            ? $"{SelectedDialect.Title} syntax selected. Generate again to validate with this dialect."
            : $"Выбран синтаксис {SelectedDialect.Title}. Создайте запрос заново для проверки этого диалекта.";
    }

    private void TextInput_Changed(object sender, TextChangedEventArgs e)
    {
        if (_initialized) InvalidateResult();
    }

    private void ReadOnlyToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_initialized) InvalidateResult();
    }

    private void InvalidateResult()
    {
        if (_lastAnswer == null) return;
        ClearResult();
        ScoreText.Text = T("Устарел", "Outdated");
        FindingsText.Text = T("Контекст или режим изменён. Создайте запрос заново перед копированием.", "The context or safety mode changed. Generate again before copying.");
    }

    private void ClearResult()
    {
        _lastAnswer = null;
        CopyButton.IsEnabled = false;
        SqlBox.Text = "";
        ExplanationText.Text = "";
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => _operation?.Cancel();

    private async void ModelAction_Click(object sender, RoutedEventArgs e)
    {
        if (_operation != null) return;
        if (_modelState != "missing") { await RefreshModelStatus(); return; }
        var model = SelectedModel;
        using var operation = new CancellationTokenSource();
        _operation = operation;
        SetBusy(true, T("Загрузка…", "Downloading…"));
        try
        {
            await _ollama.PullAsync(model.Id, English, operation.Token);
            if (!_closed) await RefreshModelStatus();
        }
        catch (OperationCanceledException) when (operation.IsCancellationRequested)
        {
            if (!_closed) await RefreshModelStatus();
        }
        catch (Exception ex)
        {
            if (!_closed) ShowError(T("Не удалось загрузить модель", "Model download failed"), ex.Message);
        }
        finally
        {
            _operation = null;
            if (!_closed) SetBusy(false);
        }
    }

    private async void Generate_Click(object sender, RoutedEventArgs e)
    {
        if (_operation != null) return;
        var ddl = DdlBox.Text.Trim();
        var question = QuestionBox.Text.Trim();
        var model = SelectedModel;
        var dialect = SelectedDialect;
        var readOnly = ReadOnlyToggle.IsOn;
        var english = English;
        if (string.IsNullOrWhiteSpace(ddl) || string.IsNullOrWhiteSpace(question))
        {
            await Dialog(T("Нужны данные", "Input required"), T("Заполните DDL-схему и задачу.", "Provide a DDL schema and a task."));
            return;
        }
        if (ddl.Length > 60_000 || question.Length > 4_000)
        {
            await Dialog(T("Слишком большой контекст", "Context is too large"), T("Оставьте только связанные таблицы: DDL до 60 000, задача до 4 000 символов.", "Keep only relevant tables: DDL up to 60,000 characters and task up to 4,000."));
            return;
        }

        using var operation = new CancellationTokenSource();
        _operation = operation;
        ClearResult();
        ScoreText.Text = T("Ожидание", "Waiting");
        FindingsText.Text = T("Проверяю доступность модели…", "Checking model availability…");
        SetBusy(true, T("Проверка…", "Checking…"));
        try
        {
            _modelState = await _ollama.StatusAsync(model.Id, operation.Token);
            operation.Token.ThrowIfCancellationRequested();
            ShowModelState(model, _modelState);
            if (_modelState != "ready")
            {
                FindingsText.Text = ModelInfoBar.Message;
                return;
            }

            GenerateButtonText.Text = T("Генерация…", "Generating…");
            ScoreText.Text = T("Проверка…", "Validating…");
            FindingsText.Text = T("Первый запуск модели может занять несколько минут.", "The first model load may take a few minutes.");
            var (answer, report, repaired) = await _ollama.GenerateAsync(model.Id, dialect, ddl, question, english, readOnly, operation.Token);
            operation.Token.ThrowIfCancellationRequested();
            ShowResult(answer, report, repaired, english);
        }
        catch (OperationCanceledException)
        {
            if (_closed) return;
            ScoreText.Text = operation.IsCancellationRequested ? T("Отменено", "Cancelled") : T("Тайм-аут", "Timed out");
            FindingsText.Text = operation.IsCancellationRequested
                ? T("Генерация отменена.", "Generation cancelled.")
                : T("Ollama не ответила за 5 минут. Повторите запрос или выберите другую модель.", "Ollama did not respond in 5 minutes. Retry or select another model.");
        }
        catch (Exception ex)
        {
            if (!_closed) ShowError(T("Генерация не завершена", "Generation failed"), ex.Message);
        }
        finally
        {
            _operation = null;
            if (!_closed) SetBusy(false);
        }
    }

    private void ShowResult(ModelResult answer, ValidationReport report, bool repaired, bool english)
    {
        _lastAnswer = answer;
        _lastRepaired = repaired;
        var allowed = report.Errors.Count == 0;
        SqlBox.Text = allowed ? report.Sql : "";
        ScoreText.Text = !allowed ? T("Отклонён", "Blocked") : report.Findings.Count == 0
            ? T("Проверен", "Checked") : T("Есть замечания", "Review");
        var lines = new List<string>();
        if (repaired) lines.Add(english ? "↻ The validator feedback improved the first result." : "↻ Первый вариант улучшен по замечаниям валидатора.");
        if (report.Findings.Count == 0) lines.Add(english ? "✓ Syntax, dialect, and identifiers passed all checks." : "✓ Синтаксис, диалект и идентификаторы прошли проверки.");
        lines.AddRange(report.Findings.Select(x => (x.Level == "error" ? "✕ " : "⚠ ") + x.Text));
        FindingsText.Text = string.Join("\n", lines);
        ExplanationText.Text = answer.Explanation + (answer.Assumptions.Count > 0
            ? (english ? "\n\nAssumptions: " : "\n\nДопущения: ") + string.Join("; ", answer.Assumptions) : "");
        CopyButton.IsEnabled = allowed;
        AnimateResult();
    }

    private void ShowError(string title, string message)
    {
        ClearResult();
        FindingsText.Text = $"✕ {title}\n{message}";
        ScoreText.Text = T("Ошибка", "Error");
    }

    private void AnimateResult()
    {
        ResultPanel.Opacity = 0.35;
        var animation = new DoubleAnimation
        {
            From = 0.35, To = 1, Duration = new Duration(TimeSpan.FromMilliseconds(360)),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        Storyboard.SetTarget(animation, ResultPanel);
        Storyboard.SetTargetProperty(animation, "Opacity");
        var storyboard = new Storyboard();
        storyboard.Children.Add(animation);
        storyboard.Begin();
    }

    private void SetBusy(bool busy, string? text = null)
    {
        if (busy) _statusVersion++;
        CancelButton.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        GenerateButton.IsEnabled = !busy;
        ModelActionButton.IsEnabled = !busy;
        LanguageBox.IsEnabled = !busy;
        ModelBox.IsEnabled = !busy;
        DialectBox.IsEnabled = !busy;
        ReadOnlyToggle.IsEnabled = !busy;
        DdlBox.IsEnabled = !busy;
        QuestionBox.IsEnabled = !busy;
        BusyRing.IsActive = busy;
        BusyRing.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        GenerateButtonText.Text = text ?? T("Создать и проверить SQL", "Generate and validate SQL");
    }

    private async void Copy_Click(object sender, RoutedEventArgs e)
    {
        if (!CopyButton.IsEnabled || string.IsNullOrWhiteSpace(SqlBox.Text)) return;
        try
        {
            var package = new DataPackage();
            package.SetText(SqlBox.Text);
            Clipboard.SetContent(package);
            CopyButton.Content = T("Скопировано ✓", "Copied ✓");
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            CopyButton.Content = T("Буфер занят. Повторить", "Clipboard busy. Retry");
        }
        await Task.Delay(1400);
        if (!_closed) CopyButton.Content = T("Копировать SQL", "Copy SQL");
    }

    private async Task Dialog(string title, string content)
    {
        var dialog = new ContentDialog { XamlRoot = RootGrid.XamlRoot, Title = title, Content = content, CloseButtonText = T("Понятно", "OK") };
        await dialog.ShowAsync();
    }
}
