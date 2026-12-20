using System;
using System.Collections.Generic;
namespace LoLReady {
    internal static class L {
        public static bool Turkish { get; set; }
        static readonly Dictionary<string,string> Tr = new Dictionary<string,string> {
            {"Language","Dil"},
            {"Check updates","Güncellemeleri denetle"},
            {"Update installed. Start LoLReady.exe manually.","Güncelleme kuruldu. LoLReady.exe dosyasını elle başlat."},
            {"Checking…","Kontrol ediliyor…"},
            {"Update available","Güncelleme var"},
            {"Software update","Yazılım güncellemesi"},
            {"Update check unavailable. Use an authenticated, clean Git checkout of main.","Güncelleme kontrol edilemedi. GitHub girişinin yapıldığı, değişiklik içermeyen main dalını kullan."},
            {"You are up to date.","Uygulama güncel."},
            {"A new update is available:","Yeni güncelleme mevcut:"},
            {"Install now? Automation will stop, the app will close, build and reopen.","Şimdi yükle? Otomasyon duracak; uygulama kapanıp derlenecek ve tekrar açılacak."},
            {"Could not launch the updater. Close the app and run Update.bat.","Güncelleyici açılamadı. Uygulamayı kapatıp Update.bat dosyasını çalıştır."},
            {"Update failed. Source changes were rolled back. Start the app again.","Güncelleme başarısız. Kaynak değişiklikleri geri alındı. Uygulamayı tekrar aç."},
            {"Update failed. Your settings were preserved. Close the app and use Update.bat to retry.","Güncelleme başarısız. Ayarların korundu. Tekrar denemek için uygulamayı kapatıp Update.bat çalıştır."},
            {"Language changes apply after restarting.","Dil değişikliği yeniden başlatınca uygulanır."},
            {"Dashboard","Kontrol paneli"},
            {"●  Looking for client","●  İstemci aranıyor"},
            {"0 / 4 active","0 / 4 etkin"},
            {"Close","Kapat"},
            {"Maximize or restore","Büyüt veya geri yükle"},
            {"Minimize","Küçült"},
            {"Automation","Otomasyon"},
            {"Match acceptance","Maç kabulü"},
            {"When a match is found","Maç bulunduğunda"},
            {"Champion selection","Şampiyon seçimi"},
            {"By priority","Tercih sırasına göre"},
            {"Lock-in","Kilitleme"},
            {"Confirm your selection","Seçimi onayla"},
            {"Champion ban","Şampiyon banı"},
            {"When it is your turn","Ban sıran geldiğinde"},
            {"Champion preferences","Şampiyon tercihleri"},
            {"PICK","SEÇİM"},
            {"Search and choose champions. Preferences are saved automatically.","Şampiyonları arayarak listeden seç. Tercihler otomatik kaydedilir."},
            {"Session overview","Oturum özeti"},
            {"Waiting","Bekleniyor"},
            {"Accepted","Kabul"},
            {"Picked","Seçim"},
            {"Activity log","İşlem geçmişi"},
            {"Clear","Temizle"},
            {"Copy","Kopyala"},
            {"Not endorsed by Riot; account penalties are possible.","Riot onayı yoktur; hesap yaptırımı riski vardır."},
            {"Connection settings","Bağlantı ayarları"},
            {"Stop all","Tümünü durdur"},
            {"On","Açık"},
            {"Off","Kapalı"},
            {"Ban preferences: ","Ban tercihleri: "},
            {"not recognized yet","henüz tanınmadı"},
            {"Saving…","Kaydediliyor…"},
            {"Please choose a valid champion from the list.","Geçerli bir şampiyonu listeden seçmelisin."},
            {" / 4 active"," / 4 etkin"},
            {"Preferences saved.","Tercihler kaydedildi."},
            {"Could not save preferences.","Tercihler kaydedilemedi."},
            {"Automation stopped.","Otomatik işlemler durduruldu."},
            {"Choose the game folder if automatic detection fails.","LoL kurulumu otomatik bulunamazsa oyun klasörünü seçebilirsin."},
            {"●  Automatic detection","●  Otomatik algılama"},
            {"●  Custom installation folder","●  Özel kurulum klasörü"},
            {"The installation is detected when the client opens.","İstemci açıldığında kurulum yolu bulunur."},
            {"Auto detect","Otomatik algıla"},
            {"Browse folder…","Klasör seç…"},
            {"Select the League of Legends installation folder.","League of Legends kurulum klasörünü seç."},
            {"No League client found in this folder. Choose the correct folder.","Bu klasörde LoL istemcisi bulunamadı. Doğru klasörü seç."},
            {"Installation folder selected.","Kurulum klasörü seçildi."},
            {"Could not open folder picker. Try automatic detection.","Klasör seçici açılamadı. Otomatik algılamayı kullanabilirsin."},
            {"Cancel","İptal"},
            {"Save","Kaydet"},
            {"Connection settings saved.","Bağlantı ayarı kaydedildi."},
            {"Disconnected","Bağlı değil"},
            {"Waiting for client","İstemci bekleniyor"},
            {"Client connected","İstemciye bağlı"},
            {"Reconnecting","Yeniden bağlanılıyor"},
            {"LoL Ready is already running.","LoL Ready zaten çalışıyor."},
            {"Search champion…","Şampiyon ara…"},
            {"Waiting for champion list…","Şampiyon listesi bekleniyor…"},
            {"No matching champions","Eşleşen şampiyon yok"},
            {"Select the League of Legends installation folder","League of Legends kurulum klasörünü seç"},
            {"Select folder","Klasörü seç"},
            {"Idle","Boşta"},
            {"In lobby","Lobide"},
            {"Finding match","Maç aranıyor"},
            {"Match found","Maç bulundu"},
            {"Game starting","Maç başlıyor"},
            {"In game","Maçta"},
            {"Reconnect","Yeniden bağlanma"},
            {"End of game","Maç sonu"},
            {"Status: ","Durum: "},
            {"Previous action was not verified by the client.","Önceki işlem istemci tarafından doğrulanamadı."},
            {"Match accepted.","Maç kabul edildi."},
            {"Champion banned: ","Şampiyon banlandı: "},
            {"Champion hovered for ban: ","Ban için şampiyon işaretlendi: "},
            {"Champion selected: ","Şampiyon seçildi: "},
            {"Champion locked: ","Şampiyon kilitlendi: "},
            {"Action completed with a different champion.","İşlem farklı şampiyonla tamamlandı."},
            {"Selection changed; previous lock-in cancelled.","Seçim değişti; önceki kilitleme iptal edildi."},
            {"Action","İşlem"},
            {" could not be verified; complete manually in the client."," doğrulanamadı; istemcide elle tamamla."},
            {"Ban not yet verified: action=","Ban henüz doğrulanmadı: eylem="},
            {", champion=",", şampiyon="},
            {", completed=",", tamamlandı="},
            {"Ban preference empty or unknown; ban manually.","Ban tercihi tanınmadı veya boş; elle banla."},
            {"Your ban turn; checking available preferences.","Ban sıran geldi; uygun tercihler kontrol ediliyor."},
            {"Ban list empty or unavailable; ban manually.","Ban listesi boş veya okunamadı; elle banla."},
            {"No eligible ban preference or teammate selection protected; ban manually.","Uygun ban tercihi bulunamadı veya takım seçimi korunuyor; elle banla."},
            {"Manual selection preserved.","Manuel seçim korundu."},
            {"Ban list retrieved from alternate LCU route.","Ban listesi alternatif LCU yolundan alındı."},
            {"Ban list response HTTP ","Ban liste yanıtı HTTP "},
            {"/3: completion request sent (","/3: tamamla isteği gönderildi ("},
            {"alternate","alternatif"},
            {"standard","standart"},
            {" confirmation request ("," onay isteği ("},
            {"; confirmation unavailable.","; onay alınamadı."},
            {" request sent ("," isteği gönderildi ("},
            {"/3); awaiting confirmation.","/3); onay bekleniyor."},
            {"Action response HTTP ","İşlem yanıtı HTTP "},
            {"Invalid lockfile.","Geçersiz lockfile."},
            {"could not be verified","doğrulanamadı"},
            {"confirmation unavailable","onay alınamadı"},
            {"locked:","kilitlendi:"},
            {"banned:","banlandı:"},
            {"accepted","kabul edildi"},
            {"Champion locked: 99","Şampiyon kilitlendi: 99"},
            {"Champion banned: 157","Şampiyon banlandı: 157"},
            {"Champion banned:","Şampiyon banlandı:"},
            {"Champion locked:","Şampiyon kilitlendi:"},
            {"Ban could not be verified","Ban doğrulanamadı"},
            {"PASS — all engine tests passed.","PASS — tüm motor testleri başarılı."},
        };
        public static string T(string value) { string translated; return Turkish && Tr.TryGetValue(value,out translated)?translated:value; }
        public static string Log(string value) {
            if(!Turkish)return value;
            string exact=T(value);if(exact!=value)return exact;
            foreach(string prefix in new[]{"Status: ","Champion banned: ","Champion hovered for ban: ","Champion selected: ","Champion locked: ","Ban preferences: "}) {
                if(value.StartsWith(prefix,StringComparison.Ordinal)) {
                    string tail=value.Substring(prefix.Length);
                    return T(prefix)+(prefix=="Status: "||prefix=="Ban preferences: "?T(tail):tail);
                }
            }
            foreach(string name in new[]{"Match acceptance","Champion selection","Lock-in","Champion ban"}) {
                if(value.StartsWith(name+": ",StringComparison.Ordinal))return T(name)+": "+T(value.Substring(name.Length+2));
            }
            if(value.StartsWith("Ban ")||value.StartsWith("Action ")||value.StartsWith("Lock-in ")) {
                foreach(string part in new[]{" could not be verified; complete manually in the client.", "Ban not yet verified: action=", ", champion=", ", completed=", "Ban list response HTTP ", "/3: completion request sent (", " confirmation request (", "; confirmation unavailable.", " request sent (", "/3); awaiting confirmation.", "Action response HTTP ", "alternate", "standard"})value=value.Replace(part,T(part));
                if(value.StartsWith("Lock-in "))value=T("Lock-in")+value.Substring(7);
                else if(value.StartsWith("Action "))value=T("Action")+value.Substring(6);
                return value;
            }
            return value;
        }
    }
}
