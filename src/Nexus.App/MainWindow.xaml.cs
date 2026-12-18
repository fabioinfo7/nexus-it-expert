using System.IO;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using Nexus.App.Services;
using Nexus.DesktopAgent.Models;
using Nexus.DesktopAgent.Services;
using Nexus.DesktopAgent.Services.AI;

namespace Nexus.App;

public partial class MainWindow : Window
{
    private readonly ObservableCollection<FindingItem> findings = [];
    private readonly List<AiChatMessage> conversation = [];
    private readonly LocalReportStore reportStore = new();
    private OllamaRuntimeClient? aiClient;
    private string selectedModel = string.Empty;
    private InventoryReport? currentReport;
    private string currentPage = "dashboard";

    public MainWindow()
    {
        InitializeComponent();
        FindingsList.ItemsSource = findings;
        Loaded += async (_, _) => await InitializeAsync();
    }

    private async Task InitializeAsync()
    {
        AgentStatusText.Text = "Agente local iniciado";
        await RefreshInventoryAsync();
        await RefreshAiStatusAsync();
    }

    private async Task RefreshInventoryAsync()
    {
        try
        {
            SystemHealth.Text = "COLETANDO…";
            var report = await Task.Run(() => new SystemInventoryService().Collect());
            currentReport = report;
            CpuValue.Text = report.Computer.CpuName ?? "Não identificado";
            CpuDetail.Text = $"{report.Computer.LogicalProcessors} processadores lógicos";
            RamValue.Text = report.Computer.TotalPhysicalMemoryBytes is ulong bytes ? $"{bytes / 1073741824d:F1} GB" : "—";
            ProcessesValue.Text = report.Processes.Count.ToString("N0");
            FindingsValue.Text = report.Findings.Count.ToString("N0");
            ComputerName.Text = report.Computer.Name;
            WindowsVersion.Text = $"{report.OperatingSystem.Caption} • versão {report.OperatingSystem.Version}";
            var totalDisk = report.Disks.Sum(x => x.TotalBytes);
            var freeDisk = report.Disks.Sum(x => x.AvailableBytes);
            DiskSummary.Text = totalDisk > 0 ? $"{freeDisk / 1073741824d:F0} GB livres / {totalDisk / 1073741824d:F0} GB" : "Não identificado";
            NetworkSummary.Text = $"{report.NetworkAdapters.Count} interfaces";
            ServicesSummary.Text = $"{report.Services.Count} serviços";
            findings.Clear();
            foreach (var item in report.Findings.Take(12))
                findings.Add(new FindingItem(item.Code, item.Title, $"{item.Severity} • Confiança {item.Confidence}"));
            NoFindingsText.Visibility = findings.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            SystemHealth.Text = "LEITURA CONCLUÍDA";
            SystemHealth.Foreground = new SolidColorBrush(Color.FromRgb(77, 211, 164));
            LastScanText.Text = $"Última leitura: {DateTime.Now:HH:mm:ss}";
            try
            {
                var saved = await Task.Run(() => reportStore.SaveSnapshot(report));
                AgentStatusText.Text = $"Leitura salva • {Path.GetFileName(saved)}";
            }
            catch (Exception ex)
            {
                AgentStatusText.Text = $"Leitura concluída • histórico indisponível: {ex.Message}";
            }
            if (currentPage == "diagnostics") ShowDiagnostics();
            if (currentPage == "history") ShowHistory();
            if (currentPage == "reports") ShowReports();
        }
        catch (Exception ex)
        {
            SystemHealth.Text = "FALHA NA COLETA";
            AgentStatusText.Text = "Agente com erro de leitura";
            AddChatMessage($"Não consegui concluir a leitura local: {ex.Message}", false);
        }
    }

    private async Task RefreshAiStatusAsync()
    {
        try
        {
            aiClient?.Dispose();
            using var probe = new OllamaRuntimeClient();
            var status = await probe.CheckAvailabilityAsync();
            if (!status.IsAvailable)
            {
                AiStatusText.Text = "IA local: Ollama indisponível";
                aiClient = null;
                selectedModel = string.Empty;
                return;
            }
            selectedModel = status.Models.FirstOrDefault()?.Name ?? string.Empty;
            aiClient = selectedModel.Length > 0 ? new OllamaRuntimeClient(new OllamaRuntimeOptions { Model = selectedModel }) : null;
            AiStatusText.Text = selectedModel.Length > 0 ? $"IA local: {selectedModel}" : "IA local: sem modelo instalado";
        }
        catch { AiStatusText.Text = "IA local: não configurada"; aiClient = null; }
    }

    private void Nav_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.Tag is not string page) return;
        currentPage = page;
        DashboardPage.Visibility = page == "dashboard" ? Visibility.Visible : Visibility.Collapsed;
        ChatPage.Visibility = page == "chat" ? Visibility.Visible : Visibility.Collapsed;
        PlaceholderPage.Visibility = page is "diagnostics" or "repairs" or "history" or "reports" ? Visibility.Visible : Visibility.Collapsed;
        PageTitle.Text = page switch { "dashboard" => "Visão geral", "chat" => "NEXUS AI", "diagnostics" => "Diagnóstico", "repairs" => "Reparos e ações", "history" => "Histórico", "reports" => "Relatórios", _ => "NEXUS" };
        PlaceholderTitle.Text = PageTitle.Text;
        PlaceholderContent.Children.Clear();
        if (page == "diagnostics") ShowDiagnostics();
        else if (page == "history") ShowHistory();
        else if (page == "reports") ShowReports();
        else if (page == "repairs")
        {
            PlaceholderDescription.Text = "Os planos de reparo tipados e as pré-checagens estão disponíveis no núcleo, mas a execução permanece bloqueada. Esta tela não autoriza alterações.";
            AddInfo("Proteção ativa", "Nenhum serviço será reiniciado, cache DNS limpo, arquivo alterado ou comando SFC/DISM executado nesta versão.");
        }
    }

    private void ShowDiagnostics()
    {
        PlaceholderTitle.Text = "Diagnóstico baseado em evidências";
        PlaceholderDescription.Text = currentReport is null ? "Aguardando coleta local." : $"Coleta de {currentReport.CollectedAt:dd/MM/yyyy HH:mm:ss} • {currentReport.Findings.Count} achado(s). Selecione um item para consultar detalhes e recomendações.";
        if (currentReport is null) return;
        if (currentReport.Findings.Count == 0) { AddInfo("Nenhum achado nesta coleta", "Isso não garante ausência de problemas. A NEXUS analisa somente os sinais disponíveis no inventário atual."); return; }
        var list = new ListBox { Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Brushes.White, MaxHeight = 330, Margin = new Thickness(0, 12, 0, 12) };
        foreach (var finding in currentReport.Findings)
            list.Items.Add(new FindingItem(finding.Code, finding.Title, $"{finding.Severity} • Confiança: {finding.Confidence}"));
        var detail = new TextBlock { Foreground = new SolidColorBrush(Color.FromRgb(205, 219, 237)), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0) };
        list.SelectionChanged += (_, _) =>
        {
            if (list.SelectedItem is not FindingItem selected) return;
            var item = currentReport.Findings.FirstOrDefault(x => x.Code == selected.Code && x.Title == selected.Title);
            if (item is null) return;
            detail.Text = $"{item.Title}\n\nCódigo: {item.Code}\nSeveridade: {item.Severity}\nConfiança: {item.Confidence}\n\nAnálise:\n{item.Details}\n\nRecomendação:\n{item.Recommendation}\n\nEvidências:\n• {string.Join("\n• ", item.Evidence ?? [])}\n\nA NEXUS apresenta hipóteses e sinais observados; a recomendação não executa nenhuma alteração.";
        };
        PlaceholderContent.Children.Add(list);
        PlaceholderContent.Children.Add(new Border { Background = new SolidColorBrush(Color.FromRgb(13, 23, 40)), BorderBrush = new SolidColorBrush(Color.FromRgb(42, 60, 86)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(16), Child = detail });
        if (list.Items.Count > 0) list.SelectedIndex = 0;
    }

    private void ShowHistory()
    {
        PlaceholderTitle.Text = "Histórico de diagnósticos";
        PlaceholderDescription.Text = "Snapshots locais do inventário e diagnóstico. O histórico mantém até 30 coletas recentes nesta pasta da aplicação.";
        var history = reportStore.GetHistory();
        if (history.Count == 0) { AddInfo("Ainda não há histórico", "Atualize o diagnóstico para salvar a primeira coleta local."); return; }
        foreach (var item in history)
        {
            var button = new Button
            {
                Content = $"{item.CollectedAt.LocalDateTime:dd/MM/yyyy HH:mm:ss}   •   {item.ComputerName}   •   {item.FindingCount} achado(s)",
                Tag = item.Path, HorizontalContentAlignment = HorizontalAlignment.Left,
                Background = new SolidColorBrush(Color.FromRgb(18, 29, 47)), Foreground = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(39, 54, 76)), BorderThickness = new Thickness(1),
                Padding = new Thickness(14), Margin = new Thickness(0, 5, 0, 5)
            };
            button.Click += (_, _) =>
            {
                if (button.Tag is string path && reportStore.Load(path) is InventoryReport report)
                {
                    currentReport = report;
                    PageTitle.Text = "Diagnóstico histórico";
                    PlaceholderTitle.Text = $"Coleta de {report.CollectedAt:dd/MM/yyyy HH:mm:ss}";
                    PlaceholderContent.Children.Clear();
                    AddInfo(report.Computer.Name, $"{report.OperatingSystem.Caption} • {report.Findings.Count} achado(s). Volte à área Diagnóstico para examinar as evidências desta coleta.");
                    var export = new Button { Content = "Exportar esta coleta", Style = (Style)FindResource("Primary"), Margin = new Thickness(0, 12, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
                    export.Click += (_, _) => ExportReport(report);
                    PlaceholderContent.Children.Add(export);
                }
            };
            PlaceholderContent.Children.Add(button);
        }
    }

    private void ShowReports()
    {
        PlaceholderTitle.Text = "Relatórios técnicos";
        PlaceholderDescription.Text = "Exporte o inventário e as evidências da coleta atual. Revise informações de identificação, caminhos e eventos antes de compartilhar.";
        if (currentReport is null) { AddInfo("Nenhuma coleta disponível", "Atualize o diagnóstico antes de exportar um relatório."); return; }
        AddInfo("Coleta atual", $"{currentReport.Computer.Name} • {currentReport.CollectedAt:dd/MM/yyyy HH:mm:ss} • {currentReport.Findings.Count} achado(s).");
        var export = new Button { Content = "Exportar relatório (HTML + JSON)", Style = (Style)FindResource("Primary"), Margin = new Thickness(0, 12, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
        export.Click += (_, _) => ExportReport(currentReport);
        PlaceholderContent.Children.Add(export);
        AddInfo("Armazenamento local", Path.Combine(AppContext.BaseDirectory, "Reports"));
    }

    private void ExportReport(InventoryReport report)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Salvar relatório técnico NEXUS",
            Filter = "Relatório HTML (*.html)|*.html|Relatório JSON (*.json)|*.json",
            FileName = $"NEXUS-{report.Computer.Name}-{report.CollectedAt:yyyyMMdd-HHmm}.html",
            AddExtension = true
        };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            var path = dialog.FileName;
            if (dialog.FilterIndex == 2 || Path.GetExtension(path).Equals(".json", StringComparison.OrdinalIgnoreCase))
                reportStore.ExportJson(report, path);
            else
                reportStore.ExportHtml(report, path);
            MessageBox.Show(this, $"Relatório salvo em:\n{path}\n\nRevise os dados antes de compartilhar.", "NEXUS — Exportação concluída", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Não foi possível exportar o relatório: {ex.Message}", "NEXUS", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void AddInfo(string title, string description)
    {
        PlaceholderContent.Children.Add(new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(18, 29, 47)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(39, 54, 76)),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10),
            Padding = new Thickness(16), Margin = new Thickness(0, 8, 0, 8),
            Child = new StackPanel
            {
                Children =
                {
                    new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White },
                    new TextBlock { Text = description, TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(Color.FromRgb(145, 160, 184)), Margin = new Thickness(0, 6, 0, 0) }
                }
            }
        });
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e)
    {
        await RefreshInventoryAsync();
        await RefreshAiStatusAsync();
    }

    private async void Send_Click(object sender, RoutedEventArgs e) => await SendMessageAsync();

    private async void ChatInput_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None)
        {
            e.Handled = true;
            await SendMessageAsync();
        }
    }

    private async Task SendMessageAsync()
    {
        var prompt = ChatInput.Text.Trim();
        if (prompt.Length == 0) return;
        ChatInput.Clear();
        AddChatMessage(prompt, true);
        if (aiClient is null || string.IsNullOrWhiteSpace(selectedModel))
        {
            AddChatMessage("A IA local ainda não está disponível. Instale e inicie o Ollama e baixe um modelo compatível. O dashboard e o inventário local continuam disponíveis.", false);
            return;
        }
        try
        {
            conversation.Add(new AiChatMessage("user", prompt));
            var response = await aiClient.ChatAsync(conversation.TakeLast(20).ToArray());
            conversation.Add(new AiChatMessage("assistant", response.Content));
            AddChatMessage(response.Content, false);
        }
        catch (Exception ex) { AddChatMessage($"Não foi possível obter resposta do modelo local: {ex.Message}", false); }
    }

    private void AddChatMessage(string message, bool isUser)
    {
        var border = new Border
        {
            Background = new SolidColorBrush(isUser ? Color.FromRgb(18, 65, 88) : Color.FromRgb(23, 38, 59)),
            CornerRadius = new CornerRadius(12), Padding = new Thickness(15),
            Margin = new Thickness(isUser ? 60 : 0, 0, isUser ? 0 : 60, 12),
            HorizontalAlignment = isUser ? HorizontalAlignment.Right : HorizontalAlignment.Left, MaxWidth = 780
        };
        border.Child = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, FontSize = 13, Foreground = new SolidColorBrush(Color.FromRgb(231, 241, 252)) };
        ChatMessages.Children.Add(border);
        ChatScroll.ScrollToEnd();
    }

    private sealed record FindingItem(string Code, string Title, string Description)
    {
        public override string ToString() => $"{Title} — {Description}";
    }
}
