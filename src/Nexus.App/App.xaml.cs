using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Threading;

namespace Nexus.App;

public partial class App : Application
{
    private static readonly object LogLock = new();
    private static string? logPath;

    public App()
    {
        logPath = ResolveLogPath();
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            var exception = e.ExceptionObject as Exception;
            WriteStartupLog("AppDomain.UnhandledException", exception?.ToString() ?? e.ExceptionObject?.ToString() ?? "Exceção desconhecida");
        };

        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            WriteStartupLog("TaskScheduler.UnobservedTaskException", e.Exception.ToString());
            e.SetObserved();
        };

        DispatcherUnhandledException += OnDispatcherUnhandledException;
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        WriteStartupLog("Startup", $"AURIX iniciado. BaseDirectory={AppContext.BaseDirectory}");
        try
        {
            base.OnStartup(e);
        }
        catch (Exception ex)
        {
            WriteStartupLog("OnStartup", ex.ToString());
            ShowStartupError(ex);
            Shutdown(-1);
        }
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        WriteStartupLog("DispatcherUnhandledException", e.Exception.ToString());
        e.Handled = true;
        ShowStartupError(e.Exception);
        Shutdown(-1);
    }

    private static void ShowStartupError(Exception exception)
    {
        try
        {
            MessageBox.Show(
                $"A AURIX não conseguiu iniciar. O erro foi registrado no arquivo de diagnóstico.\n\n{exception.GetType().Name}: {exception.Message}\n\nLocal do log:\n{logPath}",
                "AURIX AI — Falha na inicialização",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        catch
        {
            // O registro em arquivo continua disponível mesmo se a interface gráfica falhar.
        }
    }

    private static string ResolveLogPath()
    {
        try
        {
            var portableLog = Path.Combine(AppContext.BaseDirectory, "Data", "Logs");
            Directory.CreateDirectory(portableLog);
            return Path.Combine(portableLog, "aurix-startup.log");
        }
        catch
        {
            var fallback = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "AURIX AI",
                "Logs");
            Directory.CreateDirectory(fallback);
            return Path.Combine(fallback, "aurix-startup.log");
        }
    }

    internal static void WriteStartupLog(string stage, string details)
    {
        try
        {
            var path = logPath ?? ResolveLogPath();
            var entry = $"[{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss.fff zzz}] [{stage}] {details}{Environment.NewLine}";
            lock (LogLock)
                File.AppendAllText(path, entry, Encoding.UTF8);
        }
        catch
        {
            // Nunca interromper o encerramento por falha ao gravar o log.
        }
    }
}
