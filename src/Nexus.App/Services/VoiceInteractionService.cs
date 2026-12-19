using System.Globalization;
using System.Speech.Recognition;
using System.Speech.Synthesis;
using System.Text;
using System.Text.RegularExpressions;

namespace Nexus.App.Services;

/// <summary>
/// Local Windows speech input/output for the AURIX chat.
/// Recognition uses an installed pt-BR Windows speech recognizer; audio is not sent to a cloud service.
/// </summary>
public sealed class VoiceInteractionService : IDisposable
{
    private readonly SpeechSynthesizer synthesizer = new();
    private SpeechRecognitionEngine? recognizer;
    private bool listening;
    private bool speaking;
    private bool disposed;

    public event Action<string>? TranscriptRecognized;
    public event Action<string>? StatusChanged;

    public bool IsListening => listening;
    public bool IsSpeaking => speaking;

    public void StartListening()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (listening) return;

        var portuguese = SpeechRecognitionEngine.InstalledRecognizers()
            .FirstOrDefault(x => string.Equals(x.Culture.Name, "pt-BR", StringComparison.OrdinalIgnoreCase));

        if (portuguese is null)
            throw new InvalidOperationException(
                "O Windows não possui um reconhecedor de fala em português (Brasil). " +
                "Instale o recurso de reconhecimento de fala em Configurações > Hora e idioma > Idioma e região > Português (Brasil) > Opções de idioma.");

        try
        {
            recognizer?.Dispose();
            recognizer = new SpeechRecognitionEngine(portuguese);
            recognizer.LoadGrammar(new DictationGrammar());
            recognizer.SetInputToDefaultAudioDevice();
            recognizer.SpeechRecognized += OnSpeechRecognized;
            recognizer.RecognizeAsync(RecognizeMode.Multiple);
            listening = true;
            StatusChanged?.Invoke("Microfone ativo • fale naturalmente em português.");
        }
        catch
        {
            listening = false;
            recognizer?.Dispose();
            recognizer = null;
            throw;
        }
    }

    private void OnSpeechRecognized(object? sender, SpeechRecognizedEventArgs e)
    {
        var text = e.Result?.Text?.Trim();
        if (string.IsNullOrWhiteSpace(text) || e.Result.Confidence < 0.48) return;

        var normalized = RemoveDiacritics(text).ToLowerInvariant();
        if (normalized.Contains("aurix pare") || normalized.Contains("aurix parar") ||
            normalized.Contains("aurix interrompa") || normalized.Contains("aurix silencio"))
        {
            StopSpeaking();
            StatusChanged?.Invoke("Comando de interrupção recebido.");
            return;
        }

        if (!speaking)
            TranscriptRecognized?.Invoke(text);
    }

    public void Speak(string text)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (string.IsNullOrWhiteSpace(text)) return;

        var speechText = PrepareForSpeech(text);
        if (speechText.Length == 0) return;

        synthesizer.SpeakAsyncCancelAll();
        synthesizer.SpeakCompleted -= OnSpeakCompleted;
        synthesizer.SpeakCompleted += OnSpeakCompleted;

        var portugueseVoice = synthesizer.GetInstalledVoices()
            .FirstOrDefault(x => x.Enabled &&
                x.VoiceInfo.Culture.Name.StartsWith("pt-BR", StringComparison.OrdinalIgnoreCase));
        if (portugueseVoice is not null)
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
        try { recognizer?.RecognizeAsyncCancel(); } catch (InvalidOperationException) { }
        recognizer?.Dispose();
        recognizer = null;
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
        recognizer?.Dispose();
        synthesizer.Dispose();
        disposed = true;
    }
}
