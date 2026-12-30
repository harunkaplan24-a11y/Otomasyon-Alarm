# Otomasyon Alarm 0.8.5 — Doğrudan TSS bağlantı pilotu

0.8.4 saha raporunda Java ağacındaki anonim düğmeler kaydırma kontrolleriyle uyumluydu; ekipman adları ve değerleri doğrulanmadı. Bu sürüm mevcut Explorer köprüsünde Java tıklaması yerine açık, yetkili TMS oturumunda gerçek HTML bağlantılarından doğrudan şema açmayı dener.

1. **Otomatik keşif • Explorer** içinde normal TMS girişi yapın. Ana menü açıkken **Adresle keşfet** deyin. Görüntüleme yetkinizi onaylayın. Adres modu yalnız sayfa görüntüler; kontrol komutu, Java eylemi, form gönderimi, DDC bağlantısı veya fiziksel fare kullanımı yapmaz. Eski Java keşfi ayrı düğmededir ve önceki görüntüleme yetkili hesap şartına tabidir.
2. **TSS bağlantı listesi** açık sayfanın aynı kaynaklı HTML belgelerindeki güvenli sayfa bağlantılarını özetler. Bu işlev Java tuvalindeki gizli bağlantıları çıkarmaz. Doğrulanmış erişim yoksa eski liste korunur. İstenirse yetkili kaynaktan alınan gerçek adresler yerel olarak bir defada eklenebilir: her satır `Menü veya ekipman kodu | gerçek TSS sayfa adresi`. Örnek adres uydurulmaz veya ağ taraması yapılmaz.
3. Adresler yalnız aynı kökenli `/Pages/... .tss` belge yolu, bilinen menü/ekipman adı, izinli sorgu parametreleri ve aynı mevcut oturum koşullarında kullanılır. SID oluşturulmaz veya değiştirilmez. URL ve oturum anahtarı saklanmaz; Görülen kategori/ekipman bağlantıları da yalnızca geçerli oturum belleğinde tutulur; eklenen adres listesi uygulama kapatılınca ya da tekrar Bağlan denince kaybolur. Çakışan veya eksik adreslerde otomatik tıklamaya dönülmez.
4. İki görsel okumada hedef adres ve sayfa kimliği doğrulanmazsa keşif/tarama başarısız sayılır. Doğrudan modda kayıtlı seçim ve saat planı, yerel hafıza, alarm kuralları ve XLSX işlevleri korunur; kapalı/gizli veya bağlantısı olmayan sayfalar kapsanmış sayılmaz.
5. Pencereyi küçültmeyin veya kilitlemeyin; başka uygulamada çalışma sırasında arka plan görüntüsü güncelliği henüz saha testinde doğrulanmadı. Yalnız yardımcı izleme amacıyla kullanın, mevcut hastane alarm sistemi yerine geçmez.

Windows CI aynı kaynak, şema yolu, oturum, parametre, çakışma, liste ve gizlilik kontrolleri, yerel sentetik HTTP sayfasında gerçek Explorer belge geçişi ile mevcut OCR, Java, alarm/Excel ve plan testlerini çalıştırır. Gerçek hastane oturumu, doğrudan TSS erişimi, bütün sayfaların kapsaması ve güncel canlı değerler doğrulanmamıştır.

# Otomasyon Alarm 0.8.4 — Java düğme ve değer tanılaması (salt okunur)

0.8.3 tanılamasında gerçek Explorer köprüsünde Java kökleri okunmuş ancak etiket bulunmamıştır. 0.8.4 artık etiket dışında güvenli düğüm adlarını, açıklamalarını, mevcut erişilebilir metin ve değer arayüzlerinin salt okunur sonuçlarını da sayar. Düğme eylem bayrağı yalnızca metadata olarak gösterilir. Hiçbir Java eylemi çağrılmaz, hiçbir fare/odak/gezinme/ayar değişikliği yapılmaz.

- İki örnek için kök pencere sınıfı, düğüm ve etiket sayısı, buton konum/boyut bilgisi, ad ve eylem bayrağı, sayısal değer okuma sayısı raporlanır. Yalnız önceden bilinen sabit kategori adları (ör. KLIMA SANTRALLERI) yazılır; ekipman kodu, tanınmayan adlar, ham değerler ve özel bilgiler rapora dahil edilmez. Ekipman ve durum sözcükleri kontrol düğmesinde görülürse ayrı ipucu sayılır, canlı alarm olarak değerlendirilmez.
- İki örnekte aynı menü adı bulunsa bile tıklamanın çalıştığı, canlı değerlerin güncel/eşleşmiş olduğu veya tüm sayfaların kapsandığı anlamına gelmez. Aynı kökler tekrar görünebilir. Testin süresi, hedef sınırı ve işleyişi 0.8.3 ile aynıdır.
- **Otomatik keşif • Explorer > Java uyumluluk testi**: önce açık ekipman şemasını seçin, [Bu Explorer köprüsü] hedefinde iki okumayı başlatın. Metni Kopyala ile paylaşın. Önceki OCR, alarm, hafıza, zaman planı ve XLSX işlevleri değişmedi. Windows CI sentetik düğme/metin/değer, gizlilik ve geçersiz hedef kontrolünü çalıştırır; canlı trend tanılamasının yerine geçmez.

# Otomasyon Alarm 0.8.3 — Salt okunur Java Access Bridge tanılaması

Ana ekran veya Otomatik keşif • Explorer içindeki **Java uyumluluk testi** düğmesini açın. Mevcut açık IE/Java şemasını seçin; Explorer köprüsünden açarsanız kendi köprünüz varsayılan seçilir. Giriş ekranında değil, açık ekipman şemasında olduğunuzu onaylayıp **İki okumayı başlat** deyin. Başka uygulamalarla çalışabilirsiniz. Bu yalnız tanılamadır; otomatik tıklama veya alarm izlemesi başlatmaz. Otomatik keşif ile eşzamanlı çalıştırılmaz.

- Mevcut WindowsAccessBridge-32.dll, yerel Windows x86 sistem klasöründe veya Program Files (x86)/Java kurulumlarının bin dizinlerinde aranır. x86 istemci, -32 adlı modern köprü ABI'sindeki 64 bit nesne referanslarını kullanır. Java yüklenmez, jabswitch çalıştırılmaz, güvenlik/registry değiştirilmez. DLL varlığı etkin Java applet erişimi demek değildir.
- İzole alt süreçte Windows mesaj kuyruğu işlenir; hedef pencere ve uygun SunAwt Java çocuklarında isJavaWindow ve doğrudan salt okunur context sorgusu denenir. Düğüm, güvenli etiket ve ekipman/durum ipucu sayıları iki örnekte ayrı raporlanır. Şifre/ düzenlenebilir alanlar atlanır. Ham metin, değer, URL ve ekipman kodu rapora yazılmaz. Parola istenmez.
- Hedefin ön plan durumu okuma başlangıcı/bitişinde ölçülür; iki arka plan örneği sürekli veya güncel veri garantisi değildir. Sınır: örnek başına 140 düğüm, 12 derinlik, 20 aday ve yaklaşık 10 saniye (tek native çağrı uzayabilir); 45 saniye genel süre sınırı ile yalnız test alt süreci sonlandırılır. Normal okumalarda JAB nesne referansları bırakılır, zaman aşımında son örneğin tamamen bitmesi garanti değildir. Ana Trend/Java işlemleri kapatılmaz.
- **Kopyala** ve **TXT kaydet** ile sonuç paylaşılabilir. Sonuçta kök veya etiket bulunamaması, mevcut otomasyonun sağlıklı olduğu anlamına gelmez. Ekipman/durum ipuçları birbiriyle eşleşmiş canlı değerler değildir. Sahada gerçek kaynak henüz doğrulanmadı; 0.8.2 alarm, OCR, saat planı, hafıza ve XLSX kodları korunur.

Windows CI sentetik ABI/okuma/referans bırakma/gizlilik/olumsuz sonuç ve geçersiz hedef testleri yapar. Gerçek JRE, Trend applet, arka plan güncelliği ve bütün sayfalar saha testi gerektirir. API belgesi: https://docs.oracle.com/javase/8/docs/technotes/guides/access/jab/api.html

# Otomasyon Alarm 0.8.2 — Java geçişi ve tanılama düzeltmesi (pilot)

- Ana menü tanındıktan sonra Java tuvaline doğrulanmış hedefli hareket, basma ve bırakma iletileri gönderilir. Fiziksel fare hareket ettirilmez, başka pencereye odak verilmez. Aynı düğmeye yeniden tıklamadan gecikmeli sayfa çizimi dört okumaya kadar beklenir. Geçişi onaylamak için iki geçerli, uyumlu yapısal okuma gerekir. Boş ya da değişmemiş sayfa başarı sayılmaz.
- Otomatik işlem sırasında IE komut dizisi iletişim kutusunun taramayı kilitlemesi engellenir. Bu, site içindeki focus hatasının giderildiği veya Java'nın sayfayı değiştirdiği anlamına gelmez. Giriş aşamasında hata iletişim kutuları görünür kalır. Farklı web adresine veya yeni pencereye yönlendirmeler engellenir; aynı yetkili belgedeki dahili javascript/about:blank geçişleri kabul edilir. Güvenlik ayarları değiştirilmez.
- **Keşif hataları / Tanılama** her durdurulmuş işlemden sonra açılır; Kopyala düğmesiyle son menü, tıklama, okuma ve durdurma nedenleri incelenebilir. Yerel `otomatik_tani.txt` dosyası son işlemi saklar; ekran görüntüsü, giriş şifresi veya tam URL kaydedilmez. Paylaşmadan önce ekipman kodlarını ve metni kontrol edin. Üst menü kaybolursa aynı hatayı diğer bütün kategoriler için tekrarlamak yerine keşif eksik olarak durur.
- Alarm kuralları, ekipman hafızası, XLSX ve zaman planı korunur. Hastane sisteminde yalnız görüntüleme hesabıyla test edin; gerçek Java geçişi ve arka plan güncelliği henüz saha testinde doğrulanmış değildir.

# Otomasyon Alarm 0.8.1 — Otomatik keşif (pilot)

TMS giriş sonrası ana sayfadaki açık mavi üst menü düğmelerini de tanır. Ana Sayfa düğmesi bulunması şart değildir: aynı sırada üç veya daha çok tanınan kategori varsa keşfe o menüden başlanır. Ekipman ve saat listesi panelinin başlangıç ölçüleri düzeltildi. Menü tanınamazsa tanınan üst bağlantılar yazılır.

Ana ekranda **Otomatik keşif • Explorer** açın. TMS adresini yazın ve Java şemasına normal şekilde giriş yapın. Yalnız görüntüleme yetkili oturum kutusunu işaretleyin. Ana sayfa açıkken **Ekipmanları keşfet** seçeneğini çalıştırın. Program turuncu üst menü bağlantılarını, tanınan AHU/KAT bağlantılarını, Navigator düğmelerini ve tanınan ekipman liste kodlarını arar. Her tıklamada geçerli Java tuvali ve bağlantı görüntüsü tekrar doğrulanır. Tanınmayan / çelişkili bağlantılara tıklanmaz. 250 sayfa ve 4 seviyelik güvenlik sınırı vardır. Scroll ile gizli sayfalar ve tanınmayan düzenler garanti edilmez; keşif hatalarını inceleyin. Kutu çizmeden bulunan sayfaları grup filtresinden seçin.

Ekipman / saat listesinde saatler eklenebilir veya dakika aralığı seçilebilir. **Şimdi tara** tek tur çalıştırır; **Planı etkinleştir** her gün seçilen Windows yerel saatlerinde veya tur bittiğinde belirlenen dakika sonra çalıştırır. Plan yalnız uygulama ve TMS oturumu açıkken geçerlidir. X taramayı iptal edip uygulamayı kapatır, önceki kayıtlar silinmez. Bu uygulama Trend 963 veya ortak Java işlemlerini zorla sonlandırmaz. Ana menüde eski elle şablon modu durmaktadır.

İki okumada tanınan alanlar doğrulanırsa yeşil tik gösterilir; bu bütün ekipmanın sağlıklı olduğu anlamına gelmez. Tanınan arıza/alarm/donma durum değerleri, %92 üstü tank ve aynı satırda STOP/NORMAL + >25°C ısıtıcı kuralı desteklenir. Diğer VAV değerleri için onaylı sınırlar olmadan alarm üretilmez. Görüntüde olmayan veya OCR ile güvenilir okunamayan alanlar kapsanmaz. Gerçek Java gezinmesi, gizli pencere güncelliği ve canlı sistem kapsaması sahada doğrulanmalıdır.

Son rapor / XLSX: sorunlu ekipmanlar ve okunamayan sayfalar ilk çalışma sayfasında, tüm okunan kontroller ikinci sayfada. Son rapor ve arşiv, keşif/plan/alarmlar %LOCALAPPDATA%/OtomasyonAlarm içinde saklanır. Kullanıcı adı ve şifre saklanmaz. Tarama çıkıştan sonra çalışmaz.

# Otomasyon Alarm 0.7.2 — Klima Navigator kod okuma düzeltmesi

Renkli menü düğmelerinin kenar çizgileri OCR tarafından karakter olarak okunursa, program kodun ortadaki bölümünü iki farklı ölçekte, kontrastı düzelterek ve sınırlandırılmış karakter kümesiyle okur. Eksik veya çelişkili kod tahmin edilmez; sağdaki listeyi gerçek menüyle karşılaştırın. Kaydetmeden önce görsel doğrulama gerekir. Okunamayan satır numaraları gösterilir.

KS-MH-01 detay ekranı örneğinde Navigator'da 19 satır ve 1 sütun var. Menü çerçevesi ilk KS-MH-01 butonundan son KS-MH-19'a kadar **tüm satırları** içermeli; Navigator başlığını dışarıda bırakın. Üst ekipman başlığı tek satırda KS-MH-01/EF-MH-02/EF-MH-03 gibi birleşik olabilir. Başlığın tamamını kapsayan geniş, ince bir alan seçin. Artık üst başlıktaki ilk KS kodu ve ardından gelen EF kodlarıyla menü kodu doğrulanabilir. Menüde eksik okunan kodlar bildirilir. Şablon test/kaydet düğmeleri sabit alt satıra taşındı. Tarayıcı Görünüm % ayarını önce deneyin (örn. %75); IE yakınlaştırması Java appletini her zaman ölçeklemeyebilir. Bütün durum alanları ekrana sığmadan o alanlar için güvenilir tarama yapılamaz. Yakınlaştırmayı değiştirirseniz şablonu yeni ölçekte tanımlayın. Yalnız aynı düzenli santraller için ortak alan kullanın; bir ve iki aspiratörlü farklı düzenler için ayrı şablon gerekebilir. Gerçek arka plan tıklaması henüz saha testinden geçmedi.

# Otomasyon Alarm 0.7 — Explorer Köprüsü

**Yeni Explorer Köprüsü** düğmesi Windows'un kurulu Internet Explorer WebBrowser/ActiveX motorunu uygulama içinde barındırır. x86 .NET Framework ile derlenmiştir. IE'nin masaüstü uygulaması yerine bu bileşen kullanılır; TMS'nin gerçek Java appletinin bu bileşende yüklenmesi ve otomatik tıklamaya yanıt vermesi hedef bilgisayarda henüz doğrulanmadı. Java ve IE güvenlik ayarlarını düşürmeyin. Uygulama yalnızca kendi EXE'si için IE11 belge modu seçer. TMS'nin çalışması için harici açılır pencere gerekiyorsa bu pilotta açılır pencereler engellenir; bunu hata olarak bildirin.

1. ZIP'i OCR klasörüyle tamamen çıkarın. OtomasyonAlarm.exe → **Explorer Köprüsü**.
2. TMS adresini yazıp **Bağlan**. Parolanızı ve kullanıcı adınızı TMS'nin gerçek giriş ekranına yazın. Yardımcı uygulama parolayı yakalamaz, kaydetmez, giriş işlemi yapmaz. Java şeması görünmüyorsa önce bu durumu çözmek gerekir.
3. Bir klima santralini açın, diğer santrallerin menü bağlantıları görünür olsun. **Yeni şablon**. Sol taraftaki görüntüden sadece değişen ekipman başlığını çerçeveleyin (örn. KS-MH-01) ve **Başlığı seç**. Başlık sol menüdeki sabit kayıt değil, sayfa içindeki ekipman kodu olmalı.
4. Menüde görünen bağlantıların tamamını çerçeveleyin; satır ve sütun sayısını doğru girin → **Menüyü seç ve kodları oku**. Aynı düzenli menüdeki tüm okunabilir kodlar listeye gelir. İstediklerinizi işaretleyin. Sayfa başlığı menü kodundan farklıysa sağdaki başlık sütununda düzeltin.
5. Ortak arıza/donma/ASP/VANT/FK durum kutuları veya depo değerlerini **Durum / depo alanı ekle** ile bir kere seçin. Isıtıcı tablosu için bütün veri gövdesinin 10 sütununu seçin (başlık hariç), satır sayısını girin → **10 sütunlu tabloyu seç**. Her sayfada mahal kodları tekrar okunur; özel kural 25 °C üstü ve STOP veya NORMAL, ek arıza kuralı ayrı. Aynı geometri ve satır sayısıyla uyumlu sayfalar bir şablona alınabilir; farklı düzen için yeni şablon gerekir.
6. **Test et ve kaydet**. Okunan değerler/başlık/menü doğrulanmalıdır. İlk denemede iki ekipmanla başlayın. Oturum yalnız görüntüleme yetkili olmalıdır; program yetkiyi kontrol edemez. Kumanda yetkili hesapta otomatik tıklama kullanmayın.
7. Köprü ekranında şablonu seçin, şablondaki ekipmanlardan birini açın, yalnız görüntüleme kutusunu doğrulayın → **Taramayı başlat**. Bekleme ayarı sayfa yükleme süresi; tekrar 0 ise bir tur, pozitif ise dakika aralığıyla tekrar. Ayrı şablonlar ayrı turlar halinde çalışır. Aktif turda köprü penceresinin boyutunu değiştirmeyin, küçültmeyin ya da kullanmayın. Gömülü Java güncel arka plan görüntüsü veriyorsa ve tıklamayı kabul ediyorsa diğer Windows/TMS pencerelerini kullanabilirsiniz.
8. Tur bittiğinde sonuçlar listelenir. Sağ tık → **Excel olarak kaydet**. Son rapor %LOCALAPPDATA%\OtomasyonAlarm\kopru_son_tur.xlsx. Şablon ve alarm hafızası ayrı yerel JSON dosyalarında kalır.

Otomatik tıklama sadece seçili menü bölgesinin doğrulanmış tek koduna, tarayıcı içindeki Java canvas'a yönlendirilir. Başlık/menü uyuşmazlığı, okunamayan hedef, boyut değişimi veya Java tıklamasının başarısızlığı turun durmasına neden olur. Uygulama menüyü otomatik kaydırmaz ve açılır kategori menülerini kendi keşfetmez. Görüntülerin güncelliği ve arka plan çalışma yeteneği sahada doğrulanmalıdır. Hastane ana alarm sistemi çalışmaya devam etmelidir. Önceki Explorer turu ve sabit pencere modları korunmuştur.

---


# Otomasyon Alarm 0.6 — Explorer turu (saha doğrulaması gereken pilot)

## Bu sürümde iki çalışma biçimi var

**Explorer turu** tek bir ayrı IE penceresinde tanıtılmış menü bağlantılarına sırayla tıklar, belirlediğiniz alanları okur ve tur sonunda rapor verir. **İzlemeyi başlat** eski sabit pencere modudur, sayfa değiştirmez. Bir seferde tek mod çalışır. Uygulama sunucuya giriş yapmaz, oturum süresini uzatmaz ve şifre saklamaz.

**Önemli:** Otomatik tur gerçek fare mesajı gönderir. Hedef bilgisayarınızdaki IE/Java uyumu ve görüntülerin güncelliği doğrulanmamıştır. Gezinmeyi önce test ortamında, yalnızca görüntüleme yetkili hesapla deneyin. Ayrı pencere aynı kullanıcı yetkilerini paylaşabilir. Yetkiyi program denetleyemez. Kumanda, ayar veya reset yetkisi olan kullanıcıda otomatik tur başlatmayın. Turu izleme sisteminin yerine kullanmayın. Ana Trend alarm ve operatör kontrolleri devam etmelidir. Tarama aralarında kısa olaylar kaçabilir. Tüm bildirimler turun sonuna kadar bekler.

## İlk tur

1. ZIP'i eksiksiz çıkarın. ocr klasörünün yanındaki OtomasyonAlarm.exe dosyasını açın. Ayrı Internet Explorer penceresinde tek sekmede giriş yapın. Pencereyi küçültmeyin, boyut ve yakınlaştırmayı sabit tutun.
2. Ana pencerede **Sayfa ekle** ile her sayfayı bir kez tanıtın. Aynı IE penceresinde elle geçiş yaparak her biri için ayrı profil kaydedin. **4 sn sonra görüntü al** ardından eşsiz bir başlık seçin. Sol menüde hep görünen kodları başlık yapmayın. Ölçüm olmadan kaydedilen profil yalnızca geçiş içindir. Benzer sayfalarda **Sayfayı kopyala** kullanın, başlık ve her alanı kontrol edin.
3. Her santralin durum yazısını **Ekipman / ölçüm alanı ekle** ile tanımlayın. Tür olarak Arıza / donma seçin. Isıtıcılarda aşağıdaki toplu tablo tanımını kullanın. **Alanları OCR ile test et** ile gerçek sayıları, kodları, ondalık virgülü ve değerleri karşılaştırın.
4. **Explorer turu** penceresinden tarama için ayırdığınız IE penceresini seçin. **Sıraya ekle** ile örneğin KS-MH-01, KS-MH-02, ısıtıcı menüsü ve T1-K1 sayfalarını sıralayın. Her satırda **Normal yazanları da listele** tercihini kontrol edin. KS- veya Klima Santrali adlı sayfalarda önceden seçilir. Yalnızca tam Normal ifadesi bilgi olarak eklenir. Isıtıcı tablosunda Normal arıza hücreleri tek başına bulgu sayılmaz.
5. Kaynak satırını seçin. Explorer'da o sayfayı açıp uygulamaya geri dönün. **Sonraki bağlantıyı tanıt** ile yalnız bir sonraki sayfayı açan menü yazısını çerçeveleyin ve etiketi aynen girin. Menü butonunun ortasını kapsayın. İzin verilen örnekler KS-MH-02, EF-MH-77, Klima Santralleri, Fanlar, Ana Sayfa, Elektrikli Isıtıcılar ve T1-K1. Bilinmeyen bağlantı adları kabul edilmez. Ara menü varsa ayrıca adım olarak ekleyin. Sadece son adımda tek tur için bağlantı gerekmez.
6. Yükleme süresini sayfaların güncellenmesine göre ayarlayın. **0 dakika** tek turdur. Pozitif değerde sonraki tura kadar bu kadar dakika beklenir. Tekrarda son sayfadan ilkine dönüş bağlantısı da gerekir. **Turu kaydet**. Başlangıçta otomatik tıklama yapılmaz.
7. İlk sayfayı açıp IE'yi küçültmeden arkada bırakın. İlk satırı seçin. **Seçili sayfayı dene (tıklamaz)**. Güncel veriyi elle doğrulayın. Önce sadece iki sayfayla, gözetim altında tek tur deneyin. Yetkiyi kontrol edin. **Turu başlat**. Çalışma sırasında bu IE penceresini kullanmayın. Ana Trend penceresini kullanabilirsiniz. **Durdur** derseniz sürmekte olan okuma tamamlanır, yeni geçişler durur.
8. Tur sonunda **Tur raporu** içinde sağ tıklayın ve **Excel olarak kaydet (.xlsx)** seçin. Tur raporu bulguları, Tüm kontroller ise son okumaları içerir. Son dosya otomatik olarak %LOCALAPPDATA%\\OtomasyonAlarm\\son_tur.xlsx yoluna yazılır ve bir sonraki turda değiştirilir. Arşiv için ayrı adla kaydedin. Tur tanımı tur.json, bağımsız tur hafızası tur_hafiza.json dosyasındadır.

## Sonuçların anlamı

* Her sayfa iki ayrı görüntüyle değerlendirilir. Okunamayan veya birbiriyle çelişen sonuçlar kontrol gerekli olarak listelenir. Başlık, menü, hedef, Java alanı, boyut, oturum ya da pencere doğrulanamazsa otomatik gezinme ve tekrar durur. Bir yanlış geçişin ardından ikinci tıklama denenmez. Rapor eksik olarak işaretlenir. Görüntü doğrulaması verinin güncel olduğunu kanıtlamaz.
* İlk doğrulanan mevcut arıza varsayılan olarak ses çıkarmaz, rapora dahil edilir. Kural düzenleyicisinde ilk kayıt seçeneği kaldırılabilir. Isıtıcı özel sıcaklık uyarısı ilk doğrulamada seslidir. Aynı gün aynı kayıt tekrar çalmaz. Okuma sorunları ayrı uyarıdır. Normal bilgi satırları arıza sesi vermez. Birden çok yeni alarmda tek ses kullanılır, özel ısıtıcı sesi önceliklidir. Tek seferlik tur sonunda sonuç penceresi açılır. Otomatik tekrarda yeni alarm veya izleme hatası olduğunda bildirim gösterilir.
* Otomatik tıklama yalnızca kullanıcı tarafından seçilen IEFrame içindeki jp2launcher / SunAwtCanvas alanına gönderilir. Genel fare imleci hareket ettirilmez. Bazı Java sürümleri kapalı/örtülü pencerelerin görüntüsünü sunmaz veya arka plan tıklamasını kabul etmez. Zorla ön plana getirme, oturum açma veya yetki yükseltme yoktur.


## Sabit pencere modu için ek bilgiler

## Kurulum

GitHub Releases'teki `OtomasyonAlarm.zip` dosyasını indirip **tamamını aynı klasöre çıkarın**. `OtomasyonAlarm.exe` dosyasını açın. Yanındaki `ocr` klasörünü silmeyin. Windows'ta ayrı Tesseract, Python, SQL kurulumu gerekmez. OCR işlemleri tamamen yereldir. Kuruma ait yazılım kullanma kurallarına uyun. Windows 10 1511 üzerinde OCR motorunun çalışması henüz doğrulanmamıştır. Önce örnek ve canlı ekran testlerini yapın.

## İlk sayfayı eklemek

1. Internet Explorer'da otomasyon şemasını açın.
2. Programda **Sayfa ekle** düğmesine basın. Pencereyi seçin ve **4 sn sonra görüntü al** düğmesine basın. Bu süre içinde seçili şemayı öne getirin.
3. Sayfa adı yazın (örn. Isıtma-Soğutma). Görüntüde **sayfaya özgü sabit başlığı** fareyle çerçeveleyin ve başlığın görünen metnini ilgili kutuya aynen yazın. **Seçimi sayfa başlığı yap** düğmesine basın. Başlık, yanlış sayfada veya oturum kapanmışken değer okunmasını önlemeye yardımcı olur.
4. Her ekipmanın yalnızca dinamik durum değerini (örn. “Normal”, “Arıza”, “Arıza YOK”) küçük bir dikdörtgenle seçin. **Ekipman / depo alanı ekle** düğmesinden ekipman adını yazın. Alarm ve normal durum metinlerini ekrana göre düzenleyin. Sabit sütun başlığı veya başka ekipmanın değerini dahil etmeyin.
5. Su deposu için sadece yüzde değerini seçip tür olarak “Su deposu yüzdesi” seçin. Varsayılan sınır %92'dir (tam 92 normal, 92 üzeri alarm).
6. **Alanları OCR ile test et** ile başlık ve her değeri doğrulayın. Okunamayan bir alanı daha sıkı çerçeveleyip yeniden deneyin. Sonra **Sayfayı kaydet**.
7. Diğer AHU, VAV/ısıtıcı, fan vb. sayfalarını farklı pencerelerde açık tutun ve aynı işlemi yapın. Aynı başlıklı Explorer pencereleri, özel sayfa doğrulama alanıyla ayrılır. Aynı sayfanın çift kopyası görünüyorsa tekini bırakın.
8. Ana ekranda **İzlemeyi başlat**. Programı **Gizle** ile görev çubuğu bildirim alanına alın.

## Arka planda çalışma

Program kayıtlı her açık sayfayı sırayla okur. Ekran örtülürse PrintWindow görüntüsü denenir; Internet Explorer/Java bu yöntemde boş ya da eski kare döndürebilir. Bu yöntem canlı bilgisayarda doğrulanmadan arka plan güvenilirliği garanti edilmez. Küçültülen, bulunamayan, başlığı uyuşmayan veya okunamayan sayfalar normal kabul edilmez. Görüntünün uzun süre değişmemesi güncellik uyarısı oluşturur; statik sayfalarda yanlış izleme uyarısı oluşabilir ve süre Ayarlardan değiştirilebilir. Pencere boyutunu ve yakınlaştırmayı değiştirmeyin. Aynı Explorer penceresindeki açılmamış sayfalar otomatik okunamaz; ayrı açık pencereler veya yetkili resmi salt okunur veri kaynağı gerekir.

## Alarm kuralları

- Durum yazısı tanımlı alarm/normal sözlerinden biriyle tam eşleşir; belirsiz OCR reddedilir.
- Aynı durum iki ardışık geçerli taramada görülürse doğrulanır. Eksik okumalar arızayı temizlemez. Yeni alarmda bir ses ve ekran bildirimi; aynı kayıt/aktif durum tekrar çalmaz. İlk özel ısıtıcı sıcaklık alarmı sessize alınmaz; sonraki oturumlarda kalıcı hafıza korunur.
- İlk geçerli mevcut alarm varsayılan olarak sessiz hafızaya alınır; bu seçenek kural bazında değiştirilebilir.
- Yeni alarm sesli uyarır; onaydan sonra devam eden alarm tekrar çalmaz. Aynı gün düzelip yeniden oluşursa sessiz kaydedilir; sonraki gün yeniden oluşursa uyarır.
- %92 üstü depo için aynı kalıcı mantık kullanılır. Üç ayrı ses grubu (ekipman, depo, okuma/izleme) için WAV/MP3 seçilebilir veya Windows sesleri kullanılır.
- Bağlantı/okuma hatası ayrı uyarıdır; alarm hafızası silinmez. Hata düzeldikten sonra tekrar oluşursa yeniden uyarır.
- Ayarlardan Windows başlangıcında otomatik çalışmayı etkinleştirebilirsiniz.

Yerel dosyalar: `%LOCALAPPDATA%\OtomasyonAlarm\ayarlar.json`, `alarm_hafiza.json` (yedekli), `alarm_gecmisi.csv`. Görüntüler geçici yerel dosyalarda işlenip silinir; hiçbir veri gönderilmez. Ayar/hafıza okunamazsa program izlemeyi başlatmaz.

## Güvenli test

Yeni sürümün mevcut Trend 963 ekranında ve hedef Windows sürümünde doğrulanması gerekir. Personel gözetiminde birkaç bilinen normal/alarm durumunun, %92 sınırının, oturum kapanmasının ve örtülmüş/küçültülmüş pencerenin nasıl ele alındığını gözlemleyin. Gerçek ekipman arızası oluşturmak veya kontrol komutu vermek gerekmez.

## Teknoloji

.NET Framework Windows x86 uygulaması. OCR: paketle birlikte dağıtılan Tesseract 5.5.0 (UB Mannheim Windows derlemesi) ve tessdata_fast 4.1.0 Türkçe/İngilizce modelleri. Kaynak ve lisans bilgileri paket içinde. GitHub Windows derlemesi alarm mantığını ve iki örnek OCR alanını test eder. Canlı sistem testinin yerine geçmez.


## Her iki modda elektrikli ısıtıcı özel kuralı

Her mahal için aynı görüntüde ELK ISITICI START-STOP, ELK ISITICI DURUM ve ELK ISITICI UFL SICAKLIĞI okunur:

* Komut STOP (veya eşdeğer kapalı ifadesi) **veya** durum NORMAL / DEVREDE DEĞİL / DURUYOR ise ve üfleme sıcaklığı **25 °C üzerinde** ise özel uyarı oluşur. 25,0 °C uyarı değildir. Start + Devrede iken tek başına 25 °C üzeri bu özel alarmı oluşturmaz. Bu koşul kullanıcının denetim kuralıdır; tek başına ısıtıcı enerjili veya arızalı demek değildir.
* Isıtıcı ARIZA sütunu ayrıca izlenir. Normal/Arıza YOK sessiz; alarm/arıza/timeout uyarır.
* Eşik ayarlanabilir. İlk doğrulanan özel sıcaklık anomalisi varsayılan olarak uyarır; devamında günlük ve kalıcı hafıza uygulanır.
* İki ardışık geçerli okuma gerekir. Belirsiz OCR, yanlış mahal kodu, sayfa başlığı uyuşmazlığı ve eksik alanlar normal sayılmaz.
* Ayarlarda ayrı ısıtıcı sıcaklık alarm sesi seçilebilir (WAV/MP3); ayarlanmadıysa ekipman sesi kullanılır.

### Tabloyu bir seferde tanımlama

1. Ayrı Explorer penceresinde ısıtıcı tablosunu açın. Sayfa ekle > görüntü al. Benzersiz, sabit sayfa başlığını tanımlayın.
2. Gönderilen on sütunlu TMS şablonuna uygun tabloda **yalnız veri gövdesini**, ilk mahal satırından son satıra, MAHAL KODU sütunundan UFL VAV FEEDBACK sonuna kadar çerçeveleyin; sütun başlıklarını dahil etmeyin.
3. Isıtıcı tablosundan toplu ekle > gerçek satır sayısını girin > Satırları oku. Program mahal kodlarını OCR ile okuyarak her satır için özel sıcaklık ve arıza kuralları üretir. Görüntüde çizilen bölgeleri kontrol edin.
4. Alanları OCR ile test et. Her mahal kodunun ve sayısal değerin ekrandakilerle birebir eşleştiğini doğrulayın. Arka plan testiyle iki örtülü görüntü alınır. Görüntülerin ve canlı alanların güncelliğini doğrulayamıyorsanız bu yönteme güvenmeyin.
5. Sayfayı kaydedin. Başka düzenlerde tek tek ısıtıcı kuralı oluşturup üfleme alanı, START-STOP ve DURUM bölgelerini seçebilirsiniz.
6. Tur için aynı IE penceresinde diğer sayfaları sırayla tanıtın. Sabit modda ayrı açık pencereler gerekir.
