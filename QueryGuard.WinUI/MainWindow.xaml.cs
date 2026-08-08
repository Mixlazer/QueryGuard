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
    private bool _hasResult;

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
        Activated += async (_, _) => { if (_modelState == "checking") await RefreshModelStatus(); };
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
        appWindow.Resize(new SizeInt32(1360, 900));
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
        HeroTitle.Text = T("Текст → проверенный SQL", "Text → verified SQL");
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
        ResultHint.Text = T("SQL доступен для копирования только после проверок.", "SQL can be copied only after validation.");
        SqlTitle.Text = T("Проверенный SQL", "Verified SQL");
        SqlBox.PlaceholderText = T("Здесь появится SQL после генерации и проверки", "Generated and validated SQL will appear here");
        CopyButton.Content = T("Копировать SQL", "Copy SQL");
        QualityTitle.Text = T("Контроль качества", "Quality checks");
        ExplanationTitle.Text = T("Как построен запрос", "How the query was built");
        GenerateButtonText.Text = T("Создать и проверить SQL", "Generate and validate SQL");
        if (!_hasResult)
        {
            ScoreText.Text = T("Ожидание", "Waiting");
            FindingsText.Text = T("Ошибки и предупреждения появятся здесь.", "Errors and warnings will appear here.");
            ExplanationText.Text = T("Краткое объяснение модели появится здесь.", "A short model explanation will appear here.");
        }
        if (_modelState != "checking" && ModelBox.SelectedItem is ModelOption model) ShowModelState(model, _modelState);
    }

    private async Task RefreshModelStatus()
    {
        if (ModelBox.SelectedItem is not ModelOption model) return;
        var state = await _ollama.StatusAsync(model.Id);
        if (ModelBox.SelectedItem is not ModelOption selected || selected.Id != model.Id) return;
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
        if (!_hasResult) return;
        CopyButton.IsEnabled = false;
        ScoreText.Text = T("Устарел", "Outdated");
        FindingsText.Text = T("Контекст или режим изменён. Создайте запрос заново перед копированием.", "The context or safety mode changed. Generate again before copying.");
    }

    private async void ModelAction_Click(object sender, RoutedEventArgs e)
    {
        var model = SelectedModel;
        if (_modelState == "offline") { await RefreshModelStatus(); return; }
        SetBusy(true, T("Загружаю модель…", "Downloading model…"));
        try
        {
            await _ollama.PullAsync(model.Id, English);
            await RefreshModelStatus();
        }
        catch (Exception ex) { ShowError(T("Не удалось загрузить модель", "Model download failed"), ex.Message); }
        finally { SetBusy(false); }
    }

    private async void Generate_Click(object sender, RoutedEventArgs e)
    {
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

        SetBusy(true, english ? "Checking model…" : "Проверяю модель…");
        try
        {
            _modelState = await _ollama.StatusAsync(model.Id);
            ShowModelState(model, _modelState);
            if (_modelState != "ready") return;

            GenerateButtonText.Text = english ? "Generating and validating…" : "Генерирую и проверяю…";
            _hasResult = false;
            CopyButton.IsEnabled = false;
            SqlBox.Text = "";
            ScoreText.Text = english ? "Validating…" : "Проверка…";
            FindingsText.Text = english ? "The model is building a query under the selected dialect contract…" : "Модель строит запрос по диалектному контракту…";
            var answer = await _ollama.GenerateAsync(model.Id, dialect, ddl, question, english);
            var report = SqlValidator.Validate(answer.Sql, ddl, dialect, readOnly, english);
            var repaired = false;
            if (report.Errors.Count > 0)
            {
                var retry = await _ollama.GenerateAsync(model.Id, dialect, ddl, question, english,
                    report.Sql, report.Errors.Select(x => x.Text).ToList());
                var retryReport = SqlValidator.Validate(retry.Sql, ddl, dialect, readOnly, english);
                if (retryReport.Score > report.Score) { answer = retry; report = retryReport; repaired = true; }
            }
            ShowResult(answer, report, repaired, english);
        }
        catch (Exception ex)
        {
            ShowError(english ? "Generation failed" : "Генерация не завершена", ex.Message);
        }
        finally { SetBusy(false); }
    }

    private void ShowResult(ModelResult answer, ValidationReport report, bool repaired, bool english)
    {
        _hasResult = true;
        SqlBox.Text = report.Sql;
        ScoreText.Text = $"{report.Score} / 100";
        var lines = new List<string>();
        if (repaired) lines.Add(english ? "↻ The validator feedback improved the first result." : "↻ Первый вариант улучшен по замечаниям валидатора.");
        if (report.Findings.Count == 0) lines.Add(english ? "✓ Syntax, dialect, and identifiers passed all checks." : "✓ Синтаксис, диалект и идентификаторы прошли проверки.");
        lines.AddRange(report.Findings.Select(x => (x.Level == "error" ? "✕ " : "⚠ ") + x.Text));
        FindingsText.Text = string.Join("\n", lines);
        ExplanationText.Text = answer.Explanation + (answer.Assumptions.Count > 0
            ? (english ? "\n\nAssumptions: " : "\n\nДопущения: ") + string.Join("; ", answer.Assumptions) : "");
        CopyButton.IsEnabled = report.Errors.Count == 0;
        AnimateResult();
    }

    private void ShowError(string title, string message)
    {
        ModelInfoBar.Title = title;
        ModelInfoBar.Message = message;
        ModelInfoBar.Severity = InfoBarSeverity.Error;
        ModelInfoBar.IsOpen = true;
        SqlBox.Text = "";
        FindingsText.Text = "✕ " + message;
        ExplanationText.Text = "";
        ScoreText.Text = T("Ошибка", "Error");
        CopyButton.IsEnabled = false;
        _hasResult = false;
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

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        var package = new DataPackage();
        package.SetText(SqlBox.Text);
        Clipboard.SetContent(package);
        CopyButton.Content = T("Скопировано ✓", "Copied ✓");
        _ = Task.Delay(1400).ContinueWith(_ => DispatcherQueue.TryEnqueue(() => CopyButton.Content = T("Копировать SQL", "Copy SQL")));
    }

    private async Task Dialog(string title, string content)
    {
        var dialog = new ContentDialog { XamlRoot = RootGrid.XamlRoot, Title = title, Content = content, CloseButtonText = T("Понятно", "OK") };
        await dialog.ShowAsync();
    }
}
