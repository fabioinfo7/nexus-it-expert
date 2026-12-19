using System.Net;
using System.Net.Sockets;

namespace Nexus.DesktopAgent.Services.Remote;

public sealed record RemoteEndpointProbeResult(
    string Target,
    IReadOnlyList<string> ResolvedAddresses,
    bool TcpReachable,
    int Port,
    string Message);

/// <summary>
/// Read-only reachability check for common Windows remote-management transports.
/// An open port is only a network hint; it does not prove authentication or access.
/// </summary>
public static class RemoteEndpointProbe
{
    public const int WinRmHttpsPort = 5986;
    public const int WinRmHttpPort = 5985;
    public const int RpcEndpointMapperPort = 135;

    public static async Task<RemoteEndpointProbeResult> CheckAsync(
        string target,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        var host = NormalizeAndValidateTarget(target);
        IPAddress[] addresses;
        try
        {
            addresses = IPAddress.TryParse(host, out var parsed)
                ? [parsed]
                : await Dns.GetHostAddressesAsync(host, cancellationToken);
        }
        catch (SocketException ex)
        {
            return new RemoteEndpointProbeResult(host, [], false, 0,
                $"Falha na resolução DNS: {ex.SocketErrorCode}.");
        }

        if (addresses.Length == 0)
            return new RemoteEndpointProbeResult(host, [], false, 0, "Nenhum endereço IP foi encontrado.");

        var ports = new[] { WinRmHttpsPort, WinRmHttpPort, RpcEndpointMapperPort };
        var perAttempt = timeout ?? TimeSpan.FromSeconds(2);
        foreach (var port in ports)
        {
            foreach (var address in addresses)
            {
                using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                deadline.CancelAfter(perAttempt);
                using var client = new TcpClient(address.AddressFamily);
                try
                {
                    await client.ConnectAsync(address, port, deadline.Token);
                    var message = port switch
                    {
                        WinRmHttpsPort => "WinRM HTTPS respondeu. A autenticação ainda precisa ser validada.",
                        WinRmHttpPort => "WinRM HTTP respondeu. A autenticação ainda precisa ser validada.",
                        _ => "O endpoint RPC respondeu. As portas RPC dinâmicas e as permissões WMI/DCOM ainda precisam ser validadas."
                    };
                    return new RemoteEndpointProbeResult(host,
                        addresses.Select(x => x.ToString()).ToArray(), true, port, message);
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { }
                catch (SocketException) { }
            }
        }

        return new RemoteEndpointProbeResult(host, addresses.Select(x => x.ToString()).ToArray(),
            false, 0, "Nenhuma porta de gerenciamento respondeu (WinRM HTTPS 5986, WinRM HTTP 5985 ou RPC 135). Verifique rota, firewall, serviço de gerenciamento remoto e permissões.");
    }

    public static string NormalizeAndValidateTarget(string? target)
    {
        var host = target?.Trim().TrimEnd('.');
        if (string.IsNullOrWhiteSpace(host) || host.Length > 253 ||
            host.Contains('/') || host.Contains('\\') || host.Contains('@') ||
            host.Any(char.IsWhiteSpace) || host.Contains("://", StringComparison.Ordinal))
            throw new ArgumentException("Informe um nome DNS, nome NetBIOS ou endereço IP válido, sem URL, caminho ou credenciais.");

        // IPAddress handles IPv4 and IPv6. For computer names, do not use Uri.CheckHostName:
        // its URI-oriented rules can reject valid single-label NetBIOS names used in AD/LANs.
        if (IPAddress.TryParse(host, out _))
            return host;

        var labels = host.Split('.');
        if (labels.Any(label =>
                label.Length is < 1 or > 63 ||
                label[0] == '-' || label[^1] == '-' ||
                label.Any(ch => !(char.IsAsciiLetterOrDigit(ch) || ch == '-'))))
            throw new ArgumentException("O destino informado não é um nome DNS/NetBIOS ou endereço IP válido.");

        return host;
    }
}
