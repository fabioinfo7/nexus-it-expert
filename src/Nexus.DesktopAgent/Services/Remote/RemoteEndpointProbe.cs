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
/// Performs a narrow, read-only reachability check for WinRM over HTTPS.
/// It does not authenticate, enumerate remote hosts, or execute remote commands.
/// </summary>
public static class RemoteEndpointProbe
{
    public const int WinRmHttpsPort = 5986;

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
            return new RemoteEndpointProbeResult(host, [], false, WinRmHttpsPort,
                $"Falha na resolução DNS: {ex.SocketErrorCode}.");
        }

        if (addresses.Length == 0)
            return new RemoteEndpointProbeResult(host, [], false, WinRmHttpsPort, "Nenhum endereço IP foi encontrado.");

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout ?? TimeSpan.FromSeconds(2));
        foreach (var address in addresses)
        {
            using var client = new TcpClient(address.AddressFamily);
            try
            {
                await client.ConnectAsync(address, WinRmHttpsPort, deadline.Token);
                return new RemoteEndpointProbeResult(host, addresses.Select(x => x.ToString()).ToArray(),
                    true, WinRmHttpsPort, "A porta TCP está acessível. Autenticação e permissões ainda não foram verificadas.");
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (SocketException) { }
        }

        return new RemoteEndpointProbeResult(host, addresses.Select(x => x.ToString()).ToArray(),
            false, WinRmHttpsPort, "Não foi possível conectar à porta TCP 5986 dentro do prazo. Verifique rota, firewall e listener WinRM HTTPS.");
    }

    public static string NormalizeAndValidateTarget(string? target)
    {
        var host = target?.Trim();
        if (string.IsNullOrWhiteSpace(host) || host.Length > 253 ||
            host.Contains('/') || host.Contains('\\') || host.Contains('@') ||
            host.Any(char.IsWhiteSpace))
            throw new ArgumentException("Informe um nome DNS, nome NetBIOS ou endereço IP válido, sem URL, caminho ou credenciais.");

        if (!IPAddress.TryParse(host, out _) &&
            Uri.CheckHostName(host) != UriHostNameType.Dns)
            throw new ArgumentException("O destino informado não é um nome DNS/NetBIOS ou endereço IP válido.");

        return host;
    }
}
