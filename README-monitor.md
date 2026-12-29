# Otomasyon Alarm 0.5 — Doğrudan TMS/Explorer şema izleme

Bu sürüm mevcut Trend 963 otomasyonunun yerine geçmez. **Yardımcı izleme aracıdır.** Otomasyon sunucusuna bağlanmaz, giriş yapmaz, komut göndermez, kontrol düğmelerini veya sayfa menülerini otomatik tıklamaz. Alarm ve su deposu seviyelerini yalnızca yetkili personelin açık bıraktığı pencere görüntülerinden okur. Gerçek sistemde kalibrasyon ve test gerekir.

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


## Elektrikli ısıtıcı özel kuralı (0.5)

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
6. Başka ekipman sayfalarının ayrı açık Explorer pencerelerini aynı şekilde ekleyin. Birer pencere farklı sayfaları açık tutabilir. URL Java içinde sayfa geçişinde değişmiyorsa bir URL listesiyle otomatik gezinilemez; bu sürüm Java sayfa geçişine otomatik tıklama yapmaz. Kapalı/açılmamış sayfalara erişim ve gerçek arka plan güncelliği henüz doğrulanmamıştır. Trend'in kendi alarm sistemi ve personel takibi sürmelidir.

Bu sürüm merkezi Trend963Alarm.exe'den ayrıdır. Her iki yardımcıyı eşzamanlı yük bindirecek şekilde çalıştırmadan önce kurum BT/saha yetkilisiyle performansı doğrulayın. Kendi işlevleri dışında kontrol, kumanda, giriş veya oturum işlemi yapmaz.
