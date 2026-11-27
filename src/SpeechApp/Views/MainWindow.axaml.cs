using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using SpeechApp.Models;
using SpeechApp.Services;

namespace SpeechApp.Views;

public partial class MainWindow : Window
{
    /// <summary>Bu seviyenin altındaki kayıt "ses yok" kabul edilir (mikrofon izni verilmemiş olabilir).</summary>
    private const double SilenceThreshold = 0.002;

    private static readonly TimeSpan MinRecordingLength = TimeSpan.FromMilliseconds(600);

    private readonly ITextToSpeech? _tts;
    private readonly IAudioRecorder? _recorder;
    private readonly WhisperModelManager _models = new();
    private readonly WhisperSpeechToText _stt = new();
    private readonly DispatcherTimer _ttsTimer;
    private readonly ObservableCollection<TranscriptEntry> _history = new();

    private CancellationTokenSource? _downloadCts;
    private bool _transcribing;
    private DateTime _recordStartedAt;

    public MainWindow()
    {
        InitializeComponent();

        ModelBox.ItemsSource = ModelOption.All;
        ModelBox.SelectedIndex = 1; // Base
        LanguageBox.ItemsSource = LanguageOption.All;
        LanguageBox.SelectedIndex = 0; // Türkçe
        HistoryList.ItemsSource = _history;

        ModelBox.SelectionChanged += (_, _) => UpdateModelStatus();
        RateSlider.PropertyChanged += (_, e) =>
        {
            if (e.Property == RangeBase.ValueProperty)
                RateText.Text = $"{RateSlider.Value:0.0}x";
        };

        // --- Metin okuma servisi ---
        try
        {
            _tts = SpeechServiceFactory.CreateTextToSpeech();
            var voices = _tts.GetVoices();
            VoiceBox.ItemsSource = voices;
            VoiceBox.SelectedItem = voices.FirstOrDefault(v => v.IsTurkish) ?? voices.FirstOrDefault();
        }
        catch (Exception ex)
        {
            ShowError($"Metin okuma kullanılamıyor: {ex.Message}");
        }

        // --- Mikrofon ---
        try
        {
            _recorder = SpeechServiceFactory.CreateRecorder();
            _recorder.LevelChanged += level => Dispatcher.UIThread.Post(() => OnLevel(level));
        }
        catch (Exception ex)
        {
            ShowError($"Mikrofon kaydı kullanılamıyor: {ex.Message}");
        }

        // Okuma durumu (konuşuyor/duraklatıldı/bitti) periyodik olarak sorgulanır.
        _ttsTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        _ttsTimer.Tick += (_, _) => UpdateUi();
        _ttsTimer.Start();

        Closing += (_, _) => Cleanup();

        UpdateModelStatus();
        UpdateUi();
    }

    private ModelOption SelectedModel => (ModelOption)ModelBox.SelectedItem!;
    private LanguageOption SelectedLanguage => (LanguageOption)LanguageBox.SelectedItem!;
    private SpeechState TtsState => _tts?.State ?? SpeechState.Idle;
    private bool IsRecording => _recorder?.IsRecording ?? false;
    private bool IsDownloading => _downloadCts is not null;

    // =====================================================================
    // Metinden Sese
    // =====================================================================

    private void OnSpeakClick(object? sender, RoutedEventArgs e)
    {
        HideError();
        if (_tts is null) return;

        var text = TtsInput.Text?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            ShowError("Okunacak bir metin yazın.");
            return;
        }

        try
        {
            _tts.Speak(text, VoiceBox.SelectedItem as VoiceInfo, RateSlider.Value);
        }
        catch (Exception ex)
        {
            ShowError($"Metin okunamadı: {ex.Message}");
        }
        UpdateUi();
    }

    private void OnPauseClick(object? sender, RoutedEventArgs e)
    {
        if (_tts is null) return;
        if (_tts.State == SpeechState.Paused) _tts.Resume();
        else _tts.Pause();
        UpdateUi();
    }

    private void OnStopClick(object? sender, RoutedEventArgs e)
    {
        _tts?.Stop();
        UpdateUi();
    }

    private void OnClearTtsClick(object? sender, RoutedEventArgs e)
    {
        _tts?.Stop();
        TtsInput.Text = string.Empty;
        UpdateUi();
    }

    // =====================================================================
    // Sesten Metne
    // =====================================================================

    private void OnRecordClick(object? sender, RoutedEventArgs e)
    {
        HideError();
        if (_recorder is null) return;

        if (!_models.IsDownloaded(SelectedModel.Type))
        {
            ShowError("Konuşma tanıma modeli henüz indirilmedi. Önce \"Modeli İndir\" düğmesine basın.");
            return;
        }

        _tts?.Stop(); // Okunan ses mikrofona karışmasın.

        try
        {
            _recorder.Start();
            _recordStartedAt = DateTime.Now;
            LevelText.Text = "Dinleniyor... konuşun";
        }
        catch (SpeechException ex)
        {
            ShowError(ex.Message);
        }
        UpdateUi();
    }

    private async void OnStopRecordClick(object? sender, RoutedEventArgs e)
    {
        if (_recorder is null || !_recorder.IsRecording) return;

        var audio = _recorder.Stop();
        LevelBar.Value = 0;
        LevelText.Text = "Mikrofon seviyesi";

        if (audio.Duration < MinRecordingLength)
        {
            ShowError("Kayıt çok kısa. Kaydı başlatıp birkaç kelime söyledikten sonra durdurun.");
            UpdateUi();
            return;
        }

        if (audio.PeakLevel < SilenceThreshold)
        {
            ShowError("Mikrofondan ses alınamadı. macOS'ta Sistem Ayarları › Gizlilik ve Güvenlik › Mikrofon " +
                      "bölümünden uygulamayı çalıştıran programa (Rider veya Terminal) izin verin.");
            UpdateUi();
            return;
        }

        _transcribing = true;
        UpdateUi();
        try
        {
            using var wav = WavEncoder.ToWav(audio.Pcm16, IAudioRecorder.SampleRate);
            var text = await _stt.TranscribeAsync(
                _models.GetModelPath(SelectedModel.Type), wav, SelectedLanguage.Code, CancellationToken.None);

            if (string.IsNullOrWhiteSpace(text))
                ShowError("Konuşma algılanamadı. Mikrofona biraz daha yakın ve net konuşarak tekrar deneyin.");
            else
            {
                AppendTranscript(text);
                _history.Add(new TranscriptEntry(DateTime.Now, text, audio.Duration));
                HistoryList.ScrollIntoView(_history.Count - 1);
            }
        }
        catch (SpeechException ex)
        {
            ShowError(ex.Message);
        }
        catch (Exception ex)
        {
            ShowError($"Konuşma tanıma sırasında hata oluştu: {ex.Message}");
        }
        finally
        {
            _transcribing = false;
            UpdateUi();
        }
    }

    private void AppendTranscript(string text)
    {
        var current = SttOutput.Text;
        SttOutput.Text = string.IsNullOrWhiteSpace(current) ? text : current.TrimEnd() + Environment.NewLine + text;
    }

    private void OnClearSttClick(object? sender, RoutedEventArgs e)
    {
        SttOutput.Text = string.Empty;
        _history.Clear();
    }

    /// <summary>Tanınan metni sol paneldeki okuma alanına aktarıp sesli okur.</summary>
    private void OnSendToTtsClick(object? sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(SttOutput.Text))
        {
            ShowError("Okutulacak tanınmış bir metin yok.");
            return;
        }
        TtsInput.Text = SttOutput.Text;
        OnSpeakClick(sender, e);
    }

    private void OnLevel(double level)
    {
        if (!IsRecording) return;
        LevelBar.Value = Math.Min(1, level * 3); // Konuşma seviyeleri düşük olduğu için ölçek büyütülür.
        LevelText.Text = $"Dinleniyor... {(DateTime.Now - _recordStartedAt).TotalSeconds:0} sn";
    }

    // =====================================================================
    // .txt olarak kaydetme
    // =====================================================================

    private async void OnSaveTtsClick(object? sender, RoutedEventArgs e) =>
        await SaveTextAsync(TtsInput.Text, "metin_okuma");

    private async void OnSaveSttClick(object? sender, RoutedEventArgs e)
    {
        // Metnin altına zaman damgalı tanıma geçmişi de eklenir.
        var content = SttOutput.Text ?? string.Empty;
        if (_history.Count > 0)
            content += Environment.NewLine + Environment.NewLine + "--- Tanıma geçmişi ---" +
                       Environment.NewLine + string.Join(Environment.NewLine, _history);
        await SaveTextAsync(content, "metin_tanima");
    }

    private async Task SaveTextAsync(string? content, string prefix)
    {
        HideError();
        if (string.IsNullOrWhiteSpace(content))
        {
            ShowError("Kaydedilecek metin yok.");
            return;
        }

        try
        {
            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Metni kaydet",
                SuggestedFileName = $"{prefix}_{DateTime.Now:yyyyMMdd_HHmmss}.txt",
                DefaultExtension = "txt",
                FileTypeChoices = new[]
                {
                    new FilePickerFileType("Metin dosyası") { Patterns = new[] { "*.txt" } }
                }
            });
            if (file is null) return; // Kullanıcı vazgeçti.

            await using var stream = await file.OpenWriteAsync();
            await using var writer = new StreamWriter(stream, new System.Text.UTF8Encoding(true));
            await writer.WriteAsync(content);
        }
        catch (Exception ex)
        {
            ShowError($"Dosya kaydedilemedi: {ex.Message}");
        }
    }

    // =====================================================================
    // Model indirme
    // =====================================================================

    private async void OnDownloadClick(object? sender, RoutedEventArgs e)
    {
        HideError();

        if (_downloadCts is not null)
        {
            _downloadCts.Cancel(); // İkinci tıklama indirmeyi iptal eder.
            return;
        }

        var model = SelectedModel;
        var expectedBytes = model.ApproxSizeMb * 1024L * 1024L;
        _downloadCts = new CancellationTokenSource();
        DownloadProgress.Value = 0;
        DownloadProgress.IsVisible = true;
        UpdateUi();

        // Progress<T>, oluşturulduğu UI iş parçacığına geri bildirim yapar.
        var progress = new Progress<long>(bytes =>
        {
            // Bildirimler kuyruktan gecikmeli gelebilir; indirme bittiyse "Model hazır" yazısının üzerine yazılmasın.
            if (_downloadCts is null) return;
            DownloadProgress.Value = Math.Min(100, bytes * 100.0 / expectedBytes);
            ModelStatusText.Text = $"İndiriliyor: {bytes / 1048576.0:0} / ~{model.ApproxSizeMb} MB";
        });

        try
        {
            await _models.DownloadAsync(model.Type, progress, _downloadCts.Token);
        }
        catch (OperationCanceledException)
        {
            ShowError("Model indirme iptal edildi.");
        }
        catch (SpeechException ex)
        {
            ShowError(ex.Message);
        }
        catch (Exception ex)
        {
            ShowError($"Model indirilemedi: {ex.Message}");
        }
        finally
        {
            _downloadCts.Dispose();
            _downloadCts = null;
            DownloadProgress.IsVisible = false;
            UpdateModelStatus();
            UpdateUi();
        }
    }

    private void UpdateModelStatus()
    {
        if (ModelBox.SelectedItem is not ModelOption model || IsDownloading) return;

        ModelStatusText.Text = _models.IsDownloaded(model.Type)
            ? $"Model hazır ({_models.GetSizeBytes(model.Type) / 1048576.0:0} MB) · {_models.GetModelPath(model.Type)}"
            : $"Model indirilmemiş. \"Modeli İndir\" ile ~{model.ApproxSizeMb} MB bir kez indirilir; sonrasında internetsiz çalışır.";
        UpdateUi();
    }

    // =====================================================================
    // Arayüz durumu
    // =====================================================================

    private void UpdateUi()
    {
        var ttsState = TtsState;
        var recording = IsRecording;
        var downloading = IsDownloading;
        var modelReady = ModelBox.SelectedItem is ModelOption m && _models.IsDownloaded(m.Type);

        // Metinden sese
        SpeakButton.IsEnabled = _tts is not null && !recording;
        PauseButton.IsEnabled = ttsState != SpeechState.Idle;
        PauseButton.Content = ttsState == SpeechState.Paused ? "Devam Et" : "Duraklat";
        StopButton.IsEnabled = ttsState != SpeechState.Idle;

        // Sesten metne
        RecordButton.IsEnabled = _recorder is not null && !recording && !_transcribing && !downloading;
        StopRecordButton.IsEnabled = recording;
        ModelBox.IsEnabled = LanguageBox.IsEnabled = !recording && !_transcribing && !downloading;
        DownloadButton.Content = downloading ? "İndirmeyi İptal Et" : modelReady ? "Model İndirildi" : "Modeli İndir";
        DownloadButton.IsEnabled = downloading || (!modelReady && !_transcribing);

        // Aktif işlem göstergesi (öncelik sırasına göre)
        var (text, color) =
            downloading ? ("Model indiriliyor", Color.Parse("#1E88E5")) :
            _transcribing ? ("Ses metne çevriliyor", Color.Parse("#8E24AA")) :
            recording ? ("Mikrofon dinleniyor", Color.Parse("#E53935")) :
            ttsState == SpeechState.Speaking ? ("Metin okunuyor", Color.Parse("#43A047")) :
            ttsState == SpeechState.Paused ? ("Okuma duraklatıldı", Color.Parse("#FB8C00")) :
            ("Yok", Colors.Gray);

        ActivityText.Text = $"Aktif işlem: {text}";
        ActivityDot.Fill = new SolidColorBrush(color);
        ActivityBadge.Background = new SolidColorBrush(color, 0.15);
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.IsVisible = true;
    }

    private void HideError() => ErrorText.IsVisible = false;

    private void Cleanup()
    {
        _ttsTimer.Stop();
        _downloadCts?.Cancel();
        _tts?.Dispose();
        _recorder?.Dispose();
        if (!_transcribing) _stt.Dispose();
    }
}
