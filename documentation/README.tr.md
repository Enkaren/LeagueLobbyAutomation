# LeagueLobbyAutomation (LoL Ready)

> [!WARNING]
> **Erken geliştirme — Riot Games incelemesi bekleniyor.** Bu deneysel prototip genel kullanıma hazır değildir ve Riot Games onayı almamıştır. Otomatik lobi işlemleri Riot politikalarına aykırı olabilir ve hesap yaptırımlarına yol açabilir. İnceleme tamamlanana kadar canlı hesaplarda kullanmayın veya dağıtmayın. Herkese açık sürüm onaylanmamıştır.

[Main README](../README.md)

Windows için deneysel, C# ile yazılmış yerel LoL lobi aracı. Ekran makrosu yerine yerel LCU arayüzü kullanır. Desteklenen arayüz dillerinin güncel listesi [ana README dosyasındadır](../README.md).

## Arayüz önizlemesi

![LoL Ready v0.4.12 kontrol paneli](images/dashboard-v0.4.12.webp)

*v0.4.12 geliştirme önizlemesi. Riot ID gizlenmiştir; otomasyon seçeneklerinin tamamı kapalıdır. Herkese açık sürüm değildir.*

## Özellikler

- Otomatik maç kabulü, şampiyon seçimi, kilitleme ve ban seçenekleri.
- Üçer seçim ve ban önceliği; şampiyon ID'si üzerinden yerel ayar kaydı. Eski isim tabanlı tercihler eşleştiğinde taşınır.
- Tercihe tıklayıp ara ve listeden seç; aramadan seçmeden çıkarsan önceki tercih korunur. × düğmesi tercihi açıkça kaldırır. Riot Data Dragon üzerinden resmi yerelleştirilmiş şampiyon isimleri, İngilizce ve yerel isimlerle arama, akıcı kaydırma ve arka planda Riot Data Dragon üzerinden yüklenen portreler (önceki yama ve yerel istemci yedek kaynak). Portre sayacı ve yeniden yükleme seçeneği.
- Windows ile başlatma varsayılan olarak kapalı, kapatınca sistem tepsisine alma açıktır. Sessiz tepsi bildirimi gösterilir, simgeye tek tıklamak pencereyi açar. Tepsi menüsünden Uygulamadan çık ile tamamen kapatabilirsin. Otomasyon başlangıçta kapalı kalır. İlk açılışta (eski sürümden güncelleme dahil) Riot onayı ve hesap yaptırımı riski hakkında uyarı gösterilir; kullanıcı onaylamadan otomasyon motoru başlatılmaz. Onay yerel olarak kaydedilir.

Şampiyon tercihleri standart kadroya yöneliktir. Aynı adlı League Classic varyantları standart listeye alınmaz ve eski önbellek kimlikleri düzeltilir. Classic moduna özel otomasyon desteklenmez.

Kontrol paneli, bağlı hesabın Riot ID bilgisini yalnızca yerel istemciden okur ve başlıkta gösterir. İsim ve etiket kaydedilmez, işlem geçmişine yazılmaz veya dışarı gönderilmez. **Ayarlar → Gizlilik → Riot ID'yi gizle** ile hesap adını anında gizleyebilir ve yerel kimlik sorgularını durdurabilirsin. Tercih yerel olarak kaydedilir.

Windows ve .NET Framework 4.8 gereklidir. Uygulamayı kapatıp `Start.bat` ile derle ve başlat. Açılışta ve beş dakikada bir odak değiştirmeden kontrol yapılır. Sağ üstteki yenileme simgesi ile elle denetleyebilir veya yeni sürümü onaylayabilirsin. Git kaynak klasöründe GitHub girişi yapılmış, değişiklik içermeyen main dalı gerekir. Güncelleme onayı doğrudan ana panelde gösterilir. Kaynak kod güncel ama EXE eskiyse onarım önerilir. Start.bat veya Update.bat çalıştırmadan önce sistem tepsisinden tamamen çık. Derleme, test ve EXE değiştirme hataları ayrı bildirilir; eski EXE korunur. Onay verirsen uygulama kapanır, güncellenir, derlenir ve yeniden açılır. `Update.bat` elle güncelleme için yedektir. Portreler için gerekirse Riot Data Dragon servisine yalnızca herkese açık veri ve görsel istekleri gönderilir; LCU kimlik bilgileri gönderilmez. Ayarlar `%LOCALAPPDATA%\LoLReady` klasöründedir.

**Bağımsız EXE altyapısı (v0.4.8):** Git klasörü dışında uygulama GitHub Releases üzerinden Git veya derleyici gerektirmeden güncelleme kontrolü yapar. Başarılı indirme boyut, SHA-256, sürüm ve çevrimdışı testlerle doğrulanır; eski EXE yedeklenir. SHA-256 yayıncı imzası değildir. Riot incelemesi nedeniyle henüz herkese açık EXE sürümü yoktur; inceleme tamamlanana kadar dağıtmayın.

Bu araç Riot Games tarafından onaylanmamıştır. Otomasyon Riot politikalarına aykırı olabilir ve hesap yaptırımı riski taşır. [Riot üçüncü parti uygulama politikası](https://support.riotgames.com/tr-tr/riot/events/third-party-applications/). İstemci görsellerini yeniden dağıtmayın.

Geliştirme, sınırlamalar ve güvenlik ayrıntıları için [İngilizce belgeye](../README.md) bakın.
