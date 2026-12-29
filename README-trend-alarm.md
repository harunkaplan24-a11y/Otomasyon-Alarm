# Otomasyon Alarm — Trend 963 merkezi izleme (pilot 0.6.4)

Bu bağımsız yardımcı izleme yazılımı, Trend 963'ün **Alarm and Event Processing > Incoming Alarms** penceresindeki son 100 olayı standart Windows liste erişilebilirlik arayüzünden salt okunur olarak alır. Test 0.4 ile gerçek sahada satır verilerinin okunabildiği görülmüş, ancak bu sürekli izleme sürümü sahada henüz doğrulanmamıştır. Asıl Trend 963 alarm sistemini, operatör gözetimini ve kurumun bakım/acil durum prosedürlerini değiştirmez veya onların yerine geçmez.

## İlk kullanım

1. Kurumun BT yetkilisi kaynak kodunu ve EXE'yi inceleyip kullanım onayı vermelidir. Trend yönetici yetkisiyle çalışıyorsa BT'nin onayladığı eşdeğer yetkiyle başlatın; güvenlik ayarlarını değiştirmeyin. Otomatik yükseltme veya kurulum yoktur.
2. İlk doğrulamada Trend 963'te Incoming Alarms sekmesini açın ve izlemeyi başlatın. Başka bir Trend sayfasına geçtiğinizde 0.5.2 ilk başarılı okumada doğrulanan Incoming Alarms liste bileşenini aynı pencere ve süreç kimliğiyle takip eder; başka gizli listeleri aramaz; bunun canlı güncelliği ancak yeni kayıt alındığında doğrulanır. Gizli bileşen yoksa veya güncellenmiyorsa uyarı gösterilir. Lisans yükseltmesi isteyen Database Properties özelliğine bağlanılmaz; lisans kısıtlaması aşılmaz. Küçültülmüş, kilitli veya uzak masaüstü bağlantısı kopmuş Trend uygulamasında çalışma henüz doğrulanmamıştır.
3. Trend963Alarm.exe'yi açın; doğru Alarm and Event Processing penceresini seçin. Alarmı dene ile sesin ve bildirim penceresinin çalıştığını doğrulayın. Dahili ses veya WAV/MP3 seçebilirsiniz.
4. İzlemeyi başlat düğmesine basın. İlk kullanımda mevcut liste sessizce hafızaya alınır; kayıtlı hafıza sonraki oturumlarda korunur. Her başarılı okuma sonrası 45 saniye beklenir; yeni bilgiler tek tam satır okumasıyla işlenir. Hata durumunda süre ve aşama belirtilir; kısmi kayıtlar işlenmez.
5. Yeni alarmda seçilen ses ve kalıcı dikkat penceresi gösterilir; aynı taramada birden çok yeni olay varsa tek bir ses ve uyarı grubuyla birlikte geçmişe ayrı ayrı yazılır. Uygulamayı küçültmek veya izleme sırasında X'e basmak normal görev çubuğuna küçültür; görev çubuğundan, tepsi simgesinden ya da EXE'yi yeniden açarak pencereyi geri getirebilirsiniz. Tepsi menüsünden gerçekten çıkılabilir. Bilgisayar kapanınca izleme durur; yeniden açıldığında programı yeniden başlatın. Kalıcı hafıza aynı Windows kullanıcı hesabında korunur.
6. Gerçek arıza üretmeyin veya kontrolör ayarını değiştirmeyin. Yetkili personelle olağan yeni kayıtları ve Trend listesiyle eşleşmesini gözleyin; bağlantı/izleme hatalarını da test ortamında doğrulayın.

## Alarm kuralları

- OCCURRED, CLEARED: Kaynak (site/LAN/kontrolör/ekipman), açıklama türü ve olay zamanı ayrı tutulur. İlk 100 kayıt sessizce başlangıç hafızası olur. OCCURRED ilk kez görülürse ses + bildirim; devam eden alarmda ses yok. CLEARED yalnız eşleşen durumu kapatır. Listeden düşme veya ekranın kapanması düzelme kabul edilmez.
- Aynı gün tekrarını sustur varsayılan açık (kullanıcı isteği). Aynı olay düzelip yeniden oluşsa bile gün içinde ikinci ses çalmaz; geçmişe yazılır. Sonraki gün gerçek yeni oluşum uyarı verir. Devam eden alarm gece yarısında yeniden çalmaz. Kritik olayların tekrarlarını kaçırmamak için bu seçeneği kapatmayı değerlendirin.
- Haberleşme sorunu ayrı ses ile bildirilebilir; tekrarlayan aynı iletişim mesajı tekrar ötmez. Haberleşme kapanışı kaynakta açıkça eşleşmedikçe otomatik düzelme varsayılmaz.
- Automatic data recording OK ve Scheduler command completed rutin olarak sessizdir. Diğer tanınmayan kayıtlar “İncelenecek olay” olarak gösterilir; 0.5.3 itibarıyla varsayılan inceleme sesi kapalı, aynı gün aynı tanımsız mesaj tekrar ötmez. Bu kayıtlar arıza olarak kesin sınıflandırılmaz.
- Kaynak iki kez okunamazsa ayrı uyarı; önceki ve yeni 100'lük liste arasında hiç ortak kayıt yoksa kayıt boşluğu uyarısı; 5 dakika yeni liste kaydı yoksa kontrol uyarısı. Bu son ikisi tek başına arıza veya donma kanıtı değildir.
- Kaynakta yapılandırılmamış ekipman değerleri okunmaz. Yüzde 92 su deposu ölçümü, Trend bu eşikte alarm oluşturmuyorsa bu programca hesaplanmaz; ayrı şema takip uygulaması gerekir.

## Hafıza / veri koruma

Hafıza aynı Windows kullanıcısının %LOCALAPPDATA%\OtomasyonAlarm\Trend963\memory.json dosyasında tutulur. Atomik güncelleme, bir önceki .bak yedeği, maksimum 1000 olaylık görünür geçmiş, 3 günlük/20 bin kayıtlık yinelenen olay havuzu ve devam eden bilinen alarm durumu bulunur. Bozuk hafıza otomatik silinmez. Kayıp erişim sırasında alarmlar kaçabilir; ilk açılışta son 100 kayıt öncesindeki aktif arızalar bilinmez. Hiçbir veri internete aktarılmaz. İzinler değiştirilmez; kaynak uygulamaya kontrol, tıklama, onay, bellek yazma ve SQL işlemi yapılmaz.

## 0.5.1

Normal küçültme görev çubuğunu korur. Tekil uygulama yeniden başlatıldığında mevcut pencereyi açmayı dener. Tarama ve başarılı okuma sayaçları görünür. Trend başka sayfadaysa aynı s2 sürecinde daha önce sunulan Incoming Alarms kontrolü, tam başlık/üst bileşen doğrulamasıyla aranır. Gizli liste ilk kez bulunduğunda güncellik belirsiz gösterilir; sonraki gizli okumalarda kayıt değişikliği görülürse doğrulanır, 60 saniye değişiklik yoksa yeniden uyarı verilir. Gizli liste davranışı canlı sahada henüz test edilmemiştir.

## 0.5.2

İlk bağlantı yalnız görünür gerçek Alarm and Event Processing penceresinden yapılır. Genel alarm balonu veya ilgisiz Trend listeleri kaynak seçilemez. Başarılı, çift doğrulamalı okumadan sonra liste, üst bileşen, başlık ve süreç kimliği saklanır; sayfa gizlenirse aynı listeye erişilir. Liste kaldırılırsa arka plan izleme kesildiği açıkça belirtilir; yalnız gerçek alarm ekranı yeniden açıldığında aynı süreçte yeni bağlantı denenir. Okuyucunun yönetici durumu ayrıca gösterilir; erişim denetimleri değiştirilmez. Bu tasarım Trend'in gizli listeyi bellekte tutması ve güncellemesi koşuluna bağlıdır. Tam bağımsız takip ancak yetkili ve desteklenen bir veri akışı varsa sağlanabilir. Saha testinde doğrulanana dek yardımcı program asli alarm sisteminin yerine kullanılamaz.

## 0.5.3 — Önem filtreleri ve ses

Varsayılan önemli olaylar: arıza, donma, güvenlik, ısıtıcı, haberleşme, yüksek/düşük değer ve açıkça kritik/yüksek/acil öncelikli kayıtlar. Diğer OCCURRED/CLEARED ve tanımlanamayan olaylar varsayılan sessiz ve ana listede gizlidir; Önem filtreleri ile açılabilir. Aynı devam eden olayların tekrarları ana görünümde gizlenir, Tüm kayıtları göster seçeneği filtreyi yalnız görünümde kaldırır (ses tercihlerini değiştirmez). Rutini okuma ve yinelenme kontrolü sürer, önceki hafıza silinmez. Özellikle sahadaki adlandırmalar farklıysa filtrelerin kapsamını yetkili personel doğrulamalıdır; ana Trend alarm sistemi her zaman korunmalıdır.

Seçilen WAV dosyası yerel hafıza klasörüne kopyalanır, adı ekranda gösterilir ve tüm önemli ekipman uyarılarında aynı ses kullanılır. Sesi dene aynı oynatma yolunu kullanır. İzleme kesintisi ayrı Windows sistem sesiyle bildirilir. WAV okunamıyorsa açık durum mesajı ve Windows varsayılan alarm sesi kullanılır; MP3 desteklenmez. NativeReader ve arka plan bağlantısı önceki sürümden değişmemiştir.

## 0.5.4 — Ekipman odaklı profil

Varsayılan sesli ve önemli görünüm: KS/AHU/klima santrali arıza, donma, alarm; elektrikli ısıtıcı (EH / ELK ISITICI / HEATER) alarm, timeout, arıza; EF/egzoz fanı gerçek alarm/arızaları; ana ısıtma-soğutma-trijen ekranındaki kazan, chiller, soğutma kulesi, jeneratör, absorbsiyon chiller, su depoları, kullanım suyu/eşanjör/akümülasyon tankları, kolektör, yangın hattı ve buhar jeneratörü gibi ekipmanların açık alarm veya yapılandırılmış yüksek/düşük değer olayları. Klima santralinde sıradan basınç/sıcaklık değerleri, filtre/HEPA kirliliği ve IGK pompa arızaları varsayılan önemli görünümden çıkarılır. Filtre/IGK pompa istisnaları ek filtreler seçilse de ses vermez. Diğer değer/haberleşme/olay grupları isteğe bağlıdır. "Tüm kayıtları göster" görüntü filtresini kaldırır, ses kuralını değiştirmez.

Eşleştirme merkezi listedeki Module label ve Description metinlerine bağlıdır; şemaların tamamı doğrudan okunmaz. Gerçek saha kısaltmaları henüz bütünüyle doğrulanmadı. Trend tarafından bir alarm olayı oluşturulmayan 92% depo durumu bu sürüm tarafından ayrı ölçülemez. Trend'de tanımlı HIGH VALUE olayının eşik değerini uygulama bilemez. Eski alarm hafızası, WAV seçimi ve 0.5.2 kaynak okuma mantığı korunur. Ana alarm sisteminde hiçbir kural silinmez/değiştirilmez.

## 0.5.5 — Ortak ses oynatma

Ses seçme penceresi WAV ve MP3 seçer (Windows Media klasöründen başlanır). Dosya yerel klasöre kopyalanır ve WinMM PlaySound (SND_NODEFAULT) veya Windows MCI ile gerçekten açılıp oynatılmaya başlanır; başarılı olursa seçim kaydedilir. Sesi dene aynı yol üzerinden çalışır. Hata durumunda deneme eski/varsayılan sesi çalmaz, nedenini bildirir. Gerçek alarm sırasında dosya hatası olursa uyarının tamamen sessiz kalmaması için Windows sesi kullanılır ve bunun nedeni ayrı ses durum satırında gösterilir. Ekipman/izleme kesintisi uyarıları aynı seçili sesi kullanır. İşletim sisteminin kendi sesini ekleyebilen tepsi balonu yerine uygulamanın özel uyarı penceresi gösterilir. Tepsi simgesi ve görev çubuğu korunur. Trend'in kendi sesleri ve Windows'un diğer bildirimleri değiştirilmez. MCI MP3 desteği Windows'un mevcut codec desteğine bağlıdır; saha bilgisayarında duyulabilirliğin doğrulanması gerekir. Ekipman filtreleri ve izleme mantığı değişmedi.

## 0.5.6 — Trend'i koruyan düşük yük ve sabit profil

Önem filtreleri menüsü kaldırıldı. Klima santrali arıza/donma/alarm, elektrikli ısıtıcı alarm/timeout/arıza, egzoz fanlarının alarmı ve ana tesis ekipmanlarının alarm/arıza/konfigüre edilmiş limit olayları sabittir. Filtre kirliliği ve IGK pompa hariç tutulur. Bazı kısa arıza/alarm etiketleri ve yalnızca cihaz kodu ile bildirilen yapılandırılmış dijital alarmlar tanınır; normal start/stop, geri besleme ve durum isimleri alarma dönüştürülmez. Alarmlar ilk bağlantıda hafızaya alınır ve aynı gün tekrarı sessiz kalır.

Trend arayüzünü korumak için önceki beş saniyelik çift tam liste okuması ve anında tekrar denemeler kaldırıldı. Her başarılı okuma sonrası 45 saniye beklenir; bir tam okuma ve baş/orta/son satır doğrulaması yapılır. Başarısız okumada 90 saniye beklenir, üç ardışık başarısızlıkta izleme durur. Okuyucu beş saniyelik işlem bütçesi aşılırsa veya bloklanırsa izleme koruma nedeniyle durur. Bu bir performans garantisi değildir; Trend yavaşlarsa yardımcı program derhal kapatılmalı ve birincil sistemle çalışılmalıdır. 45 saniyelik gecikme ve 100 olay sınırı nedeniyle kayıtlar kaçabilir; yetkili BT/saha testi gerekir. Tek okuma ve örnek satır doğrulaması tam çift okuma ile aynı tutarlılık güvencesini vermez.

Üç dahili PCM uyarı sesi ve WAV/MP3 dosya seçimi, mevcut seçimi görünür kılar. Standart PCM WAV önce doğrudan waveOut ses oturumu ile, ardından desteklenen WinMM/MCI yöntemi ile denenir. MP3 Windows codec desteğine bağlıdır. Alarmı dene düğmesi gerçek olay oluşturmadan üstte bir test bildirimi ve seçilen sesi başlatır. Gerçek alarm penceresi kapatılana kadar kalır ve yeni uyarıları biriktirir; kapatma Trend alarmını onaylamaz. Eşleşen/yeni önemli/bildirilen sayaçları izleme durumunu açık eder. Derleme/kurallar/PCM yapı testi gerçek saha sesini veya Trend performansını doğrulamaz.


## 0.5.7 — Önceki çalışan MSAA okumasına uyum

0.5.6'da kullanılan sıfır dışı konumdan tek tek AccessibleChildren sorguları kaldırıldı. 0.5.5'te sahada çalıştığı gözlenen sıfırdan tam çocuk dizisi okuma yöntemi kullanılır. Bir turda bir tam satır taraması ve ayrı sıfırdan çocuk dizisi üzerinden yalnızca ilk/son satır metninin kontrolü yapılır. Tam çift tarama ve anında tekrarlama yoktur. Satır/çocuk sayısı veya ilk/son satır değişirse kısmi sonuç işlenmez; bu örnek doğrulama bütün satırların anlık atomik kopyası değildir. Korumalı işlem bütçesi 10 sn, okuyucu işlem zaman aşımı 13 sn, başarılı okuma aralığı 45 sn ve hata sonrası bekleme 90 sn. Bir Windows liste zaman aşımı veya yavaş okuma tespit edilirse yardımcı izleme durdurulur; üç diğer ardışık hatada da durur. Hata mesajının üzerine gelindiğinde tam aşama/süre görülebilir. Başarılı okumanın süresi sayaç satırında ms olarak gösterilir. Bu değişikliklerin gerçek Trend performansı ve canlı alarm kapsamı saha bilgisayarında doğrulanmalıdır. Trend yavaşlarsa yardımcı uygulamayı durdurun; asli sistemi kullanın.

Eski hafıza, sabit ekipman kapsamı, ses seçimi, test bildirimi ve görev çubuğu davranışı korunmuştur. %92 depo eşiği, yalnız Trend uygun olay üretiyorsa merkezi liste üzerinden izlenebilir.


## 0.5.8 — Son okunan gerçek kayıtlar ve genişletilmiş uyarı kapsamı

Önceki dar ekipman kodu eşleştirmesi güncellendi. Tüm yapılandırılmış HIGH VALUE / LOW VALUE OCCURRED ve CLEARED kayıtları, açık arıza/donma/alarm/timeout ifadeleri (bilinmeyen ekipman kodlarına sahip olanlar dahil) ve önceki ekipman profili kapsamda. Filtre kirliliği ve IGK pompa istisnaları korunur; rutin veri kayıtları, normal çalışma durumları ve sürekli genel 963 Supervisor iletişim mesajları önemli görünüm ve ekipman sesine dahil edilmez. Tanınmayan sıradan dijital durumlar otomatik arıza sayılmaz. Eski alarmlar, aynı gün tekrarları ve devam eden alarmlar tekrar ses üretmez; düzelen alarmlar sessizdir.

Son okunan önemli alarmlar sekmesi, hafıza tekrarları sustursa bile son başarılı Trend okumasındaki önemli kayıtları ve ses kararını gösterir. Trend okuma denetimi (sessiz) sekmesi sadece tanılama için aynı okumadan gelen bütün satırları ve kapsam kararını gösterir; ayrı bir kaynak sorgusu veya ses filtresi değildir. Hata halinde son başarılı görüntü eski olarak işaretlenir. Alarmı dene yerel örnek bir arıza kaydını aynı kurallardan geçirir ve seçili ses/bildirim mekanizmasını kullanır, saha alarm hafızasına yazmaz ve ekipmana komut göndermez. Okuma aralıkları ve Trend'i koruma mekanizması değişmedi.

GitHub otomatik testi gerçek saha bağlantısı, sesin duyulması veya canlı Trend alarm yayılımı garantisi değildir. Mevcut Trend alarm sistemi asli sistem olarak kullanılmalıdır.


## 0.5.9 — Aspiratör ve ölçüm uyarısı ayrımı

Sahada istenmeyen "Üfleme V — HIGH VALUE OCCURRED" örneği nedeniyle üfleme/emiş debisi (V, VA, VAV, debi) ölçümlerinin HIGH/LOW olayları, açık arıza/alarm/donma/timeout ifadesi yoksa sesli kapsamdan çıkarıldı. Diğer HIGH/LOW olayları ve önceki ekipman kapsamı korunur. ASP, aspiratör, vantilatör ve fan için gerçek arıza ifadeleri veya çıplak fan koduna ait yapılandırılmış dijital alarm tanınır. FK/VFD alarmı ve hatası, ASP/VANT üzerinde çıplak FK koduna ait yapılandırılmış dijital alarm, donma/donma alarmı ve elektrikli ısıtıcı alarmı kapsamdadır. Start/stop, FK geri besleme ölçümleri, normal durumlar ve reset/uzaktan işletme komutları alarm sayılmaz. Son okuma denetiminde hariç bırakma nedeni görülebilir; yerel örnek alarm testi aspiratör arızasıyla çalışır. Bilinen önceki kayıtlar ve aynı gün tekrarları sessiz kalır. Gerçek Trend aspiratör alarm etiketinin saha kaydıyla eşleşmesi ayrıca doğrulanmalıdır.


## 0.6.0 — ASP/VANT reset sonrası yeniden alarm

Klima santralinin ASP (aspiratör) ve VANT/VNT (vantilatör) gerçek arıza/alarm olayları için özel yeniden etkinleştirme kuralı: aynı kayıt ve devam eden arıza sessizdir; gerçek CLEARED sonrasında gelen yeni OCCURRED aynı gün olsa bile yeni sesli/görsel uyarı üretir. Numaralı ASP/VANT noktasına gönderilen uzaktan reset komutunun kendi kaydı sessiz kalır ve cihazı düzeldi kabul etmez. Aynı site, LAN, kontrolör, klima santrali ve fan numarasına ait sonraki farklı gerçek OCCURRED, reset işaretini o arıza türü için bir kere tüketir ve tekrar bildirime izin verir. VNT/VANT ve ASP. F2/ASP-2 gibi numaralı etiketler eşleştirilir; belirsiz kimliklerde reset eşleştirmesi yapılmaz. Reset göstergeleri ve tüketim durumu JSON'da saklanır; 14 günden eski reset göstergeleri temizlenir. Günlük susturma diğer ekipmanlar için aynen korunur. Gerçek arıza yaratılmadan sentetik kayıtlarla test edilir. Trend'in üretmediği veya okuma aralığında kaçırılan olaylar yeniden oluşturulamaz.


## 0.6.1 — Gerçek arıza önceliği, aynı dakika tekrarları

Normal HIGH VALUE / LOW VALUE ölçüm olayları artık sesli veya önemli alarm görünümüne dahil edilmez; yalnız Trend okuma denetiminde sessiz görünür. Açık ARIZA, DONMA, TIMEOUT, FK alarmı ve benzeri gerçekten arızayı belirten nokta etiketleri, sayısal eşik olarak kodlanmış olsa bile gerçek arıza kapsamında kalır. Filtre ve IGK pompa hariç tutulur. Bu değişiklik genel depo/tesis HIGH/LOW olaylarını da susturur; ayrı %92 depo değeri ölçümü hâlâ mevcut değildir.

Trend bazen aynı dakika içinde üretilen ayrı OCCURRED/CLEARED olaylarına aynı metin ve cihaz saatini verir. Önceki güvenilir listeyle ortak sıra karşılaştırılarak yeni eklenen satırlar ayırt edilir. Sadece aynı fanın doğrulanmış yeni gelen alarm/reset/clear olayları için kimliği aynı olsa bile işlem yapılabilir; mevcut reset/clear tek seferlik yeniden uyarı koşulları aynen uygulanır. Aynı liste yeniden okunursa veya güvenilir ortak sıra yoksa eski kayıtlar yeniden çalınmaz. Kayıt saati dışında hiçbir fark olmayan ve sırası doğrulanamayan olaylar güvenilir biçimde ayırt edilemez. Son okuma denetimi önceki bilinen kaydın ilk kararını da gösterebilir; eski hafıza silinmez. Bot saha ekipmanına müdahale etmez.


## 0.6.2 — 0.5.2 alarm kapsamını geri getirir

Kullanıcının çalışan EXE dosyası 0.5.2 olarak doğrulandı. O sürümdeki yapılandırılmış OCCURRED/CLEARED olaylarını ekipman adı/kodu kısıtlaması olmadan tanıma yaklaşımı geri getirildi. Ekipman adı yalnız grubu belirler. Sıradan HIGH/LOW ölçümleri, filtre/HEPA, IGK pompası, normal durum/komut/geri besleme, kayıt ve tekrarlayan genel 963 Supervisor Deaf Ethernet Node mesajları sessizdir. Açık arıza noktası sayısal olarak kodlansa bile arıza olarak kabul edilir. Gerçek OCCURRED olup tanınmayan nokta adları da artık kapsam içindedir; sahaya özgü başka istenmeyen yapılandırılmış alarm varsa yalnız o kayıt türü ayrıca hariç tutulabilir. Eski hafıza ve ASP/VANT reset/clear sonrası yeniden alarm kuralları korunur. Önceki filtreyle yanlışlıkla aktif fakat sessiz kaydedilmiş bir olay için sadece aynı kaynaktan doğrulanmış yeni farklı OCCURRED satırı bir kez bildirilir; eski satırlar yeniden çalınmaz.

Hızlı (2 saniyeden kısa) tutarlılık kontrolünde listenin okuma sırasında değiştiği kesinleşirse, hatalı/eksik veri işlenmeden 5 saniye sonra yalnız bir tekrar denenir. Normal 45 saniye okuma aralığı, tek tam tarama, yavaşlık/zaman aşımı koruması ve gerçek hata sonrası 90 saniye bekleme korunur. Ardışık tekrar da başarısızsa olağan hata koruması uygulanır. Gerçek Trend performansı, ses çıkışı ve canlı olaylar saha bilgisayarında ayrıca doğrulanmalıdır. Bu yardımcı yazılım ana alarm sisteminin yerine geçmez.


## 0.6.3 — DONMA ve ARIZA metin uyarısı

Yeni okunan kaydın ekipman adı veya açıklaması DONMA/ARIZA içeriyorsa artık OCCURRED şartı yoktur. Örneğin DONMA RESET ve açıklamada `W14 changed from Off to On` yer alan uzaktan komut kaydı ilk kez görülünce sesli ve görsel bir **kelime uyarısı** verir. Açıklamadaki `On to Off` geçişi ve yönü belirsiz uzaktan komut uyarı üretmez. Bu uyarı gerçek aktif arıza veya başarılı reset kanıtı değildir; bilinen aktif arızalar listesine eklenmez. Açık CLEARED/düzelme, ARIZA YOK/DONMA YOK, rutin otomatik veri kaydı, önceki filtre/IGK pompa istisnaları ve sıradan HIGH/LOW sessiz kalır. Aynı kaynak/nokta/kelime için günlük susturma uygulanır; aynı satır tekrar okununca ötmez, hafıza yeniden açılışta korunur. İlk bağlantının mevcut kayıtları sessiz başlangıç hafızasına alınır. Önceden işlenmiş eski satırlar yükseltme sonrası tekrar bildirilmez. ASP/VANT reset sonrası gerçek yeni OCCURRED ayrı bildirim olmaya devam eder. Kaynak okuma ve performans koruması değişmedi. Canlı Trend bağlantısı ve ses saha bilgisayarında doğrulanmalıdır.


## 0.6.4 — Ana tesis ARIZA ve ısıtıcı ALARM/TIMEOUT

Ana tesis ekranındaki kazan, chiller, kule fanları, GEN, absorbsiyon chiller, HEX, AKT ve su depoları gibi ekipmanlarda ARIZA kelimesi tek başına yeterlidir; ek DONMA veya OCCURRED şartı yoktur. ARIZA YOK ve On to Off sessizdir. Önceki DONMA/ARIZA kuralına dokunulmadan, elektrikli ısıtıcı etiketiyle ALARM/TIMEOUT kayıtları ve belirtilen klima/fan/FK/egzoz ALARM kayıtları da kelime uyarısına dahil edildi. Normal FK geri beslemesi, ayar/set noktası, start/stop, filtre ve IGK pompa istisnaları ile mevcut hafıza/ses ve okuma koruması korunur. Bu uygulama şemadaki görsel etiketlerin kendisini değil, Trend'in merkezi Incoming Alarms listesinde üretilen kayıtları okur. Yeni olay üretmeyen mevcut kırmızı saha göstergeleri ve yüzde 92 depo canlı ölçümü bu kaynakla doğrudan izlenemez. Gerçek sahada doğrulama yapılana dek yardımcı izleme asli alarm sisteminin yerine geçmez.
