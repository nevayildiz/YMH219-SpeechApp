# YMH219-SpeechApp — Speech-to-Text ve Text-to-Speech Uygulaması

Ses ile metin arasında çift yönlü dönüşüm yapan masaüstü uygulaması. Kullanıcı yazdığı metni seçtiği ses ve hızda
sesli okutabilir; mikrofondan konuşarak söylediklerini metne dönüştürebilir. Konuşma tanıma **internetsiz**
(çevrimdışı) çalışır; yalnızca ilk kullanımda model dosyası bir kez indirilir.

> **Not (Avalonia):** Föyde Windows Forms istenmektedir. Geliştirme macOS (Apple Silicon) üzerinde yapıldığı için
> hocanın onayıyla Windows Forms yerine aynı olay tabanlı modeli kullanan, çapraz platform **Avalonia UI** tercih edildi.
> Föyde önerilen `System.Speech` yalnızca Windows'ta çalıştığından servisler bir arayüz (`ITextToSpeech`,
> `IAudioRecorder`) arkasına alındı: macOS'ta işletim sisteminin kendi API'leri, Windows'ta `System.Speech` ve NAudio
> kullanılır. Hangisinin kullanılacağını `SpeechServiceFactory` çalışma anında seçer.

## Kullanılan Teknolojiler / NuGet Paketleri

| Teknoloji / Paket | Sürüm | Kullanım |
|---|---|---|
| .NET 8 / C# 12 | — | Uygulama çatısı |
| Avalonia UI (`Avalonia`, `.Desktop`, `.Themes.Fluent`, `.Fonts.Inter`) | 11.2.3 | Arayüz |
| `Whisper.net` + `Whisper.net.Runtime` | 1.9.1 | Çevrimdışı konuşma tanıma (OpenAI Whisper, whisper.cpp) |
| `System.Speech` | 8.0.0 | Windows'ta metin okuma (`SpeechSynthesizer`) |
| `NAudio.WinMM` | 2.2.1 | Windows'ta mikrofon kaydı (`WaveInEvent`) |
| AVFoundation — `AVSpeechSynthesizer` (P/Invoke, Objective-C runtime) | macOS | macOS'ta metin okuma |
| AudioToolbox — `AudioQueue` (P/Invoke) | macOS | macOS'ta mikrofon kaydı |

## Proje Yapısı

```
src/SpeechApp/
├── Interop/
│   ├── ObjC.cs                  # Objective-C runtime: objc_msgSend, NSString dönüşümleri, autorelease pool
│   └── AudioToolbox.cs          # AudioQueue C API tanımları
├── Services/
│   ├── ITextToSpeech.cs         # Okuma servisi arayüzü (Speak / Pause / Resume / Stop / State)
│   ├── MacTextToSpeech.cs       # AVSpeechSynthesizer uygulaması
│   ├── WindowsTextToSpeech.cs   # System.Speech uygulaması
│   ├── IAudioRecorder.cs        # Kayıt arayüzü + RecordedAudio (PCM, süre, tepe seviye)
│   ├── MacAudioRecorder.cs      # AudioQueue ile 16 kHz mono kayıt
│   ├── WindowsAudioRecorder.cs  # NAudio ile 16 kHz mono kayıt
│   ├── PcmBuffer.cs             # Kayıt parçalarını iş parçacığı güvenli biriktirme, seviye ölçümü
│   ├── WavEncoder.cs            # Ham PCM → WAV
│   ├── WhisperModelManager.cs   # Model dosyası yolu, indirme (ilerleme + iptal)
│   ├── WhisperSpeechToText.cs   # Whisper ile metne çevirme (arka plan iş parçacığında)
│   ├── SpeechServiceFactory.cs  # İşletim sistemine göre servis seçimi
│   └── SpeechException.cs       # Kullanıcıya gösterilebilir hata
├── Models/                      # VoiceInfo, ModelOption, LanguageOption, TranscriptEntry
└── Views/MainWindow             # Arayüz
```

## Kurulum ve Çalıştırma

Gereksinim: [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

```bash
git clone https://github.com/nevayildiz/YMH219-SpeechApp.git
cd YMH219-SpeechApp
dotnet run --project src/SpeechApp
```

Rider / Visual Studio ile `YMH219-SpeechApp.sln` açılıp **SpeechApp** projesi çalıştırılır.

**İlk kullanım:**
1. Sağ panelde model seçin (önerilen: **Base**, ~142 MB) ve **Modeli İndir**'e basın. Model
   `~/Library/Application Support/YMH219-SpeechApp/models` (Windows: `%LOCALAPPDATA%\YMH219-SpeechApp\models`)
   klasörüne bir kez indirilir; repoya eklenmez.
2. **Kaydı Başlat** → konuşun → **Durdur ve Çevir**.
3. macOS ilk kayıtta mikrofon izni ister. İzin verilmezse uygulama "Mikrofondan ses alınamadı" uyarısı gösterir;
   *Sistem Ayarları › Gizlilik ve Güvenlik › Mikrofon* bölümünden uygulamayı başlatan programa (Rider veya Terminal)
   izin verilmelidir.

## Temel Özellikler

**Metinden Sese (Text-to-Speech)**
- Metin kutusundaki yazı sesli okunur: **Başlat (Oku)**, **Duraklat / Devam Et**, **Durdur**, **Temizle**.
- Yüklü sistem seslerinden seçim (Türkçe sesler listenin başında) ve 0.5x – 2.0x hız ayarı.

**Sesten Metne (Speech-to-Text)**
- Mikrofondan alınan konuşma Whisper ile metne çevrilip metin alanına eklenir.
- Canlı mikrofon seviye çubuğu ve kayıt süresi.
- Dil seçimi: Türkçe, İngilizce veya otomatik algılama; Tiny / Base / Small model seçimi.

**Kullanıcı geri bildirimi ve hata yönetimi**
- Sağ üstte renkli **Aktif işlem** göstergesi: *Metin okunuyor*, *Okuma duraklatıldı*, *Mikrofon dinleniyor*,
  *Ses metne çevriliyor*, *Model indiriliyor*.
- Anlaşılır hata mesajları: mikrofon yok/açılamadı, mikrofon izni verilmemiş (sessiz kayıt), model indirilmemiş veya
  bozuk, internet yok, kayıt çok kısa, konuşma algılanamadı, okunacak metin yok.
- Uzun süren işlemler (`await`, `Task.Run`) arayüzü dondurmaz; model indirme iptal edilebilir.

**İsteğe bağlı geliştirmeler**
- ✅ Ses hızı ve ses seçimi
- ✅ Metinleri `.txt` dosyasına kaydetme (her iki panel için)
- ✅ Konuşma tanıma sonuçlarını zaman damgasıyla listeleme (kaydedilen dosyaya da eklenir)
- ➕ Tanınan metni tek tıkla sesli okutma

## Ekran Görüntüleri

**Metin okunuyor** — Türkçe ses (Yelda) seçili, sağ üstte yeşil "Aktif işlem" göstergesi.

![Metin okuma](docs/screenshots/metin-okuma.png)

**Model indiriliyor** — ilerleme çubuğu, iptal düğmesi; indirme sırasında model/dil seçimi ve kayıt kilitlenir.

![Model indirme](docs/screenshots/model-indirme.png)

**Konuşma tanıma sonucu** — mikrofondan alınan konuşma metne çevrildi; altında zaman damgalı ve süreli tanıma geçmişi.

![Tanıma sonucu](docs/screenshots/tanima-sonucu.png)

**Hata bildirimi** — geçersiz bir işlemde (ör. boş metni kaydetmek, model indirilmeden kayıt başlatmak, mikrofon izni
olmaması) uygulama kapanmadan pencerenin altında anlaşılır bir mesaj gösterir.

![Hata mesajı](docs/screenshots/hata-mesaji.png)

## Bilinen Sınırlamalar / Geliştirme Notları

- Konuşma tanıma canlı (kelime kelime) değildir; kayıt durdurulduktan sonra bütün olarak çevrilir.
- Tanıma doğruluğu modele bağlıdır: *Tiny* hızlı ama hatalı olabilir, *Small* daha doğru ama yavaştır.
- macOS'ta `AVSpeechSynthesizer` ve `AudioQueue` doğrudan P/Invoke ile çağrılır; Linux desteklenmez.
- Windows uygulaması (`System.Speech`, NAudio) derlenir ancak geliştirme macOS'ta yapıldığından Windows'ta sınırlı
  test edilmiştir.
- Model dosyaları büyük olduğu için repoya eklenmez; ilk kullanımda internet gerekir.

---

**Öğrenci:** Neva Yıldız · **Numara:** 250541034 · Nesne Tabanlı Programlama (YMH 219)
