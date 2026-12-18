using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Nexus.DesktopAgent.Services;
using Nexus.DesktopAgent.Services.AI;

namespace Nexus.App;

public partial class MainWindow : Window
{
    private readonly ObservableCollection<FindingItem> findings = [];
    private readonly List<AiChatMessage> conversation = [];
    private OllamaRuntimeClient? aiClient;
    private string selectedModel = string.Empty;
    private bool inventoryLoaded;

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
            CpuValue.Text = report.Computer.CpuName ?? "Não identificado";
            CpuDetail.Text = $"{report.Computer.LogicalProcessors} processadores lógicos";
            RamValue.Text = report.Computer.TotalPhysicalMemoryBytes is ulong bytes ? $"{bytes / 1024d / 1024d / 1024d:F1} GB" : "—";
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
                findings.Add(new FindingItem(item.Title, $"{item.Severity} • {item.Recommendation}"));
            NoFindingsText.Visibility = findings.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            SystemHealth.Text = "LEITURA CONCLUÍDA";
            SystemHealth.Foreground = new SolidColorBrush(Color.FromRgb(77, 211, 164));
            LastScanText.Text = $"Última leitura: {DateTime.Now:HH:mm:ss}";
            inventoryLoaded = true;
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
            if (selectedModel.Length > 0)
                aiClient = new OllamaRuntimeClient(new OllamaRuntimeOptions { Model = selectedModel });
            else
                aiClient = null;
            AiStatusText.Text = selectedModel.Length > 0 ? $"IA local: {selectedModel}" : "IA local: sem modelo instalado";
        }
        catch { AiStatusText.Text = "IA local: não configurada"; aiClient = null; }
    }

    private void Nav_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.Tag is not string page) return;
        DashboardPage.Visibility = page == "dashboard" ? Visibility.Visible : Visibility.Collapsed;
        ChatPage.Visibility = page == "chat" ? Visibility.Visible : Visibility.Collapsed;
        PlaceholderPage.Visibility = page is "diagnostics" or "repairs" or "history" or "reports" ? Visibility.Visible : Visibility.Collapsed;
        PageTitle.Text = page switch { "dashboard" => "Visão geral", "chat" => "NEXUS AI", "diagnostics" => "Diagnóstico", "repairs" => "Reparos e ações", "history" => "Histórico", "reports" => "Relatórios", _ => "NEXUS" };
        PlaceholderTitle.Text = PageTitle.Text;
        PlaceholderDescription.Text = page switch
        {
            "diagnostics" => inventoryLoaded ? $"A coleta atual encontrou {findings.Count} achado(s) para investigação. A visualização detalhada com evidências será conectada na próxima etapa." : "Aguardando a primeira coleta local.",
            "repairs" => "Os planos de reparo tipados e as pré-checagens estão em desenvolvimento. Esta área exibirá impacto, alvo, evidências, autorização explícita e validação posterior. Execução ainda bloqueada.",
            "history" => "O histórico auditável de operações será exibido aqui. Nesta versão, nenhuma ação de alteração do Windows é executada.",
            "reports" => "Relatórios técnicos exportáveis serão disponibilizados aqui, com revisão de dados antes de compartilhar.",
            _ => "Área de trabalho em preparação."
        };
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

    private sealed record FindingItem(string Title, string Description);
}