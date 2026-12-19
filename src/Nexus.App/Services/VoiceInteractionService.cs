using System.IO;
using System.Globalization;
using System.Speech.Synthesis;
using System.Text;
using System.Text.RegularExpressions;
using NAudio.Wave;
using Whisper.net;
using Whisper.net.Ggml;

namespace Nexus.App.Services;

/// <summary>
/// Local Portuguese speech recognition (Whisper) and Windows speech synthesis for the AURIX chat.
/// Audio is processed on this computer and is not uploaded to a speech service.
/// </summary>
public sealed class VoiceInteractionService : IDisposable
{
    private const int SampleRate = 16000;
    private const int BytesPerSecond = SampleRate * 2;
    private const int SilenceLimitMs = 650;
    private const int MaximumSegmentMs = 15000;
    private const int MinimumSegmentMs = 250;
    private const int VoiceActivityThreshold = 110;

    private readonly SpeechSynthesizer synthesizer = new();
    private readonly SemaphoreSlim transcriptionLock = new(1, 1);
    private readonly object audioSync = new();
    private WaveInEvent? waveIn;
    private WhisperFactory? whisperFactory;
    private WhisperProcessor? processor;
    private MemoryStream? currentPcm;
    private int silenceMilliseconds;
    private int segmentMilliseconds;
    private bool segmentActive;
    private bool listening;
    private bool speaking;
    private bool disposed;
    private DateTimeOffset wakeWindowUntil = DateTimeOffset.MinValue;

    public event Action<string>? TranscriptRecognized;
    public event Action<string>? StatusChanged;
    public event Action<int>? AudioLevelChanged;

    public static IReadOnlyList<string> GetInputDevices()
    {
        var devices = new List<string>();
        for (var i = 0; i < WaveIn.DeviceCount; i++)
            devices.Add($"{i}: {WaveIn.GetCapabilities(i).ProductName}");
        return devices;
    }

    public bool IsListening => listening;
    public bool IsSpeaking => speaking;

    /// <summary>Arms a short command window when the user explicitly activates AURIX with the UI button.</summary>
    public void ActivateForCommand(TimeSpan? duration = null)
    {
        if (!listening) throw new InvalidOperationException("Ative primeiro o microfone para usar o comando por voz.");
        wakeWindowUntil = DateTimeOffset.UtcNow.Add(duration ?? TimeSpan.FromSeconds(30));
        StatusChanged?.Invoke("AURIX ativada pelo botão • pode falar seu comando agora.");
    }

    public async Task PrepareModelAsync(string modelPath, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (File.Exists(modelPath) && new FileInfo(modelPath).Length > 50L * 1024 * 1024)
            return;

        var directory = Path.GetDirectoryName(modelPath)
            ?? throw new ArgumentException("O caminho do modelo de voz é inválido.", nameof(modelPath));
        Directory.CreateDirectory(directory);
        var temporaryPath = modelPath + ".partial";
        StatusChanged?.Invoke("Baixando modelo local de reconhecimento pt-BR (aprox. 150 MB)…");

        try
        {
            using var modelStream = await WhisperGgmlDownloader.Default.GetGgmlModelAsync(GgmlType.Base);
            await using (var output = new FileStream(temporaryPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                await modelStream.CopyToAsync(output, 81920, cancellationToken);
                await output.FlushAsync(cancellationToken);
                if (output.Length < 50L * 1024 * 1024)
                    throw new InvalidDataException("O modelo de voz baixado está incompleto.");
            }

            File.Move(temporaryPath, modelPath, overwrite: true);
            StatusChanged?.Invoke("Modelo de fala instalado no SSD.");
        }
        finally
        {
            try { if (File.Exists(temporaryPath)) File.Delete(temporaryPath); } catch { }
        }
    }

    public async Task StartListeningAsync(string modelPath, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (listening) return;
        if (!File.Exists(modelPath))
            throw new FileNotFoundException("O modelo local de reconhecimento de voz não foi encontrado.", modelPath);

        StatusChanged?.Invoke("Carregando o modelo de fala local…");
        await Task.Run(() =>
        {
            whisperFactory?.Dispose();
            whisperFactory = WhisperFactory.FromPath(modelPath);
            processor?.Dispose();
            processor = whisperFactory.CreateBuilder()
                .WithLanguage("pt")
                .Build();
        }, cancellationToken);

        if (WaveIn.DeviceCount == 0)
            throw new InvalidOperationException("O Windows não disponibilizou nenhum dispositivo de gravação. Verifique o microfone e as permissões de privacidade.");

        var capture = new WaveInEvent
        {
            DeviceNumber = 0,
            WaveFormat = new WaveFormat(SampleRate, 16, 1),
            BufferMilliseconds = 100,
            NumberOfBuffers = 3
        };
        capture.DataAvailable += OnAudioDataAvailable;
        capture.RecordingStopped += (_, e) =>
        {
            if (e.Exception is not null)
                StatusChanged?.Invoke($"Captura de áudio interrompida: {e.Exception.Message}");
        };

        try
        {
            capture.StartRecording();
            waveIn = capture;
            listening = true;
            StatusChanged?.Invoke("Microfone ativo • diga “AURIX” ou “NEXUS” para iniciar.");
        }
        catch
        {
            capture.Dispose();
            throw;
        }
    }

    private void OnAudioDataAvailable(object? sender, WaveInEventArgs e)
    {
        byte[]? completedSegment = null;
        lock (audioSync)
        {
            if (!listening || e.BytesRecorded < 2) return;

            var durationMs = Math.Max(1, e.BytesRecorded * 1000 / BytesPerSecond);
            var averageMagnitude = CalculateAverageMagnitude(e.Buffer, e.BytesRecorded);
            AudioLevelChanged?.Invoke(Math.Clamp(averageMagnitude * 100 / 2400, 0, 100));
            var voiceDetected = averageMagnitude >= VoiceActivityThreshold;

            if (voiceDetected && !segmentActive)
            {
                currentPcm = new MemoryStream();
                segmentActive = true;
                silenceMilliseconds = 0;
                segmentMilliseconds = 0;
            }

            if (!segmentActive) return;

            currentPcm!.Write(e.Buffer, 0, e.BytesRecorded);
            segmentMilliseconds += durationMs;
            silenceMilliseconds = voiceDetected ? 0 : silenceMilliseconds + durationMs;

            if ((silenceMilliseconds >= SilenceLimitMs || segmentMilliseconds >= MaximumSegmentMs) &&
                segmentMilliseconds >= MinimumSegmentMs)
            {
                completedSegment = currentPcm.ToArray();
                currentPcm.Dispose();
                currentPcm = null;
                segmentActive = false;
                silenceMilliseconds = 0;
                segmentMilliseconds = 0;
            }
        }

        if (completedSegment is not null)
            _ = TranscribeSegmentAsync(completedSegment);
    }

    private static int CalculateAverageMagnitude(byte[] buffer, int bytesRecorded)
    {
        long total = 0;
        var samples = bytesRecorded / 2;
        for (var i = 0; i + 1 < bytesRecorded; i += 2)
            total += Math.Abs((int)BitConverter.ToInt16(buffer, i));
        return samples == 0 ? 0 : (int)(total / samples);
    }

    private async Task TranscribeSegmentAsync(byte[] pcm)
    {
        await transcriptionLock.WaitAsync();
        try
        {
            var activeProcessor = processor;
            if (!listening || activeProcessor is null) return;

            using var wav = CreateWaveStream(pcm);
            var transcript = new StringBuilder();
            await foreach (var segment in activeProcessor.ProcessAsync(wav))
                transcript.Append(segment.Text);

            HandleRecognizedText(transcript.ToString());
        }
        catch (Exception ex)
        {
            StatusChanged?.Invoke($"Falha no reconhecimento local: {ex.Message}");
        }
        finally
        {
            transcriptionLock.Release();
        }
    }

    private static MemoryStream CreateWaveStream(byte[] pcm)
    {
        var stream = new MemoryStream(pcm.Length + 44);
        using (var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true))
        {
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + pcm.Length);
            writer.Write(Encoding.ASCII.GetBytes("WAVE"));
            writer.Write(Encoding.ASCII.GetBytes("fmt "));
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(SampleRate);
            writer.Write(BytesPerSecond);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(pcm.Length);
            writer.Write(pcm);
        }
        stream.Position = 0;
        return stream;
    }

    private void HandleRecognizedText(string text)
    {
        text = text.Trim();
        if (text.Length < 2) return;

        var normalized = Regex.Replace(RemoveDiacritics(text).ToLowerInvariant(), @"[^\w\s]", " ");
        normalized = Regex.Replace(normalized, @"\s+", " ").Trim();

        if (normalized.Contains("aurix pare") || normalized.Contains("aurix parar") ||
            normalized.Contains("aurix interrompa") || normalized.Contains("aurix silencio") ||
            normalized.Contains("nexus pare") || normalized.Contains("nexus parar"))
        {
            StopSpeaking();
            wakeWindowUntil = DateTimeOffset.MinValue;
            StatusChanged?.Invoke("Comando de interrupção recebido.");
            return;
        }

        var hasWakeWord = Regex.IsMatch(normalized, @"^(?:a\s*)?(?:aurix|aurex|auriks|nexus)\b", RegexOptions.IgnoreCase);
        var command = hasWakeWord
            ? Regex.Replace(text, @"^\s*(?:a\s*)?(?:aurix|aurex|auriks|nexus)[\s,.:;!?-]*", "", RegexOptions.IgnoreCase).Trim()
            : text;

        if (hasWakeWord && command.Length == 0)
        {
            wakeWindowUntil = DateTimeOffset.UtcNow.AddSeconds(30);
            StatusChanged?.Invoke("AURIX ativada • pode falar seu pedido por até 30 segundos.");
            return;
        }

        if (!hasWakeWord && DateTimeOffset.UtcNow > wakeWindowUntil)
        {
            StatusChanged?.Invoke($"Microfone captando • não reconheci a palavra de ativação (ouvi: {text}). Diga AURIX claramente.");
            return;
        }
        if (speaking) return;

        wakeWindowUntil = DateTimeOffset.UtcNow.AddSeconds(30);
        if (!string.IsNullOrWhiteSpace(command))
            TranscriptRecognized?.Invoke(command);
    }

    public void Speak(string text)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (string.IsNullOrWhiteSpace(text)) return;

        var portugueseVoice = synthesizer.GetInstalledVoices()
            .FirstOrDefault(x => x.Enabled &&
                x.VoiceInfo.Culture.Name.StartsWith("pt-BR", StringComparison.OrdinalIgnoreCase));
        if (portugueseVoice is null)
        {
            StatusChanged?.Invoke("Nenhuma voz pt-BR instalada no Windows. A resposta continua disponível no chat.");
            return;
        }

        var speechText = PrepareForSpeech(text);
        if (speechText.Length == 0) return;

        synthesizer.SpeakAsyncCancelAll();
        synthesizer.SpeakCompleted -= OnSpeakCompleted;
        synthesizer.SpeakCompleted += OnSpeakCompleted;
        synthesizer.SelectVoice(portugueseVoice.VoiceInfo.Name);
        speaking = true;
        StatusChanged?.Invoke("AURIX está respondendo por voz…");
        synthesizer.SpeakAsync(speechText);
    }

    private void OnSpeakCompleted(object? sender, SpeakCompletedEventArgs e)
    {
        speaking = false;
        StatusChanged?.Invoke(e.Cancelled ? "Resposta falada interrompida." : "Resposta falada concluída.");
    }

    public void StopSpeaking()
    {
        if (disposed) return;
        synthesizer.SpeakAsyncCancelAll();
        speaking = false;
    }

    public void StopListening()
    {
        if (!listening) return;
        listening = false;
        try { waveIn?.StopRecording(); } catch (InvalidOperationException) { }
        waveIn?.Dispose();
        waveIn = null;
        lock (audioSync)
        {
            currentPcm?.Dispose();
            currentPcm = null;
            segmentActive = false;
            silenceMilliseconds = 0;
            segmentMilliseconds = 0;
        }
        AudioLevelChanged?.Invoke(0);
        StatusChanged?.Invoke("Microfone desligado.");
    }

    private static string PrepareForSpeech(string value)
    {
        var text = Regex.Replace(value, @"\x60{3}[\s\S]*?\x60{3}", " Bloco de código omitido. ");
        text = Regex.Replace(text, @"\x60([^\x60]+)\x60", "$1");
        text = Regex.Replace(text, @"https?://\S+", " link ");
        text = Regex.Replace(text, @"[#*_>\[\]()]", " ");
        text = Regex.Replace(text, @"\s+", " ").Trim();
        return text.Length > 5000 ? text[..5000] + " Resposta resumida para áudio." : text;
    }

    private static string RemoveDiacritics(string value)
    {
        var normalized = value.Normalize(NormalizationForm.FormD);
        return string.Concat(normalized.Where(c =>
            CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark));
    }

    public void Dispose()
    {
        if (disposed) return;
        StopListening();
        StopSpeaking();
        processor?.Dispose();
        whisperFactory?.Dispose();
        synthesizer.Dispose();
        transcriptionLock.Dispose();
        disposed = true;
    }
}
