# LeagueLobbyAutomation (LoL Ready)

> [!WARNING]
> **Erken geliştirme — Riot Games incelemesi bekleniyor.** Bu deneysel prototip genel kullanıma hazır değildir ve Riot Games onayı almamıştır. Otomatik lobi işlemleri Riot politikalarına aykırı olabilir ve hesap yaptırımlarına yol açabilir. İnceleme tamamlanana kadar canlı hesaplarda kullanmayın veya dağıtmayın. Herkese açık sürüm onaylanmamıştır.

[English](README.md)

Windows için deneysel, C# ile yazılmış yerel LoL lobi aracı. Ekran makrosu yerine yerel LCU arayüzü kullanır.

- Otomatik maç kabulü, şampiyon seçimi, kilitleme ve ban seçenekleri.
- Üçer seçim ve ban önceliği; yerel ayar kaydı.
- Aranabilir şampiyon listesi, istemciden veya gerektiğinde Riot Data Dragon üzerinden alınan portreler.
- İngilizce ve Türkçe arayüz; Ayarlar bölümünden dili anında değiştir.
- Windows ile başlatma ve kapatınca sistem tepsisine alma seçenekleri varsayılan olarak kapalıdır. Tepsi menüsünden Uygulamadan çık ile tamamen kapatabilirsin. Otomasyon başlangıçta kapalı kalır.

Windows ve .NET Framework 4.8 gereklidir. Uygulamayı kapatıp `Start.bat` ile derle ve başlat. v0.3.6 ile açılışta ve **Güncellemeleri denetle** butonunda güncelleme kontrol edilir. GitHub girişi yapılmış, değişiklik içermeyen main dalı gerekir. Onay verirsen uygulama kapanır, güncellenir, derlenir ve yeniden açılır. `Update.bat` elle güncelleme için yedektir. Portreler için gerekirse Riot Data Dragon servisine yalnızca herkese açık veri ve görsel istekleri gönderilir; LCU kimlik bilgileri gönderilmez. Ayarlar `%LOCALAPPDATA%\LoLReady` klasöründedir.

Bu araç Riot Games tarafından onaylanmamıştır. Otomasyon Riot politikalarına aykırı olabilir ve hesap yaptırımı riski taşır. [Riot üçüncü parti uygulama politikası](https://support.riotgames.com/tr-tr/riot/events/third-party-applications/). İstemci görsellerini yeniden dağıtmayın.

Geliştirme, sınırlamalar ve güvenlik ayrıntıları için [İngilizce belgeye](README.md) bakın.
