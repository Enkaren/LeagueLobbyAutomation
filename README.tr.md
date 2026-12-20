# LeagueLobbyAutomation (LoL Ready)

> [!WARNING]
> **Erken geliştirme — Riot Games inceleme başvurusu — URL doğrulaması bekleniyor.** Bu deneysel prototip genel kullanıma hazır değildir ve Riot Games onayı almamıştır. Otomatik lobi işlemleri Riot politikalarına aykırı olabilir ve hesap yaptırımlarına yol açabilir. İnceleme tamamlanana kadar canlı hesaplarda kullanmayın veya dağıtmayın. Herkese açık sürüm onaylanmamıştır.

[English](README.md)

Windows için deneysel, C# ile yazılmış yerel LoL lobi aracı. Ekran makrosu yerine yerel LCU arayüzü kullanır.

- Otomatik maç kabulü, şampiyon seçimi, kilitleme ve ban seçenekleri.
- Üçer seçim ve ban önceliği; yerel ayar kaydı.
- Aranabilir şampiyon listesi, istemciden alınan portreler.
- İngilizce ve Türkçe arayüz; EN / TR butonundan dili seçip yeniden başlat.
- Küçültüldüğünde çalışır, kapatıldığında otomasyon durur.

Windows ve .NET Framework 4.8 gereklidir. Uygulamayı kapatıp `Start.bat` ile derle ve başlat. v0.3.6 ile açılışta ve **Güncellemeleri denetle** butonunda güncelleme kontrol edilir. GitHub girişi yapılmış, değişiklik içermeyen main dalı gerekir. Onay verirsen uygulama kapanır, güncellenir, derlenir ve yeniden açılır. `Update.bat` elle güncelleme için yedektir. Ayarlar `%LOCALAPPDATA%\LoLReady` klasöründedir.

Bu araç Riot Games tarafından onaylanmamıştır. Otomasyon Riot politikalarına aykırı olabilir ve hesap yaptırımı riski taşır. [Riot üçüncü parti uygulama politikası](https://support.riotgames.com/tr-tr/riot/events/third-party-applications/). İstemci görsellerini yeniden dağıtmayın.

Geliştirme, sınırlamalar ve güvenlik ayrıntıları için [İngilizce belgeye](README.md) bakın.
