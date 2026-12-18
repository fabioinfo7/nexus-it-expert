using System.Runtime.InteropServices;
using System.Security;
using System.Security.Cryptography;
using System.Text;

namespace Nexus.DesktopAgent.Services.Remote;

/// <summary>Short-lived credentials for one explicit remote query; never persisted or placed on a command line.</summary>
public sealed class RemoteConnectionCredential : IDisposable
{
    private readonly SecureString password;
    private bool disposed;

    public RemoteConnectionCredential(string username, SecureString password)
    {
        if (string.IsNullOrWhiteSpace(username) || username.Length > 256 || username.Contains('\n') || username.Contains('\r'))
            throw new ArgumentException("Informe um usuário válido (DOMÍNIO\\usuário ou usuário@domínio).", nameof(username));
        ArgumentNullException.ThrowIfNull(password);
        if (password.Length == 0) throw new ArgumentException("A senha não pode ficar vazia.", nameof(password));
        Username = username.Trim();
        this.password = password.Copy();
        this.password.MakeReadOnly();
    }

    public string Username { get; }

    public void WriteTo(StreamWriter writer)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(writer);
        var pointer = Marshal.SecureStringToGlobalAllocUnicode(password);
        byte[]? bytes = null;
        try
        {
            var plain = Marshal.PtrToStringUni(pointer) ?? string.Empty;
            bytes = Encoding.UTF8.GetBytes(plain);
            plain = string.Empty;
            writer.WriteLine(Convert.ToBase64String(Encoding.UTF8.GetBytes(Username)));
            writer.WriteLine(Convert.ToBase64String(bytes));
            writer.Flush();
        }
        finally
        {
            if (bytes is not null) CryptographicOperations.ZeroMemory(bytes);
            Marshal.ZeroFreeGlobalAllocUnicode(pointer);
        }
    }

    public void Dispose()
    {
        if (disposed) return;
        password.Dispose();
        disposed = true;
    }
}
