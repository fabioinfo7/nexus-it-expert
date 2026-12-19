using System.Text.Json;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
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
    private readonly SecurityActionPolicyStore securityPolicy = new();
    private readonly ListBox computers = new();
    private readonly ListBox snapshots = new();
    private readonly ComboBox compareWith = new();
    private readonly StackPanel details = new();
    private readonly TextBlock feedback = new();
    private readonly TextBox search = new() { MinWidth = 150, Margin = new Thickness(0, 0, 0, 8), Padding = new Thickness(11), Background = B("#0C1429"), Foreground = Brushes.White, BorderBrush = B("#34436D") };
    private readonly ComboBox statusFilter = new() { MinWidth = 150, Margin = new Thickness(0, 0, 0, 8), Padding = new Thickness(6), Background = B("#0C1429"), Foreground = Brushes.White };
    private readonly TextBlock assetSummary = new() { Foreground = B("#D4DDF1"), Margin = new Thickness(0, 0, 0, 10), TextWrapping = TextWrapping.Wrap };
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
        Title = "AURIX AI • Central de computadores"; Width = 1240; Height = 820; MinWidth = 980; MinHeight = 640;
        WindowStartupLocation = WindowStartupLocation.CenterOwner; Background = B("#080D1B"); Icon = Application.Current.TryFindResource("AurixBrandIcon") as ImageSource;
        Build(); Reload();
    }

    private void Build()
    {
        var root = new Grid { Margin = new Thickness(28) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var heading = new StackPanel { Margin = new Thickness(0, 0, 0, 24) };
        heading.Children.Add(new TextBlock { Text = "CENTRAL DE COMPUTADORES", Foreground = B("#72EEFF"), FontSize = 10, FontWeight = FontWeights.Bold });
        heading.Children.Add(new TextBlock { Text = "Estações sob acompanhamento", FontSize = 28, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 6, 0, 4) });
        heading.Children.Add(new TextBlock { Text = "Cadastro, conectividade, inventário e histórico por estação.", Foreground = B("#AEBBD5") });
        root.Children.Add(heading);

        var body = new Grid(); body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(.9, GridUnitType.Star) }); body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });
        Grid.SetRow(body, 1); root.Children.Add(body);
        var left = new Border { Background = B("#111A32"), BorderBrush = B("#34436D"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(16), Padding = new Thickness(18), Margin = new Thickness(0, 0, 12, 0) };
        var leftPanel = new DockPanel(); var add = new Button { Content = "＋ Cadastrar computador", Padding = new Thickness(12, 9, 12, 9), Background = B("#6558D7"), Foreground = Brushes.White, BorderThickness = new Thickness(0), Margin = new Thickness(0, 0, 0, 10) };
        add.Click += AddComputer; DockPanel.SetDock(add, Dock.Top); leftPanel.Children.Add(add);
        var filters = new StackPanel();
        search.ToolTip = "Pesquisar por nome de exibição ou endereço";
        search.TextChanged += (_, _) => Reload(Target);
        filters.Children.Add(search);
        statusFilter.Items.Add("Todos os status");
        statusFilter.Items.Add("Online • porta de gerenciamento");
        statusFilter.Items.Add("Indisponível");
        statusFilter.Items.Add("Nunca verificado");
        statusFilter.SelectedIndex = 0;
        statusFilter.SelectionChanged += (_, _) => Reload(Target);
        filters.Children.Add(statusFilter);
        assetSummary.FontSize = 11;
        filters.Children.Add(assetSummary);
        DockPanel.SetDock(filters, Dock.Top); leftPanel.Children.Add(filters);
        var label = new TextBlock { Text = "ESTAÇÕES CADASTRADAS", Foreground = B("#72EEFF"), FontSize = 10, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 4, 0, 8) };
        DockPanel.SetDock(label, Dock.Top); leftPanel.Children.Add(label);
        computers.Background = B("#0C1429"); computers.Foreground = Brushes.White; computers.BorderBrush = B("#34436D"); computers.SelectionChanged += (_, _) => ShowDetails();
        leftPanel.Children.Add(computers); left.Child = leftPanel; body.Children.Add(left);

        var right = new Border { Background = B("#111A32"), BorderBrush = B("#34436D"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(16), Padding = new Thickness(22) };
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
        feedback.Text = "Selecione uma estação para ver detalhes."; feedback.Foreground = B("#AEBBD5"); feedback.TextWrapping = TextWrapping.Wrap; feedback.Margin = new Thickness(0, 0, 0, 12); panel.Children.Add(feedback);
        panel.Children.Add(Section("DETALHES DA ESTAÇÃO")); panel.Children.Add(details);
        panel.Children.Add(Section("HISTÓRICO DE INVENTÁRIOS"));
        snapshots.Background = B("#0C1429"); snapshots.Foreground = Brushes.White; snapshots.BorderBrush = B("#34436D"); snapshots.MaxHeight = 160;
        snapshots.SelectionChanged += (_, _) => { exportHtml.IsEnabled = snapshots.SelectedItem is ListBoxItem; exportJson.IsEnabled = snapshots.SelectedItem is ListBoxItem; };
        panel.Children.Add(snapshots);
        var compareRow = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
        compareWith.MinWidth = 190; compareWith.Background = B("#0C1429"); compareWith.Foreground = Brushes.White; compareWith.BorderBrush = B("#34436D");
        StyleAction(compare); compare.Click += (_, _) => CompareSnapshot();
        DockPanel.SetDock(compare, Dock.Right); compareRow.Children.Add(compare); compareRow.Children.Add(compareWith); panel.Children.Add(compareRow);
        exportHtml.IsEnabled = false; exportJson.IsEnabled = false;
        scroll.Content = panel; right.Child = scroll; Grid.SetColumn(right, 1); body.Children.Add(right);
        var foot = new TextBlock { Text = "Aceita hostname, nome NetBIOS ou IP. A AURIX tenta WinRM HTTPS (5986), WinRM HTTP (5985) e WMI/DCOM (RPC 135 + portas dinâmicas). Para IP ou grupo de trabalho, credenciais e configurações adicionais podem ser necessárias. Porta acessível não comprova autenticação nem permissão.", Foreground = B("#8999BA"), FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 14, 0, 0) };
        Grid.SetRow(foot, 2); root.Children.Add(foot); Content = root;
    }

    private void StyleAction(Button b) { b.Margin = new Thickness(0, 0, 8, 8); b.Padding = new Thickness(11, 8, 11, 8); b.Background = B("#1B2940"); b.Foreground = Brushes.White; b.BorderBrush = B("#3B4B76"); }
    private static TextBlock Section(string text) => new() { Text = text, Foreground = B("#72EEFF"), FontSize = 10, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 8, 0, 8) };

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
            if (filter == "Online • porta de gerenciamento" && status?.TcpReachable != true) continue;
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
        var w = new Window { Title = "Cadastrar estação", Owner = this, Width = 480, Height = 270, WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize, Background = B("#111A32") };
        var p = new StackPanel { Margin = new Thickness(20) }; p.Children.Add(new TextBlock { Text = "Nome DNS/NetBIOS ou endereço IP", Foreground = Brushes.White, Margin = new Thickness(0, 0, 0, 8) });
        var input = new TextBox { Background = B("#0C1429"), Foreground = Brushes.White, BorderBrush = B("#3B4B76"), Padding = new Thickness(10) }; p.Children.Add(input);
        p.Children.Add(new TextBlock { Text = "Aceita hostname, nome NetBIOS ou IP. A AURIX tenta WinRM HTTPS, WinRM HTTP e WMI/DCOM; o firewall e as permissões da estação precisam permitir o método escolhido. Em cada consulta você pode usar a conta atual ou informar credenciais alternativas. A senha é usada apenas naquela consulta e não é salva.", Foreground = B("#AEBBD5"), FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) });
        var save = new Button { Content = "Cadastrar", Margin = new Thickness(0, 14, 0, 0), Padding = new Thickness(12, 8, 12, 8), Background = B("#6558D7"), Foreground = Brushes.White };
        save.Click += (_, _) => { try { registry.Register(input.Text); w.DialogResult = true; w.Close(); } catch (Exception ex) { MessageBox.Show(w, ex.Message, "AURIX", MessageBoxButton.OK, MessageBoxImage.Warning); } };
        p.Children.Add(save); w.Content = p; if (w.ShowDialog() == true) Reload(input.Text.Trim().TrimEnd('.'));
    }

    private async Task CheckSelectedAsync()
    {
        if (Target is not string t) return; check.IsEnabled = false; feedback.Text = $"Verificando {t}…";
        try { var r = await RemoteEndpointProbe.CheckAsync(t, TimeSpan.FromSeconds(4)); statuses.Save(t, r.TcpReachable, r.Message); Reload(t); feedback.Text = $"{t}: {(r.TcpReachable ? $"ONLINE • porta {r.Port} acessível" : "OFFLINE/INDISPONÍVEL")}\n{r.Message}"; feedback.Foreground = B(r.TcpReachable ? "#51E6B4" : "#FFC56E"); }
        catch (Exception ex) { statuses.Save(t, false, ex.Message); Reload(t); feedback.Text = ex.Message; feedback.Foreground = B("#FFC56E"); } finally { check.IsEnabled = true; }
    }

    private async Task CheckAllAsync()
    {
        var items = registry.GetAll(); check.IsEnabled = false; var up = 0; var down = 0;
        foreach (var c in items) { feedback.Text = $"Verificando {c.Target}…"; try { var probe = await RemoteEndpointProbe.CheckAsync(c.Target, TimeSpan.FromSeconds(4)); statuses.Save(c.Target, probe.TcpReachable, probe.Message); if (probe.TcpReachable) up++; else down++; } catch (Exception ex) { statuses.Save(c.Target, false, ex.Message); down++; } }
        Reload(Target); feedback.Text = $"Verificação concluída • {up} com porta de gerenciamento acessível • {down} indisponível(is)."; check.IsEnabled = true;
    }

    private async Task CollectAsync()
    {
        if (Target is not string t) return;
        if (!securityPolicy.IsAuthorized("remote_inventory_read"))
        {
            MessageBox.Show(this, "A coleta de inventário remoto está como Não autorizado na Central de Segurança.", "AURIX • Ação bloqueada", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (!TryPromptRemoteCredential(out var credential)) return;
        using (credential)
        {
            collect.IsEnabled = false;
            feedback.Text = $"Coletando inventário remoto de {t} • somente leitura…";
            try
            {
                var result = await RemoteInventoryClient.CollectAsync(t, credential: credential);
                var services = GetArrayCount(result.Inventory, "Services");
                var processes = GetArrayCount(result.Inventory, "Processes");
                remoteAudit.Record(t, "remote_inventory_read", true, services, processes);
                var path = history.Save(result);
                var method = result.Inventory.TryGetProperty("ConnectionMethod", out var methodValue) ? methodValue.GetString() : "método não informado";
                feedback.Text = $"Inventário concluído e auditado • {method} • {services} serviços • {processes} processos • salvo em {System.IO.Path.GetFileName(path)}";
                feedback.Foreground = B("#51E6B4"); Reload(t); ShowDetails();
            }
            catch (Exception ex)
            {
                try
                {
                    remoteAudit.Record(t, "remote_inventory_read", false,
                        failureCode: ex is TimeoutException ? "timeout" : ex is UnauthorizedAccessException ? "access_denied" : ex is System.ComponentModel.Win32Exception ? "process_start_failed" : "query_failed");
                    feedback.Text = $"Falha no inventário remoto: {ex.Message} • tentativa registrada na auditoria.";
                }
                catch (Exception auditError) { feedback.Text = $"Falha no inventário e na auditoria: {auditError.GetType().Name}."; }
                feedback.Foreground = B("#FFC56E");
            }
            finally { collect.IsEnabled = true; }
        }
    }

    private async Task ShowRemoteDetailsAsync()
    {
        if (Target is not string t) return;
        if (!securityPolicy.IsAuthorized("remote_details_read"))
        {
            MessageBox.Show(this, "A consulta de serviços e processos remotos está como Não autorizado na Central de Segurança.", "AURIX • Ação bloqueada", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (!TryPromptRemoteCredential(out var credential)) return;
        using (credential)
        {
        detailsRemote.IsEnabled = false;
        feedback.Text = $"Consultando serviços e processos de {t} (somente leitura)…";
        try
        {
            var result = await RemoteSystemDetailsClient.CollectAsync(t, credential: credential);
            remoteAudit.Record(t, "remote_services_processes_read", true,
                result.Services.GetArrayLength(), result.Processes.GetArrayLength());
            var window = new RemoteSystemDetailsWindow(t, result, credential, securityPolicy, new SecurityAuditStore()) { Owner = this };
            window.ShowDialog();
            feedback.Text = $"Consulta concluída e auditada para {t} • {result.ConnectionMethod}. Nenhuma alteração foi realizada.";
            feedback.Foreground = B("#51E6B4");
        }
        catch (Exception ex)
        {
            try
            {
                remoteAudit.Record(t, "remote_services_processes_read", false,
                    failureCode: ex is TimeoutException ? "timeout" :
                        ex is UnauthorizedAccessException ? "access_denied" :
                        ex is System.ComponentModel.Win32Exception ? "process_start_failed" : "query_failed");
            }
            catch (Exception auditError)
            {
                feedback.Text = $"Falha na consulta e na gravação da auditoria: {auditError.GetType().Name}.";
                feedback.Foreground = B("#FFC56E");
                return;
            }
            feedback.Text = $"Falha na consulta detalhada: {ex.Message}";
            feedback.Foreground = B("#FFC56E");
        }
        finally { detailsRemote.IsEnabled = true; }
        }
    }

    private static int GetArrayCount(JsonElement root, string property) =>
        root.ValueKind == JsonValueKind.Object && root.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.Array ? value.GetArrayLength() : 0;

    private bool TryPromptRemoteCredential(out RemoteConnectionCredential? credential)
    {
        credential = null;
        var info = new NativeCredUi.CredUiInfo
        {
            Size = Marshal.SizeOf<NativeCredUi.CredUiInfo>(),
            Parent = new System.Windows.Interop.WindowInteropHelper(this).Handle,
            Message = $"Informe as credenciais autorizadas para acessar {Target ?? "o computador remoto"}.",
            Caption = "Autenticação remota • AURIX",
            Banner = IntPtr.Zero
        };
        var username = new StringBuilder(513);
        username.Append($"{Environment.UserDomainName}\\{Environment.UserName}");
        var password = new StringBuilder(256);
        var save = false;
        const uint flags = 0x00000080 | 0x00000002; // ALWAYS_SHOW_UI | DO_NOT_PERSIST — prompt de credenciais Windows, sem modo genérico
        var result = NativeCredUi.CredUIPromptForCredentials(
            ref info, $"AURIX-REMOTE-{Target}", IntPtr.Zero, 0,
            username, username.Capacity, password, password.Capacity, ref save, flags);

        if (result == 1223)
        {
            Clear(password);
            return false;
        }
        if (result != 0)
        {
            Clear(password);
            MessageBox.Show(this, $"O Windows não conseguiu abrir a autenticação. Código: {result}.",
                "AURIX • Autenticação", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        try
        {
            if (string.IsNullOrWhiteSpace(username.ToString()) || password.Length == 0)
            {
                MessageBox.Show(this, "Informe usuário e senha para continuar.", "AURIX",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }

            using var secure = new SecureString();
            foreach (var character in password.ToString()) secure.AppendChar(character);
            secure.MakeReadOnly();
            credential = new RemoteConnectionCredential(username.ToString(), secure);
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "AURIX • Autenticação",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
        finally
        {
            Clear(password);
            username.Clear();
        }
    }

    private static void Clear(StringBuilder value)
    {
        for (var i = 0; i < value.Length; i++) value[i] = '\0';
        value.Clear();
    }

    private static class NativeCredUi
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        internal struct CredUiInfo
        {
            public int Size;
            public IntPtr Parent;
            [MarshalAs(UnmanagedType.LPWStr)] public string Message;
            [MarshalAs(UnmanagedType.LPWStr)] public string Caption;
            public IntPtr Banner;
        }

        [DllImport("credui.dll", EntryPoint = "CredUIPromptForCredentialsW",
            CharSet = CharSet.Unicode, ExactSpelling = true)]
        internal static extern uint CredUIPromptForCredentials(
            ref CredUiInfo info, string target, IntPtr context, int authError,
            StringBuilder userName, int userNameMax, StringBuilder password,
            int passwordMax, [MarshalAs(UnmanagedType.Bool)] ref bool save,
            uint flags);
    }

    private void RemoveSelected()
    {
        if (Target is not string t) return;
        if (MessageBox.Show(this, $"Remover {t} da lista? O histórico será preservado.", "AURIX", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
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
            AddDetail("Conectividade de gerenciamento", status.TcpReachable ? "Porta de gerenciamento acessível" : "Indisponível");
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
        AddDetail("Eventos críticos, erros e avisos (7 dias)", Count(d, "RecentEvents").ToString("N0"));
        if (d.TryGetProperty("RecentEvents", out var recentEvents) && recentEvents.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in recentEvents.EnumerateArray().Take(5))
            {
                var timestamp = item.TryGetProperty("TimeCreated", out var time) ? time.ToString() : "Data desconhecida";
                var provider = item.TryGetProperty("ProviderName", out var source) ? source.ToString() : "Origem desconhecida";
                var eventId = item.TryGetProperty("Id", out var id) ? id.ToString() : "—";
                var level = item.TryGetProperty("LevelDisplayName", out var severity) ? severity.ToString() : "Nível desconhecido";
                var message = item.TryGetProperty("Message", out var body) ? body.ToString() : string.Empty;
                if (message.Length > 260) message = message[..260] + "…";
                AddDetail($"Evento {eventId} • {level} • {provider} • {timestamp}", message);
            }
        }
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
        feedback.Foreground = B("#D4DDF1");
    }

    private void ExportSelected(string format)
    {
        if (snapshots.SelectedItem is not ListBoxItem { Tag: RemoteInventoryResult selected }) return;
        var dialog = new SaveFileDialog
        {
            Title = "Exportar inventário remoto",
            Filter = format == "html" ? "Relatório HTML (*.html)|*.html" : "Arquivo JSON (*.json)|*.json",
            FileName = $"AURIX-{SafeFileName(selected.Target)}-{selected.CollectedAt:yyyyMMdd-HHmmss}.{format}",
            AddExtension = true,
            OverwritePrompt = true
        };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            var path = RemoteInventoryReportExporter.Export(selected, dialog.FileName, format);
            feedback.Text = $"Relatório exportado: {path}";
            feedback.Foreground = B("#51E6B4");
        }
        catch (Exception ex)
        {
            feedback.Text = $"Falha ao exportar: {ex.Message}";
            feedback.Foreground = B("#FFC56E");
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
        row.Children.Add(new TextBlock { Text = label, Foreground = B("#AEBBD5"), FontSize = 12 });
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
    private static readonly SolidColorBrush Surface = Brush("#0C1429");
    private static readonly SolidColorBrush Border = Brush("#34436D");
    private static readonly SolidColorBrush Muted = Brush("#AEBBD5");
    private static readonly SolidColorBrush Accent = Brush("#72EEFF");
    private static readonly SolidColorBrush ForegroundText = Brush("#D5E2F2");

    private readonly List<RemoteServiceRow> allServices;
    private readonly List<RemoteProcessRow> allProcesses;
    private readonly DataGrid servicesGrid = CreateGrid();
    private readonly DataGrid processesGrid = CreateGrid();
    private readonly TextBox serviceSearch = CreateSearchBox("Pesquisar serviço, nome ou estado...");
    private readonly TextBox processSearch = CreateSearchBox("Pesquisar processo ou PID...");
    private readonly ComboBox serviceState = CreateFilter(new[] { "Todos os estados", "Em execução", "Parados", "Pausados" });
    private readonly TextBlock serviceSummary = CreateSummary();
    private readonly TextBlock processSummary = CreateSummary();
    private readonly RemoteConnectionCredential? credential;
    private readonly SecurityActionPolicyStore securityPolicy;
    private readonly SecurityAuditStore securityAudit;
    private readonly string target;

    public RemoteSystemDetailsWindow(string target, RemoteSystemDetailsResult result, RemoteConnectionCredential? credential, SecurityActionPolicyStore securityPolicy, SecurityAuditStore securityAudit)
    {
        this.target = target; this.credential = credential; this.securityPolicy = securityPolicy; this.securityAudit = securityAudit;
        Title = $"AURIX • Serviços e processos • {target}";
        Width = 1180; Height = 780; MinWidth = 850; MinHeight = 580;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Brush("#080D1B");

        allServices = result.Services.EnumerateArray().Select(RemoteServiceRow.From).ToList();
        allProcesses = result.Processes.EnumerateArray().Select(RemoteProcessRow.From).ToList();

        var root = new DockPanel { Margin = new Thickness(20) };
        var header = new StackPanel { Margin = new Thickness(0, 0, 0, 16) };
        header.Children.Add(new TextBlock
        {
            Text = "CONSULTA REMOTA  /  AÇÕES COM CONFIRMAÇÃO",
            Foreground = Accent, FontSize = 10, FontWeight = FontWeights.Bold
        });
        header.Children.Add(new TextBlock
        {
            Text = target, Foreground = Brushes.White, FontSize = 23,
            FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 5, 0, 4)
        });
        header.Children.Add(new TextBlock
        {
            Text = $"Coletado em {result.CollectedAt.ToLocalTime():dd/MM/yyyy HH:mm:ss}   •   {allServices.Count:N0} serviços   •   {allProcesses.Count:N0} processos",
            Foreground = Muted, FontSize = 12
        });
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);

        var footer = new TextBlock
        {
            Text = "Dados coletados no momento da consulta. CPU representa o tempo acumulado do processo, não percentual em tempo real. Nenhuma alteração foi realizada no computador remoto.",
            Foreground = Muted, FontSize = 11, TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 12, 0, 0)
        };
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);

        var tabs = new TabControl { Background = Brush("#111A32"), BorderBrush = Border };
        tabs.Items.Add(BuildServicesTab());
        tabs.Items.Add(BuildProcessesTab());
        root.Children.Add(tabs);
        Content = root;

        ApplyServiceFilter();
        ApplyProcessFilter();
    }

    private TabItem BuildServicesTab()
    {
        ConfigureGrid(servicesGrid);
        AddColumn(servicesGrid, "Nome do serviço", "Name", 190);
        AddColumn(servicesGrid, "Nome de exibição", "DisplayName", 260);
        AddColumn(servicesGrid, "Estado", "State", 110);
        AddColumn(servicesGrid, "Inicialização", "StartMode", 120);
        AddColumn(servicesGrid, "PID", "ProcessId", 75);
        AddColumn(servicesGrid, "Código de saída", "ExitCode", 110);

        var panel = new DockPanel { Margin = new Thickness(12) };
        var toolbar = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
        toolbar.Children.Add(new TextBlock
        {
            Text = "SERVIÇOS DO WINDOWS", Foreground = Accent,
            FontSize = 10, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 8)
        });
        serviceSearch.TextChanged += (_, _) => ApplyServiceFilter();
        serviceState.SelectedIndex = 0;
        serviceState.SelectionChanged += (_, _) => ApplyServiceFilter();
        var filters = new DockPanel();
        filters.LastChildFill = true;
        serviceState.Width = 165;
        DockPanel.SetDock(serviceState, Dock.Right);
        filters.Children.Add(serviceState);
        filters.Children.Add(serviceSearch);
        toolbar.Children.Add(filters);
        serviceSummary.Margin = new Thickness(0, 8, 0, 0);
        toolbar.Children.Add(serviceSummary);
        var serviceActions = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
        foreach (var item in new[] { ("Iniciar serviço", "start_service"), ("Parar serviço", "stop_service"), ("Reiniciar serviço", "restart_service") })
        {
            var button = new Button { Content = item.Item1, Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(10, 7, 10, 7) };
            button.Click += async (_, _) => await ExecuteSelectedServiceAsync(item.Item2);
            serviceActions.Children.Add(button);
        }
        toolbar.Children.Add(serviceActions);
        DockPanel.SetDock(toolbar, Dock.Top);
        panel.Children.Add(toolbar);
        panel.Children.Add(servicesGrid);
        return new TabItem { Header = $"  SERVIÇOS  ({allServices.Count:N0})  ", Content = panel };
    }

    private TabItem BuildProcessesTab()
    {
        ConfigureGrid(processesGrid);
        AddColumn(processesGrid, "Processo", "ProcessName", 220);
        AddColumn(processesGrid, "PID", "Id", 80);
        AddColumn(processesGrid, "CPU acumulada", "CpuTime", 125);
        AddColumn(processesGrid, "Memória", "Memory", 125);
        AddColumn(processesGrid, "Handles", "Handles", 90);
        AddColumn(processesGrid, "Threads", "ThreadCount", 90);

        var panel = new DockPanel { Margin = new Thickness(12) };
        var toolbar = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
        toolbar.Children.Add(new TextBlock
        {
            Text = "PROCESSOS EM EXECUÇÃO", Foreground = Accent,
            FontSize = 10, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 8)
        });
        processSearch.TextChanged += (_, _) => ApplyProcessFilter();
        toolbar.Children.Add(processSearch);
        processSummary.Margin = new Thickness(0, 8, 0, 0);
        toolbar.Children.Add(processSummary);
        var terminate = new Button { Content = "Encerrar processo selecionado (forçado)", Margin = new Thickness(0, 10, 0, 0), Padding = new Thickness(10, 7, 10, 7) };
        terminate.Click += async (_, _) => await TerminateSelectedProcessAsync();
        toolbar.Children.Add(terminate);
        DockPanel.SetDock(toolbar, Dock.Top);
        panel.Children.Add(toolbar);
        panel.Children.Add(processesGrid);
        return new TabItem { Header = $"  PROCESSOS  ({allProcesses.Count:N0})  ", Content = panel };
    }

    private async Task ExecuteSelectedServiceAsync(string operation)
    {
        if (!securityPolicy.IsAuthorized("remote_service_control")) { MessageBox.Show(this, "Controle de serviços remotos não está autorizado."); return; }
        if (servicesGrid.SelectedItem is not RemoteServiceRow selected) { MessageBox.Show(this, "Selecione um serviço."); return; }
        var verb = operation switch { "start_service" => "INICIAR", "stop_service" => "PARAR", _ => "REINICIAR" };
        if (MessageBox.Show(this, verb + " o serviço " + selected.DisplayName + " (" + selected.Name + ") em " + target + "?\n\nA ação será registrada na auditoria.", "Confirmar ação remota", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        await RunRemoteActionAsync(operation, selected.Name, "remote_service_control", verb + " serviço " + selected.Name);
    }

    private async Task TerminateSelectedProcessAsync()
    {
        if (!securityPolicy.IsAuthorized("remote_process_control")) { MessageBox.Show(this, "Controle de processos remotos não está autorizado."); return; }
        if (processesGrid.SelectedItem is not RemoteProcessRow selected) { MessageBox.Show(this, "Selecione um processo."); return; }
        if (MessageBox.Show(this, "ENCERRAR FORÇADAMENTE " + selected.ProcessName + " (PID " + selected.Id + ") em " + target + "?\n\nIsso pode causar perda de dados.", "Confirmar encerramento remoto", MessageBoxButton.YesNo, MessageBoxImage.Stop) != MessageBoxResult.Yes) return;
        await RunRemoteActionAsync("kill_process", selected.Id.ToString(System.Globalization.CultureInfo.InvariantCulture), "remote_process_control", "Encerrar processo " + selected.ProcessName + " PID " + selected.Id);
    }

    private async Task RunRemoteActionAsync(string operation, string identifier, string policyId, string title)
    {
        try
        {
            IsEnabled = false;
            var result = await RemoteActionClient.ExecuteAsync(target, operation, identifier, credential);
            securityAudit.RecordExecution(policyId, title, target, result, true);
            MessageBox.Show(this, "Operação concluída em " + target + ".\n" + result, "AURIX • Ação remota", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            try { securityAudit.RecordExecution(policyId, title, target, ex.Message, false); } catch { }
            MessageBox.Show(this, ex.Message, "AURIX • Falha na ação remota", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally { IsEnabled = true; }
    }
    private void ApplyServiceFilter()
    {
        var query = serviceSearch.Text.Trim();
        var state = serviceState.SelectedItem?.ToString() ?? "Todos os estados";
        var filtered = allServices.Where(item =>
            (query.Length == 0 ||
             item.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
             item.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
             item.State.Contains(query, StringComparison.OrdinalIgnoreCase)) &&
            (state == "Todos os estados" ||
             state == "Em execução" && item.State.Equals("Running", StringComparison.OrdinalIgnoreCase) ||
             state == "Parados" && item.State.Equals("Stopped", StringComparison.OrdinalIgnoreCase) ||
             state == "Pausados" && item.State.Equals("Paused", StringComparison.OrdinalIgnoreCase)))
            .OrderBy(item => item.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
        servicesGrid.ItemsSource = filtered;
        var running = allServices.Count(x => x.State.Equals("Running", StringComparison.OrdinalIgnoreCase));
        var stopped = allServices.Count(x => x.State.Equals("Stopped", StringComparison.OrdinalIgnoreCase));
        serviceSummary.Text = $"EXIBINDO {filtered.Count:N0} DE {allServices.Count:N0}   •   EM EXECUÇÃO {running:N0}   •   PARADOS {stopped:N0}";
    }

    private void ApplyProcessFilter()
    {
        var query = processSearch.Text.Trim();
        var filtered = allProcesses.Where(item =>
            query.Length == 0 ||
            item.ProcessName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            item.Id.ToString().Contains(query, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(item => item.WorkingSetBytes)
            .ToList();
        processesGrid.ItemsSource = filtered;
        var memory = allProcesses.Sum(x => (double)x.WorkingSetBytes);
        processSummary.Text = $"EXIBINDO {filtered.Count:N0} DE {allProcesses.Count:N0}   •   MEMÓRIA SOMADA DOS PROCESSOS LISTADOS: {FormatBytes((long)memory)}";
    }

    private static DataGrid CreateGrid() => new()
    {
        Margin = new Thickness(0, 8, 0, 0),
        MinHeight = 260
    };

    private static void ConfigureGrid(DataGrid grid)
    {
        grid.AutoGenerateColumns = false;
        grid.IsReadOnly = true;
        grid.CanUserAddRows = false;
        grid.CanUserDeleteRows = false;
        grid.CanUserReorderColumns = true;
        grid.CanUserResizeColumns = true;
        grid.CanUserSortColumns = true;
        grid.SelectionMode = DataGridSelectionMode.Single;
        grid.SelectionUnit = DataGridSelectionUnit.FullRow;
        grid.GridLinesVisibility = DataGridGridLinesVisibility.Horizontal;
        grid.HeadersVisibility = DataGridHeadersVisibility.Column;
        grid.RowHeaderWidth = 0;
        grid.Background = Surface;
        grid.Foreground = ForegroundText;
        grid.BorderBrush = Border;
        grid.HorizontalGridLinesBrush = Border;
        grid.VerticalGridLinesBrush = Border;
        grid.ColumnHeaderHeight = 38;
        grid.RowHeight = 32;
        grid.FontSize = 12;
    }

    private static void AddColumn(DataGrid grid, string header, string path, double width)
    {
        grid.Columns.Add(new DataGridTextColumn
        {
            Header = header,
            Binding = new System.Windows.Data.Binding(path),
            Width = new DataGridLength(width),
            IsReadOnly = true
        });
    }

    private static TextBox CreateSearchBox(string placeholder)
    {
        return new TextBox
        {
            Text = "", ToolTip = placeholder, MinWidth = 220,
            Padding = new Thickness(10, 8, 10, 8),
            Background = Surface, Foreground = Brushes.White,
            BorderBrush = Border, Margin = new Thickness(0, 0, 8, 0),
            VerticalContentAlignment = VerticalAlignment.Center
        };
    }

    private static ComboBox CreateFilter(IEnumerable<string> options)
    {
        var combo = new ComboBox
        {
            Background = Surface, Foreground = Brushes.White,
            BorderBrush = Border, Padding = new Thickness(7),
            Margin = new Thickness(0, 0, 0, 0)
        };
        foreach (var option in options) combo.Items.Add(option);
        return combo;
    }

    private static TextBlock CreateSummary() => new()
    {
        Foreground = Muted, FontSize = 10, FontWeight = FontWeights.SemiBold
    };

    private static SolidColorBrush Brush(string color) =>
        new((Color)ColorConverter.ConvertFromString(color)!);

    private static string FormatBytes(long bytes)
    {
        if (bytes < 0) return "—";
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double value = bytes;
        var unit = 0;
        while (value >= 1024 && unit < units.Length - 1) { value /= 1024; unit++; }
        return $"{value:N1} {units[unit]}";
    }

    private sealed record RemoteServiceRow(
        string Name, string DisplayName, string State, string StartMode, int ProcessId, uint ExitCode)
    {
        public static RemoteServiceRow From(JsonElement value) => new(
            GetString(value, "Name"), GetString(value, "DisplayName"),
            GetString(value, "State"), GetString(value, "StartMode"),
            GetInt(value, "ProcessId"), GetUInt(value, "ExitCode"));
    }

    private sealed record RemoteProcessRow(
        string ProcessName, int Id, string CpuTime, string Memory,
        int Handles, int ThreadCount, long WorkingSetBytes)
    {
        public static RemoteProcessRow From(JsonElement value)
        {
            var cpu = value.TryGetProperty("CPU", out var cpuValue) &&
                      cpuValue.ValueKind == JsonValueKind.Number &&
                      cpuValue.TryGetDouble(out var seconds)
                ? TimeSpan.FromSeconds(Math.Max(0, seconds)).ToString(@"d\.hh\:mm\:ss")
                : "—";
            var memory = GetLong(value, "WorkingSet64");
            return new RemoteProcessRow(
                GetString(value, "ProcessName"), GetInt(value, "Id"), cpu,
                FormatBytes(memory), GetInt(value, "Handles"),
                GetInt(value, "ThreadCount"), memory);
        }
    }

    private static string GetString(JsonElement value, string name) =>
        value.TryGetProperty(name, out var item) && item.ValueKind != JsonValueKind.Null
            ? item.ToString() : "—";

    private static int GetInt(JsonElement value, string name) =>
        value.TryGetProperty(name, out var item) && item.TryGetInt32(out var number) ? number : 0;

    private static uint GetUInt(JsonElement value, string name) =>
        value.TryGetProperty(name, out var item) && item.TryGetUInt32(out var number) ? number : 0;

    private static long GetLong(JsonElement value, string name) =>
        value.TryGetProperty(name, out var item) && item.TryGetInt64(out var number) ? number : 0;
}
