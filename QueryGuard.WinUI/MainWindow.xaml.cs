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

    public MainWindow()
    {
        InitializeComponent();
        Title = "QueryGuard";
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        TrySetMica();
        ConfigureWindow();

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
        Activated += async (_, _) => { if (_modelState == "checking") await RefreshModelStatus(); };
    }

    private ModelOption SelectedModel => (ModelOption)ModelBox.SelectedItem;
    private DialectProfile SelectedDialect => (DialectProfile)DialectBox.SelectedItem;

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
        catch { /* Windows 10 fallback uses theme background. */ }
    }

    private async Task RefreshModelStatus()
    {
        if (ModelBox.SelectedItem is null) return;
        _modelState = await _ollama.StatusAsync(SelectedModel.Id);
        switch (_modelState)
        {
            case "ready":
                ModelInfoBar.IsOpen = false;
                break;
            case "missing":
                ModelInfoBar.Title = $"Модель {SelectedModel.Id} не загружена";
                ModelInfoBar.Message = $"Потребуется скачать {SelectedModel.Size}. Остальные модели это не затронет.";
                ModelInfoBar.Severity = InfoBarSeverity.Warning;
                ModelActionButton.Content = "Загрузить модель";
                ModelInfoBar.IsOpen = true;
                break;
            default:
                ModelInfoBar.Title = "Нет подключения к Ollama";
                ModelInfoBar.Message = "Запустите Ollama из меню Пуск, затем повторите проверку.";
                ModelInfoBar.Severity = InfoBarSeverity.Error;
                ModelActionButton.Content = "Проверить снова";
                ModelInfoBar.IsOpen = true;
                break;
        }
    }

    private async void ModelBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initialized) await RefreshModelStatus();
    }

    private void DialectBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initialized) FindingsText.Text = $"Выбран синтаксис {SelectedDialect.Title}. Новый результат будет проверен заново.";
    }

    private async void ModelAction_Click(object sender, RoutedEventArgs e)
    {
        if (_modelState == "offline") { await RefreshModelStatus(); return; }
        SetBusy(true, "Загружаю модель…");
        try
        {
            await _ollama.PullAsync(SelectedModel.Id);
            await RefreshModelStatus();
        }
        catch (Exception ex) { ShowError("Не удалось загрузить модель", ex.Message); }
        finally { SetBusy(false); }
    }

    private async void Generate_Click(object sender, RoutedEventArgs e)
    {
        var ddl = DdlBox.Text.Trim();
        var question = QuestionBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(ddl) || string.IsNullOrWhiteSpace(question))
        {
            await Dialog("Нужны данные", "Заполните DDL-схему и задачу.");
            return;
        }
        if (ddl.Length > 60_000 || question.Length > 4_000)
        {
            await Dialog("Слишком большой контекст", "Оставьте только связанные таблицы: DDL до 60 000, задача до 4 000 символов.");
            return;
        }
        await RefreshModelStatus();
        if (_modelState != "ready") return;

        SetBusy(true, "Генерирую и проверяю…");
        CopyButton.IsEnabled = false;
        SqlBox.Text = "";
        ScoreText.Text = "Проверка…";
        FindingsText.Text = "Модель строит запрос по диалектному контракту…";
        try
        {
            var answer = await _ollama.GenerateAsync(SelectedModel.Id, SelectedDialect, ddl, question);
            var report = SqlValidator.Validate(answer.Sql, ddl, SelectedDialect, ReadOnlyToggle.IsOn);
            var repaired = false;
            if (report.Errors.Count > 0)
            {
                var retry = await _ollama.GenerateAsync(SelectedModel.Id, SelectedDialect, ddl, question,
                    report.Sql, report.Errors.Select(x => x.Text).ToList());
                var retryReport = SqlValidator.Validate(retry.Sql, ddl, SelectedDialect, ReadOnlyToggle.IsOn);
                if (retryReport.Score >= report.Score) { answer = retry; report = retryReport; repaired = true; }
            }
            ShowResult(answer, report, repaired);
        }
        catch (Exception ex)
        {
            ShowError("Генерация не завершена", ex.Message);
            if (ex.Message.Contains("не загружена", StringComparison.OrdinalIgnoreCase)) await RefreshModelStatus();
        }
        finally { SetBusy(false); }
    }

    private void ShowResult(ModelResult answer, ValidationReport report, bool repaired)
    {
        SqlBox.Text = report.Sql;
        ScoreText.Text = $"{report.Score} / 100";
        var lines = new List<string>();
        if (repaired) lines.Add("↻ Первый вариант исправлен по замечаниям валидатора.");
        if (report.Findings.Count == 0) lines.Add("✓ Синтаксис, диалект и идентификаторы прошли проверки.");
        lines.AddRange(report.Findings.Select(x => (x.Level == "error" ? "✕ " : "⚠ ") + x.Text));
        FindingsText.Text = string.Join("\n", lines);
        ExplanationText.Text = answer.Explanation + (answer.Assumptions.Count > 0
            ? "\n\nДопущения: " + string.Join("; ", answer.Assumptions) : "");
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
        ScoreText.Text = "Ошибка";
        CopyButton.IsEnabled = false;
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

    private void SetBusy(bool busy, string text = "Создать и проверить SQL")
    {
        GenerateButton.IsEnabled = !busy;
        ModelActionButton.IsEnabled = !busy;
        BusyRing.IsActive = busy;
        BusyRing.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        GenerateButtonText.Text = text;
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        var package = new DataPackage();
        package.SetText(SqlBox.Text);
        Clipboard.SetContent(package);
        CopyButton.Content = "Скопировано ✓";
        _ = Task.Delay(1400).ContinueWith(_ => DispatcherQueue.TryEnqueue(() => CopyButton.Content = "Копировать SQL"));
    }

    private async Task Dialog(string title, string content)
    {
        var dialog = new ContentDialog { XamlRoot = RootGrid.XamlRoot, Title = title, Content = content, CloseButtonText = "Понятно" };
        await dialog.ShowAsync();
    }
}
