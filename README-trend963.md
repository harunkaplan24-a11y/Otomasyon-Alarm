# Trend 963 merkezi liste okuma testi 0.4

Bu araç **Alarm and Event Processing** başlıklı Trend 963 Supervisor (SERVER) masaüstü uygulamasında merkezi alarm listesinden veri okunup okunamadığını test eder. Bu sürüm alarm üretmez ve erişim yetkilerini değiştirmez. Windows UI Automation ve Microsoft Active Accessibility kullanır; sunucuya, SQL'e veya Java applet'ine bağlanmaz. Yalnızca yetkili personelin seçtiği açık pencereye bakar. Fare, klavye, kontrol komutu, alarm onayı veya otomatik sayfa gezintisi yoktur.

1. ZIP paketini bütün klasörleriyle çıkarın (OCR klasörü EXE yanında kalmalı). Trend 963'ün kurulu olduğu bilgisayarda kurumun yazılım kullanım kurallarına uygun biçimde EXE'yi açın. Herhangi bir kurulum gerekmez; Windows .NET Framework 4 gerekir. Yönetici yetkisine yükseltmeyin.
2. Trend 963'te **Incoming Alarms** sekmesine geçin. Alarm History anlık bir geçmiş görünümü olabilir; Incoming Alarms canlı gelen kayıtlar için daha uygundur.
3. Test aracında **Alarm and Event Processing** / Trend 963 penceresini seçin. Listede yoksa “Tüm açık pencereleri göster” seçeneğiyle bulun. Giriş/parola ekranında çalıştırmayın.
4. **Doğrudan liste testi** düğmesine basın. 50 saniyeye kadar bekleyin. Doğrudan metin bulunamazsa seçili alarm penceresinin PrintWindow görüntüsü OCR ile denenir.
5. Arka plan sonucu başarısızsa **Ön plan görüntü testi** düğmesine basın. Tamam dedikten sonra 7 saniye içinde Incoming Alarms penceresini elle öne getirin. Pencere açık ve okunur kalsın; başka uygulama veya parola ekranı üzerine gelmesin. Test bitince rapora dönün. Bu sadece görünür ekranın OCR doğrulamasıdır, arka planda çalıştığı anlamına gelmez.
6. Raporda IQ set time, Module label, Description, Controller ve OCCURRED/CLEARED metinleri birlikte görünüyorsa verileri okuyabilme ihtimali vardır. Raporu kaydetmeden/paylaşmadan önce hassas bilgileri gözden geçirin. Uygulama kendiliğinden hiçbir veri yüklemez.

Ekipman sayfalarını açmaya gerek kalmadan merkezde kaydedilen alarm olaylarını okuyabilmek hedeflenmektedir. Bu yöntem yalnızca Trend 963'e gerçekten ulaşmış/kayıt edilmiş olayları kapsayabilir; yapılandırılmamış erken uyarı eşikleri ve tüm anlık sensör değerleri için yetkili desteklenen veri kaynağı gerekir. UI'dan gelen verilerin güncelliği, eksiksizliği ve erişilebilirliği gerçek sistemde henüz doğrulanmamıştır. Personel ve mevcut otomasyon alarm sistemi asıl takip yöntemi olarak çalışmaya devam etmelidir.

## 0.2 değişiklikleri

Sadece görünür Incoming Alarms > List1 alarm listesi hedeflenir. Diğer sekmelerin erişilebilirlik ağacı taranmaz. Windows standart liste kontrolüyse salt okunur satır sayısı da sorgulanır. Doğrudan alarm metni çıkmadığında, zaman yeterliyse yalnız liste bileşeni PrintWindow ile görüntülenip paket içi Türkçe/İngilizce OCR ile okunur. OCR dosyaları yereldir, görüntü geçici dosyadan silinir. OCR sonucu alarmın canlı ve doğru okunduğunu kanıtlamaz: görüntü boş, eski veya eksik olabilir. İki yöntem de başarısızsa kurumun yetkilendirdiği olay dışa aktarımı / salt okunur veri kaynağı değerlendirilmelidir.

## 0.3 değişiklikleri

0.2 sürümünün görünürlük koşulu, 0.1 sürümünde görülen listeyi atlayabiliyordu. 0.3, ControlViewWalker üzerinden isim arar ve IsOffscreen ile eleme yapmaz. Liste HWND bulunmasa da yalnız seçili Alarm and Event Processing penceresinde OCR denemesi yapılır. Pencere arka planda görüntü vermiyorsa kullanıcı tarafından ön plana getirilmiş alarm penceresinin tek görüntüsüyle ayrıca OCR testi yapılabilir. Alarm tablosu başlıkları okunamazsa OCR içeriği alarm sayılmaz. Hiçbir alarm ayarı değiştirilmez; kayıt veya onay silinmez.

## 0.4 değişiklikleri

Trend alarm penceresindeki görünür SysListView32 kontrolleri Win32 ile listelenir. Incoming Alarms üst bileşeni veya uygun başlıklar ile hedef doğrulanır; tek bir 7 sütunlu görünür aday varsa test amaçlı ayrı belirtilir. Standart kontrol için yalnızca işaretçisiz satır sayısı ve başlık sorguları kullanılır. MSAA/UIA doğrudan listeyi okur; başka işlem belleğine erişilmez, yazılmaz, fare/klavye komutu veya alarm onayı gönderilmez. Doğrudan metin alınmazsa önceki arka plan OCR testi çalışır. Kurumun BT onayı olmadan yönetici yetkisi kullanmayın. Eşdeğer yetkili test için yalnız kurumun inceleyip onayladığı paket kullanılmalıdır.
