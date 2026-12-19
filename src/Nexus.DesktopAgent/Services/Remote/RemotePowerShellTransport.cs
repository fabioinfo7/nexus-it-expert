namespace Nexus.DesktopAgent.Services.Remote;

/// <summary>
/// Builds a read-only remote query using the same WinRM/Negotiate flow validated by the manual PowerShell script,
/// then falls back to HTTPS and WMI/DCOM.
/// </summary>
internal static class RemotePowerShellTransport
{
    public static string BuildReadOnlyScript(
        string target,
        bool useAlternateCredential,
        string winRmQuery,
        string dcomQuery,
        int jsonDepth)
    {
        var host = RemoteEndpointProbe.NormalizeAndValidateTarget(target).Replace("'", "''");
        if (jsonDepth is < 2 or > 12) throw new ArgumentOutOfRangeException(nameof(jsonDepth));

        return """
            $ErrorActionPreference = 'Stop'
            $ProgressPreference = 'SilentlyContinue'
            [Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)
            $target = '__AURIX_TARGET__'
            $session = $null
            $cimSession = $null
            $credential = $null
            $securePassword = $null
            $transport = $null
            $data = $null
            $connectionFailures = New-Object System.Collections.Generic.List[string]
            try {
                if (__AURIX_USE_CREDENTIAL__) {
                    $encodedUser = [Console]::In.ReadLine()
                    $encodedPassword = [Console]::In.ReadLine()
                    if ([string]::IsNullOrWhiteSpace($encodedUser) -or [string]::IsNullOrWhiteSpace($encodedPassword)) {
                        throw 'Credenciais alternativas não foram recebidas.'
                    }
                    $user = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($encodedUser))
                    $plainPassword = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($encodedPassword))
                    $securePassword = ConvertTo-SecureString -String $plainPassword -AsPlainText -Force
                    $credential = [PSCredential]::new($user, $securePassword)
                    $plainPassword = $null; $user = $null; $encodedUser = $null; $encodedPassword = $null
                }

                # Com credenciais explícitas, reproduz exatamente o fluxo do script PowerShell validado:
                # Invoke-Command -ComputerName -Credential -Authentication Negotiate.
                # Não tenta outros transportes silenciosamente: isso mascara falhas de autenticação
                # e pode consumir todo o timeout antes de apresentar o erro real.
                if ($credential) {
                    try {
                        $invoke = @{
                            ComputerName = $target
                            Authentication = 'Negotiate'
                            ArgumentList = @($target)
                            ErrorAction = 'Stop'
                            ScriptBlock = {
                                param($target)
            __AURIX_WINRM_QUERY__
                            }
                            Credential = $credential
                        }
                        $data = Invoke-Command @invoke
                        $transport = 'WinRM-HTTP-Negotiate'
                    } catch {
                        throw ('Falha na autenticação/execução WinRM HTTP com as credenciais informadas. ' + $_.Exception.Message)
                    }
                }
                else {
                    # Sem credenciais explícitas, usa a identidade Windows atual e mantém
                    # os transportes alternativos como fallback controlado.
                    try {
                        $invoke = @{
                            ComputerName = $target
                            Authentication = 'Negotiate'
                            ArgumentList = @($target)
                            ErrorAction = 'Stop'
                            ScriptBlock = {
                                param($target)
            __AURIX_WINRM_QUERY__
                            }
                        }
                        $data = Invoke-Command @invoke
                        $transport = 'WinRM-HTTP-Negotiate'
                    } catch {
                        $connectionFailures.Add('WinRM HTTP/Negotiate: ' + $_.Exception.Message)
                    }

                    if ($null -eq $data) {
                        try {
                            $invoke = @{
                                ComputerName = $target
                                UseSSL = $true
                                Authentication = 'Negotiate'
                                ArgumentList = @($target)
                                ErrorAction = 'Stop'
                                ScriptBlock = {
                                    param($target)
            __AURIX_WINRM_QUERY__
                                }
                            }
                            $data = Invoke-Command @invoke
                            $transport = 'WinRM-HTTPS'
                        } catch {
                            $connectionFailures.Add('WinRM HTTPS: ' + $_.Exception.Message)
                        }
                    }

                    if ($null -eq $data) {
                        $connectionFailures.Add('WinRM indisponível; tentando WMI/DCOM.')
                    }

                    if ($null -eq $data) {
                        try {
                            $dcomOptions = New-CimSessionOption -Protocol Dcom
                            $cimSession = New-CimSession -ComputerName $target -SessionOption $dcomOptions -ErrorAction Stop
                        } catch {
                            $connectionFailures.Add('WMI/DCOM: ' + $_.Exception.Message)
                            throw ('Não foi possível abrir uma sessão remota. ' + ($connectionFailures -join ' | '))
                        }
                        $transport = 'WMI-DCOM'
                        $data = & {
                            param($cimSession, $target)
            __AURIX_DCOM_QUERY__
                        } $cimSession $target
                    }
                }

                if ($null -eq $data) { throw 'O computador remoto não retornou dados.' }
                $data | Add-Member -NotePropertyName ConnectionMethod -NotePropertyValue $transport -Force
                $data | ConvertTo-Json -Depth __AURIX_JSON_DEPTH__ -Compress
            }
            catch {
                [Console]::Error.WriteLine('AURIX_REMOTE: ' + $_.Exception.Message)
                exit 23
            }
            finally {
                if ($session) { Remove-PSSession -Session $session -ErrorAction SilentlyContinue }
                if ($cimSession) { Remove-CimSession -CimSession $cimSession -ErrorAction SilentlyContinue }
                if ($securePassword) { $securePassword.Dispose() }
                $credential = $null
                $securePassword = $null
            }
            """
            .Replace("__AURIX_TARGET__", host, StringComparison.Ordinal)
            .Replace("__AURIX_USE_CREDENTIAL__", useAlternateCredential ? "$true" : "$false", StringComparison.Ordinal)
            .Replace("__AURIX_WINRM_QUERY__", Indent(winRmQuery, 12), StringComparison.Ordinal)
            .Replace("__AURIX_DCOM_QUERY__", Indent(dcomQuery, 12), StringComparison.Ordinal)
            .Replace("__AURIX_JSON_DEPTH__", jsonDepth.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    private static string Indent(string value, int spaces)
    {
        var prefix = new string(' ', spaces);
        return string.Join(Environment.NewLine, value.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Split('\n').Select(line => prefix + line));
    }
}
