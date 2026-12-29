# Otomasyon Alarm 0.3 — Ekran takip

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
- Aynı durum iki ardışık geçerli taramada görülürse doğrulanır. Eksik okumalar arızayı temizlemez.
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
