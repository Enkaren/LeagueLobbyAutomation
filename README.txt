LoL Ready v0.3.4 — Native C# Windows application

1. Eski LoL Ready'yi tamamen kapatın (eski arka plan motoru da dahil).
2. Bu ZIP'i yeni bir klasöre çıkarın.
3. Baslat.bat dosyasına çift tıklayın.
   İlk çalıştırmada Windows .NET Framework 4.8'in kendi csc.exe derleyicisi
   LoLReady.exe dosyasını oluşturur ve yerel simülasyon testlerini çalıştırır.
   Derleme/test başarılıysa uygulama açılır; sonraki açılışlarda doğrudan
   LoLReady.exe çalıştırılabilir.
   Python, tarayıcı, web sunucusu, ek paket veya yönetici izni gerekmez.
4. İstemciyi açın. Bağlandığında şampiyon listesi dolar.
5. Seçim ve ban için üçer öncelik girilebilir (veya sayısal şampiyon ID'si).
   Otomasyonları ayrı ayrı açın. Şampiyon tercihleri, ban tercihleri ve
   özel bağlantı yolu otomatik saklanır.
6. Pencere küçültülünce çalışmaya devam eder; kapatınca motor da kapanır.

Ayarlar: %LOCALAPPDATA%\LoLReady\preferences.json
Başlangıçta otomasyon anahtarları güvenlik için kapalıdır; sadece tercih
listeleri ve bağlantı yolu kalıcıdır. Sayaçlar oturumluk.
Ban: sırası gelen yalnız kendi eyleminde çalışır; takım arkadaşının hover
seçimi ve kendi pick tercihleri korunur. İlk uygun ban denenir, başka
uygun tercih yoksa otomatik ban yapılmaz. Onay alınmazsa en çok 3 deneme.
Seçim/ban/kilitleme sayaçları istemcinin durumuyla doğrulanır.

Bu uygulama Riot tarafından onaylanmamıştır, hesap yaptırımı riski vardır.
Sadece localhost LCU API kullanır; sertifika doğrulaması yalnız LCU'nun
self-signed yerel HTTPS bağlantısında kapalıdır. Token saklanmaz/gönderilmez.
Vanguard, oyun belleği ve klavye/fare işlemlerine müdahale etmez.

ÖNEMLİ: Bu ortamda Windows/.NET derleyicisi bulunmadığından C# kaynakları
Windows üzerinde derlenip çalıştırılmadı. İlk açılışta yerel derleme ve
self-test yapılır. Derleme hatası olursa komut penceresi açık kalacaktır.
Canlı LoL istemcisi ve masaüstü arayüzü henüz doğrulanmamıştır.

Yeni: özel başlık çubuğu, küçült/büyüt/kapat, yeniden çizilmiş anahtar ve şampiyon seçici.
Ban iki aşamalı (işaretle ve onayla); hata ve uygun tercih bulunmadığı durumlar loglanır.
Mevcut kaydedilmiş tercihler korunur.

v0.3.4: Yeni iki sütunlu panel, oturum özeti ve geçmiş kopyalama.
Başlık çubuğu yönetilen sürükleme ve sıraya alınmış büyütme/geri yükleme kullanır.
Ban isteği tüm eylem alanlarıyla gönderilir; uygun alternatif LCU eylemi
doğrulanırsa ikinci deneme alternatif yoldan yapılır. Tamamlanma gerçekten
istemciden doğrulanmazsa ban sayaç değeri artmaz.
Log: %LOCALAPPDATA%\LoLReady\activity.log (boyut sınırlı)
UI hata izi: %LOCALAPPDATA%\LoLReady\ui-error.log (hata varsa)

v0.3.4: Şampiyon adı araması, anlık filtreli liste ve tıklama/Enter ile seçme.
Yazılıp onaylanmayan giriş silinir ve uyarı gösterilir. Yalnız listeden seçilmiş
şampiyonlar otomasyona iletilir ve kaydedilir. Eski geçerli tercihler korunur.
Bağlantı ayarları özel koyu pencerede otomatik algılama veya LoL klasörü seçme.
Özel Windows ICO simgesi EXE'ye derlenir; tarayıcı veya Python kullanılmaz.
Anahtar, buton hover ve bağlantı penceresi açılış animasyonları eklendi.

v0.3.4:
- IFileDialog / FOS_PICKFOLDERS modern Explorer klasör seçimi; diskler
  ve tüm yerel dosya sistemi gezilebilir.
- Şampiyon portreleri yalnız kendi çalışan LoL istemcisinden istenir
  (/lol-game-data/assets/v1/champion-icons/{id}.png); dış CDN kullanılmaz.
  Portreler ayrı arka plan iş parçacığıyla yüklenir; %LOCALAPPDATA%\LoLReady\portraits
  altında PNG önbelleği ve champions.json yerel isim listesi tutulur.
  İstemci bağlantısı yoksa daha önce önbelleğe alınan ikonlar görüntülenir;
  olmayan ikonlar geçici yer tutucuyla gösterilir.
- Yeni kalkan/onay işaretli uygulama simgesi, portreli seçim kartları, renk
  kodları, aktivite özeti, düzenlenmiş geçmiş ve hızlandırılmış animasyonlar.
- Otomasyon işlem mantığı değiştirilmedi; sadece yerel görsel okuma eklendi.
