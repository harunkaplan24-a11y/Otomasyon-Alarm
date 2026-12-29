# Otomasyon Alarm — Java veri okuma testi (0.2)

**Bu sürüm bir teşhis aracıdır, alarm takip sistemi değildir.** Hastanenin mevcut izleme ve alarm prosedürlerine devam edin. Otomasyon sunucusuna komut göndermez, fareyi hareket ettirmez, giriş yapmaz veya menüler arasında gezinmez. Yalnızca Java erişilebilirlik arayüzünden seçtiğiniz pencerenin sunabildiği veriyi bir kez okur.

## Kullanım

1. GitHub Releases bölümündeki `OtomasyonJavaTest.exe` dosyasını indirin (veya ZIP'i çıkarın).
2. Windows 10 64 bit + Java 8 Update 451 32 bit kullanılan otomasyon bilgisayarına, kurumunuzun yazılım kullanma kurallarına uygun olarak kopyalayın. Yönetici olarak çalıştırmayın. Mevcut Java ve otomasyon yazılımını değiştirmeyin.
3. Java Access Bridge etkinleştirildikten sonra otomasyon penceresi yeniden açılmış olmalı. Takibi kesintiye uğratmadan normal prosedürle giriş yapın; giriş ekranında test çalıştırmayın.
4. Isıtma/soğutma veya bir klima santrali şeması açıkken aracı başlatın. Doğru pencereyi seçip **Java verisini oku** düğmesine basın. Test en fazla 35 saniye bekler.
5. Java kökü bulunamazsa **Köprü testi** düğmesine basın. Kısa süreli, tamamen yerel bir Java örnek penceresi açılarak JAB_PROBE_OK etiketi okunmaya çalışılır; gerçek otomasyon değerlerini içermez ve kendi kendine kapanır.
6. Ekipman isimleri ve durum değerleri görünüyorsa Java üzerinden okuma ihtimali vardır. **Raporu kaydet** ile sonucu alın. Raporu göndermeden önce özel bilgileri kontrol edin ve gizleyin.

### Test sonucu nasıl değerlendirilir?

- 0.2 sürümü görünmeyen alt pencereleri de tarar ve gömülü Java HWND'lerine doğrudan, salt okunur bağlanmayı dener.
- Java kökü yoksa erişilebilirlik köprüsü Java applet'i görmemiş olabilir. Bağımsız köprü testi başarılıysa sorun applet entegrasyonu/erişilebilirliği olabilir; o da başarısızsa JAB etkinliği ve Java sürecinin yeniden başlatılması kontrol edilmelidir.
- Java kökü var ama veri satırları yoksa Trend 963 şeması özel çizim olabilir.
- Veri satırları varsa ekipman isimleri ve **değerlerin** gerçekten bulunduğu, bir sonraki sayfa için de doğrulanmalıdır.
- Kısmi okuma, hata veya zaman aşımı "alarm yok" değildir. Test tüm ekipmanlara erişildiğini kanıtlamaz.

Köprü yalnızca yüklü 32 bit Java'nın WindowsAccessBridge-32.dll dosyasından yüklenir. Kaynak kodda sadece okuma fonksiyonları kullanılır. Giriş/parola ve düzenlenebilir alanlar atlanmaya çalışılır; rapor paylaşılmadan önce kontrol edilmelidir. Otomatik internet bağlantısı, kayıt sunucusu, görüntü aktarma veya SQL kurulumu yoktur. Windows üzerinde gerçek Trend 963 ile doğrulama henüz yapılmamıştır.

## Derleme

GitHub Actions Windows .NET Framework C# derleyicisiyle x86 EXE üretir ve yapısal öz test çalıştırır. Kendiniz derlemek için Windows'ta `build.cmd` dosyasını çalıştırabilirsiniz. Yerel build.cmd ile derlenen sürümde gömülü Java örneği bulunmaz; tam test için GitHub sürümünü indirin. Otomasyon bilgisayarında JDK gerekmez.

## Sonraki aşama

Erişim başarıyla doğrulanırsa kalıcı yerel alarm hafızası, tekrar alarm kontrolü, su deposu > %92 kuralı ve ekipman bazlı takip eklenecektir. Görünmeyen sayfaların doğrudan izlenebilmesi henüz doğrulanmamıştır.
