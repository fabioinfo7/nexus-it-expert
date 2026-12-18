using System.Text.Json;
using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Nexus.App.Services;
using Nexus.DesktopAgent.Services.Remote;

namespace Nexus.App;

public sealed class RemoteComputerCenterWindow : Window
{
    private readonly RemoteComputerRegistry registry = new();
    private readonly RemoteInventoryHistoryStore history = new();
    private readonly RemoteComputerStatusStore statuses = new();
    private readonly RemoteQueryAuditStore remoteAudit = new();
    private readonly ListBox computers = new();
    private readonly ListBox snapshots = new();
    private readonly ComboBox compareWith = new();
    private readonly StackPanel details = new();
    private readonly TextBlock feedback = new();
    private readonly TextBox search = new() { MinWidth = 150, Margin = new Thickness(0, 0, 0, 8), Padding = new Thickness(8), Background = B("#0D1728"), Foreground = Brushes.White, BorderBrush = B("#25334B") };
    private readonly ComboBox statusFilter = new() { MinWidth = 150, Margin = new Thickness(0, 0, 0, 8), Padding = new Thickness(6), Background = B("#0D1728"), Foreground = Brushes.White };
    private readonly TextBlock assetSummary = new() { Foreground = B("#C5D5E8"), Margin = new Thickness(0, 0, 0, 10), TextWrapping = TextWrapping.Wrap };
    private readonly Button check = new() { Content = "Verificar selecionado" };
    private readonly Button collect = new() { Content = "Coletar inventário" };
    private readonly Button detailsRemote = new() { Content = "Detalhar serviços/processos" };
    private readonly Button exportHtml = new() { Content = "Exportar HTML" };
    private readonly Button exportJson = new() { Content = "Exportar JSON" };
    private readonly Button compare = new() { Content = "Comparar selecionadas" };

    private static SolidColorBrush B(string c) => new((Color)ColorConverter.ConvertFromString(c)!);
    private string? Target => (computers.SelectedItem as ListBoxItem)?.Tag as string;

    public RemoteComputerCenterWindow()
    {
        Title = "NEXUS • Central de computadores"; Width = 1120; Height = 740; MinWidth = 900; MinHeight = 600;
        WindowStartupLocation = WindowStartupLocation.CenterOwner; Background = B("#0B1020");
        Build(); Reload();
    }

    private void Build()
    {
        var root = new Grid { Margin = new Thickness(22) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var heading = new StackPanel { Margin = new Thickness(0, 0, 0, 18) };
        heading.Children.Add(new TextBlock { Text = "CENTRAL DE COMPUTADORES", Foreground = B("#66CFEF"), FontSize = 10, FontWeight = FontWeights.Bold });
        heading.Children.Add(new TextBlock { Text = "Estações sob acompanhamento", FontSize = 25, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 6, 0, 4) });
        heading.Children.Add(new TextBlock { Text = "Cadastro, conectividade, inventário e histórico por estação.", Foreground = B("#91A0B8") });
        root.Children.Add(heading);

        var body = new Grid(); body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(.9, GridUnitType.Star) }); body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });
        Grid.SetRow(body, 1); root.Children.Add(body);
        var left = new Border { Background = B("#121A2B"), BorderBrush = B("#25334B"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(14), Margin = new Thickness(0, 0, 12, 0) };
        var leftPanel = new DockPanel(); var add = new Button { Content = "＋ Cadastrar computador", Padding = new Thickness(12, 9, 12, 9), Background = B("#168EB7"), Foreground = Brushes.White, BorderThickness = new Thickness(0), Margin = new Thickness(0, 0, 0, 10) };
        add.Click += AddComputer; DockPanel.SetDock(add, Dock.Top); leftPanel.Children.Add(add);
        var filters = new StackPanel();
        search.ToolTip = "Pesquisar por nome de exibição ou endereço";
        search.TextChanged += (_, _) => Reload(Target);
        filters.Children.Add(search);
        statusFilter.Items.Add("Todos os status");
        statusFilter.Items.Add("Online • TCP 5986");
        statusFilter.Items.Add("Indisponível");
        statusFilter.Items.Add("Nunca verificado");
        statusFilter.SelectedIndex = 0;
        statusFilter.SelectionChanged += (_, _) => Reload(Target);
        filters.Children.Add(statusFilter);
        assetSummary.FontSize = 11;
        filters.Children.Add(assetSummary);
        DockPanel.SetDock(filters, Dock.Top); leftPanel.Children.Add(filters);
        var label = new TextBlock { Text = "ESTAÇÕES CADASTRADAS", Foreground = B("#66CFEF"), FontSize = 10, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 4, 0, 8) };
        DockPanel.SetDock(label, Dock.Top); leftPanel.Children.Add(label);
        computers.Background = B("#0D1728"); computers.Foreground = Brushes.White; computers.BorderBrush = B("#25334B"); computers.SelectionChanged += (_, _) => ShowDetails();
        leftPanel.Children.Add(computers); left.Child = leftPanel; body.Children.Add(left);

        var right = new Border { Background = B("#121A2B"), BorderBrush = B("#25334B"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(18) };
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto }; var panel = new StackPanel();
        var actions = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
        StyleAction(check); check.Click += async (_, _) => await CheckSelectedAsync();
        var all = new Button { Content = "Verificar todos" }; StyleAction(all); all.Click += async (_, _) => await CheckAllAsync();
        StyleAction(collect); collect.Click += async (_, _) => await CollectAsync();
        StyleAction(detailsRemote); detailsRemote.Click += async (_, _) => await ShowRemoteDetailsAsync();
        var remove = new Button { Content = "Remover cadastro" }; StyleAction(remove); remove.Click += (_, _) => RemoveSelected();
        StyleAction(exportHtml); exportHtml.Click += (_, _) => ExportSelected("html");
        StyleAction(exportJson); exportJson.Click += (_, _) => ExportSelected("json");
        actions.Children.Add(check); actions.Children.Add(all); actions.Children.Add(collect); actions.Children.Add(detailsRemote); actions.Children.Add(exportHtml); actions.Children.Add(exportJson); actions.Children.Add(remove); panel.Children.Add(actions);
        feedback.Text = "Selecione uma estação para ver detalhes."; feedback.Foreground = B("#91A0B8"); feedback.TextWrapping = TextWrapping.Wrap; feedback.Margin = new Thickness(0, 0, 0, 12); panel.Children.Add(feedback);
        panel.Children.Add(Section("DETALHES DA ESTAÇÃO")); panel.Children.Add(details);
        panel.Children.Add(Section("HISTÓRICO DE INVENTÁRIOS"));
        snapshots.Background = B("#0D1728"); snapshots.Foreground = Brushes.White; snapshots.BorderBrush = B("#25334B"); snapshots.MaxHeight = 160;
        snapshots.SelectionChanged += (_, _) => { exportHtml.IsEnabled = snapshots.SelectedItem is ListBoxItem; exportJson.IsEnabled = snapshots.SelectedItem is ListBoxItem; };
        panel.Children.Add(snapshots);
        var compareRow = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
        compareWith.MinWidth = 190; compareWith.Background = B("#0D1728"); compareWith.Foreground = Brushes.White; compareWith.BorderBrush = B("#25334B");
        StyleAction(compare); compare.Click += (_, _) => CompareSnapshot();
        DockPanel.SetDock(compare, Dock.Right); compareRow.Children.Add(compare); compareRow.Children.Add(compareWith); panel.Children.Add(compareRow);
        exportHtml.IsEnabled = false; exportJson.IsEnabled = false;
        scroll.Content = panel; right.Child = scroll; Grid.SetColumn(right, 1); body.Children.Add(right);
        var foot = new TextBlock { Text = "ONLINE indica somente que a porta TCP 5986 respondeu. Não comprova autenticação, autorização ou disponibilidade do inventário.", Foreground = B("#8192AA"), FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 14, 0, 0) };
        Grid.SetRow(foot, 2); root.Children.Add(foot); Content = root;
    }

    private void StyleAction(Button b) { b.Margin = new Thickness(0, 0, 8, 8); b.Padding = new Thickness(11, 8, 11, 8); b.Background = B("#1B2940"); b.Foreground = Brushes.White; b.BorderBrush = B("#2B405D"); }
    private static TextBlock Section(string text) => new() { Text = text, Foreground = B("#66CFEF"), FontSize = 10, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 8, 0, 8) };

    private void Reload(string? target = null)
    {
        computers.Items.Clear();
        var all = registry.GetAll();
        var online = all.Count(c => statuses.Get(c.Target)?.TcpReachable == true);
        var offline = all.Count(c => statuses.Get(c.Target) is { TcpReachable: false });
        var never = all.Count(c => statuses.Get(c.Target) is null);
        assetSummary.Text = $"ATIVOS  {all.Count}     ONLINE  {online}     INDISPONÍVEIS  {offline}     NÃO VERIFICADOS  {never}";
        var query = search.Text.Trim();
        var filter = statusFilter.SelectedItem?.ToString() ?? "Todos os status";
        foreach (var c in all)
        {
            var status = statuses.Get(c.Target);
            if (!string.IsNullOrEmpty(query) && !c.Target.Contains(query, StringComparison.OrdinalIgnoreCase) && !c.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase)) continue;
            if (filter == "Online • TCP 5986" && status?.TcpReachable != true) continue;
            if (filter == "Indisponível" && (status is null || status.TcpReachable)) continue;
            if (filter == "Nunca verificado" && status is not null) continue;
            var last = history.GetLatest(c.Target);
            computers.Items.Add(new ListBoxItem { Tag = c.Target, Padding = new Thickness(10), Content = $"{c.DisplayName}\n{c.Target}\n{StatusLabel(c.Target)}\n{(last is null ? "Sem inventário salvo" : $"Última coleta: {last.CollectedAt.ToLocalTime():dd/MM HH:mm}")}" });
        }
        if (target is not null) computers.SelectedItem = computers.Items.OfType<ListBoxItem>().FirstOrDefault(x => Equals(x.Tag, target));
        if (computers.SelectedIndex < 0 && computers.Items.Count > 0) computers.SelectedIndex = 0;
        if (computers.Items.Count == 0) feedback.Text = all.Count == 0 ? "Nenhum computador cadastrado. Use Cadastrar computador para começar." : "Nenhuma estação corresponde à pesquisa e ao filtro selecionado.";
    }

    private string StatusLabel(string target) => statuses.Get(target) is { } s ? $"{(s.TcpReachable ? "ONLINE" : "INDISPONÍVEL")} • {s.CheckedAt.ToLocalTime():dd/MM HH:mm}" : "Status ainda não verificado";

    private void AddComputer(object sender, RoutedEventArgs e)
    {
        var w = new Window { Title = "Cadastrar estação", Owner = this, Width = 420, Height = 205, WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize, Background = B("#121A2B") };
        var p = new StackPanel { Margin = new Thickness(20) }; p.Children.Add(new TextBlock { Text = "Nome DNS ou NetBIOS", Foreground = Brushes.White, Margin = new Thickness(0, 0, 0, 8) });
        var input = new TextBox { Background = B("#0D1728"), Foreground = Brushes.White, BorderBrush = B("#2B405D"), Padding = new Thickness(10) }; p.Children.Add(input);
        var save = new Button { Content = "Cadastrar", Margin = new Thickness(0, 14, 0, 0), Padding = new Thickness(12, 8, 12, 8), Background = B("#168EB7"), Foreground = Brushes.White };
        save.Click += (_, _) => { try { registry.Register(input.Text); w.DialogResult = true; w.Close(); } catch (Exception ex) { MessageBox.Show(w, ex.Message, "NEXUS", MessageBoxButton.OK, MessageBoxImage.Warning); } };
        p.Children.Add(save); w.Content = p; if (w.ShowDialog() == true) Reload(input.Text.Trim().TrimEnd('.'));
    }

    private async Task CheckSelectedAsync()
    {
        if (Target is not string t) return; check.IsEnabled = false; feedback.Text = $"Verificando {t}…";
        try { var r = await RemoteEndpointProbe.CheckAsync(t, TimeSpan.FromSeconds(4)); statuses.Save(t, r.TcpReachable, r.Message); Reload(t); feedback.Text = $"{t}: {(r.TcpReachable ? "ONLINE • TCP 5986 acessível" : "OFFLINE/INDISPONÍVEL")}\n{r.Message}"; feedback.Foreground = B(r.TcpReachable ? "#4DD3A4" : "#F5B85A"); }
        catch (Exception ex) { statuses.Save(t, false, ex.Message); Reload(t); feedback.Text = ex.Message; feedback.Foreground = B("#F5B85A"); } finally { check.IsEnabled = true; }
    }

    private async Task CheckAllAsync()
    {
        var items = registry.GetAll(); check.IsEnabled = false; var up = 0; var down = 0;
        foreach (var c in items) { feedback.Text = $"Verificando {c.Target}…"; try { var probe = await RemoteEndpointProbe.CheckAsync(c.Target, TimeSpan.FromSeconds(4)); statuses.Save(c.Target, probe.TcpReachable, probe.Message); if (probe.TcpReachable) up++; else down++; } catch (Exception ex) { statuses.Save(c.Target, false, ex.Message); down++; } }
        Reload(Target); feedback.Text = $"Verificação concluída • {up} com TCP 5986 acessível • {down} indisponível(is)."; check.IsEnabled = true;
    }

    private async Task CollectAsync()
    {
        if (Target is not string t) return; collect.IsEnabled = false; feedback.Text = $"Coletando inventário somente leitura de {t}…";
        try { var result = await RemoteInventoryClient.CollectAsync(t); var path = history.Save(result); feedback.Text = $"Inventário salvo localmente: {System.IO.Path.GetFileName(path)}"; feedback.Foreground = B("#4DD3A4"); Reload(t); ShowDetails(); }
        catch (Exception ex) { feedback.Text = $"Falha no inventário: {ex.Message}"; feedback.Foreground = B("#F5B85A"); } finally { collect.IsEnabled = true; }
    }

    private async Task ShowRemoteDetailsAsync()
    {
        if (Target is not string t) return;
        detailsRemote.IsEnabled = false;
        feedback.Text = $"Consultando serviços e processos de {t} (somente leitura)…";
        try
        {
            var result = await RemoteSystemDetailsClient.CollectAsync(t);
            remoteAudit.Record(t, "remote_services_processes_read", true,
                result.Services.GetArrayLength(), result.Processes.GetArrayLength());
            var window = new RemoteSystemDetailsWindow(t, result) { Owner = this };
            window.ShowDialog();
            feedback.Text = $"Consulta concluída e auditada para {t}. Nenhuma alteração foi realizada.";
            feedback.Foreground = B("#4DD3A4");
        }
        catch (Exception ex)
        {
            try
            {
                remoteAudit.Record(t, "remote_services_processes_read", false,
                    failureCode: ex is TimeoutException ? "timeout" :
                        ex is UnauthorizedAccessException ? "access_denied" : "query_failed");
            }
            catch (Exception auditError)
            {
                feedback.Text = $"Falha na consulta e na gravação da auditoria: {auditError.GetType().Name}.";
                feedback.Foreground = B("#F5B85A");
                return;
            }
            feedback.Text = $"Falha na consulta detalhada: {ex.Message}";
            feedback.Foreground = B("#F5B85A");
        }
        finally { detailsRemote.IsEnabled = true; }
    }

    private void RemoveSelected()
    {
        if (Target is not string t) return;
        if (MessageBox.Show(this, $"Remover {t} da lista? O histórico será preservado.", "NEXUS", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        registry.Remove(t); Reload();
    }

    private void ShowDetails()
    {
        details.Children.Clear(); snapshots.Items.Clear(); compareWith.Items.Clear();
        exportHtml.IsEnabled = false; exportJson.IsEnabled = false;
        if (Target is not string t) return;
        AddDetail("Computador", t);
        if (statuses.Get(t) is { } status)
        {
            AddDetail("Conectividade TCP 5986", status.TcpReachable ? "Acessível" : "Indisponível");
            AddDetail("Última verificação", status.CheckedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss"));
            AddDetail("Resultado", status.Message);
        }
        else AddDetail("Conectividade", "Ainda não verificada");
        var latest = history.GetLatest(t);
        if (latest is null) { AddDetail("Inventário", "Nenhuma coleta salva."); return; }
        var d = latest.Inventory;
        AddDetail("Última coleta", latest.CollectedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss"));
        AddDetail("Sistema operacional", Read(d, "OperatingSystem", "Caption"));
        AddDetail("Versão / build", Read(d, "OperatingSystem", "Version") + " / " + Read(d, "OperatingSystem", "BuildNumber"));
        AddDetail("Fabricante / modelo", Read(d, "Manufacturer") + " / " + Read(d, "Model"));
        AddDetail("Domínio", Read(d, "Domain")); AddDetail("RAM (bytes)", Read(d, "TotalPhysicalMemoryBytes"));
        AddDetail("Processadores / discos", $"{Count(d, "Processors")} / {Count(d, "LogicalDisks")}");
        AddDetail("Serviços / programas", $"{Count(d, "Services")} / {Count(d, "InstalledPrograms")}");
        foreach (var snap in history.GetHistory(t))
        {
            var label = snap.CollectedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss");
            snapshots.Items.Add(new ListBoxItem { Tag = snap, Content = label, Padding = new Thickness(8) });
            compareWith.Items.Add(new ComboBoxItem { Tag = snap, Content = label });
        }
        if (compareWith.Items.Count > 1) compareWith.SelectedIndex = 1;
    }

    private void CompareSnapshot()
    {
        if (snapshots.SelectedItem is not ListBoxItem { Tag: RemoteInventoryResult first } ||
            compareWith.SelectedItem is not ComboBoxItem { Tag: RemoteInventoryResult second })
        { feedback.Text = "Selecione duas coletas para comparar."; return; }
        if (first.CollectedAt == second.CollectedAt)
        { feedback.Text = "Escolha duas coletas diferentes."; return; }
        var earlier = first.CollectedAt < second.CollectedAt ? first : second;
        var later = first.CollectedAt < second.CollectedAt ? second : first;
        feedback.Text = RemoteInventoryHistoryStore.BuildComparison(earlier, later);
        feedback.Foreground = B("#C5D5E8");
    }

    private void ExportSelected(string format)
    {
        if (snapshots.SelectedItem is not ListBoxItem { Tag: RemoteInventoryResult selected }) return;
        var dialog = new SaveFileDialog
        {
            Title = "Exportar inventário remoto",
            Filter = format == "html" ? "Relatório HTML (*.html)|*.html" : "Arquivo JSON (*.json)|*.json",
            FileName = $"NEXUS-{SafeFileName(selected.Target)}-{selected.CollectedAt:yyyyMMdd-HHmmss}.{format}",
            AddExtension = true,
            OverwritePrompt = true
        };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            var path = RemoteInventoryReportExporter.Export(selected, dialog.FileName, format);
            feedback.Text = $"Relatório exportado: {path}";
            feedback.Foreground = B("#4DD3A4");
        }
        catch (Exception ex)
        {
            feedback.Text = $"Falha ao exportar: {ex.Message}";
            feedback.Foreground = B("#F5B85A");
        }
    }

    private static string SafeFileName(string value)
    {
        var invalid = System.IO.Path.GetInvalidFileNameChars();
        return string.Concat(value.Select(c => invalid.Contains(c) ? '_' : c));
    }

    private void AddDetail(string label, string value)
    {
        var row = new Grid { Margin = new Thickness(0, 4, 0, 4) }; row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(145) }); row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.Children.Add(new TextBlock { Text = label, Foreground = B("#91A0B8"), FontSize = 12 });
        var valueText = new TextBlock { Text = value, Foreground = Brushes.White, FontSize = 12, TextWrapping = TextWrapping.Wrap }; Grid.SetColumn(valueText, 1); row.Children.Add(valueText); details.Children.Add(row);
    }

    private static string Read(JsonElement root, params string[] path)
    {
        var node = root; foreach (var part in path) if (node.ValueKind != JsonValueKind.Object || !node.TryGetProperty(part, out node)) return "—"; return node.ToString();
    }
    private static int Count(JsonElement root, string name) => root.ValueKind == JsonValueKind.Object && root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Array ? v.GetArrayLength() : 0;
}

public partial class MainWindow
{
    private void ComputerCenter_Click(object sender, RoutedEventArgs e) => new RemoteComputerCenterWindow { Owner = this }.ShowDialog();
}


public sealed class RemoteSystemDetailsWindow : Window
{
    public RemoteSystemDetailsWindow(string target, RemoteSystemDetailsResult result)
    {
        Title = $"NEXUS • Serviços e processos • {target}";
        Width = 1040; Height = 720; MinWidth = 760; MinHeight = 520;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#0B1020")!);
        var root = new DockPanel { Margin = new Thickness(18) };
        var header = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
        header.Children.Add(new TextBlock { Text = "CONSULTA REMOTA • SOMENTE LEITURA", Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#66CFEF")!), FontSize = 10, FontWeight = FontWeights.Bold });
        header.Children.Add(new TextBlock { Text = target, Foreground = Brushes.White, FontSize = 22, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 5, 0, 4) });
        header.Children.Add(new TextBlock { Text = $"Coletado em {result.CollectedAt.ToLocalTime():dd/MM/yyyy HH:mm:ss} • {result.Services.GetArrayLength()} serviços • {result.Processes.GetArrayLength()} processos", Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#91A0B8")!) });
        DockPanel.SetDock(header, Dock.Top); root.Children.Add(header);
        var tabs = new TabControl();
        tabs.Items.Add(CreateTab("SERVIÇOS", result.Services));
        tabs.Items.Add(CreateTab("PROCESSOS", result.Processes));
        root.Children.Add(tabs);
        Content = root;
    }

    private static TabItem CreateTab(string title, JsonElement data)
    {
        var text = new TextBox
        {
            Text = JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true }),
            IsReadOnly = true, AcceptsReturn = true, AcceptsTab = true,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            FontFamily = new FontFamily("Consolas"), FontSize = 12,
            Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#0D1728")!),
            Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#D5E2F2")!),
            BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#25334B")!),
            Padding = new Thickness(12)
        };
        return new TabItem { Header = title, Content = text };
    }
}
