# Pil göstergeleri, ikinci tur: tek menü çubuğu öğesi, cihaz simgeli tepsi ikonları — tasarım

Tarih: 2026-11-26 · Durum: onaylandı, uygulandı · Önceki tasarım: `2026-11-19-battery-indicators-design.md`

## Amaç ve neden

`v0.3.0-beta.2` denemesinden çıkanlar:

- Windows tepsisindeki çıplak sayı hangi cihaza ait olduğunu söylemiyor; ancak üzerine gelince anlaşılıyor.
- Mac'te pil şeridi InputBridge ikonundan ayrı bir öğe; kullanıcı tek öğe istiyor. Örnek: sistem izleme
  uygulamalarının menü çubuğu öğesi. Solda uygulama ikonu, sağında sütunlar var; her sütunda üstte küçük
  etiket, altta büyük değer.
- Mac'te klavye hiç görünmedi. Giriş İzleme açık, sebep henüz bilinmiyor.
- Bağlantısı kopan cihaz soluk gösterilmesin, doğrudan silinsin; geri gelince yeniden çizilsin.
  Kullanıcının masasında klavye, trackpad ve AirPods Mac'e Bluetooth ile bağlı. Klavye Windows'a geçince
  Mac'teki Bluetooth bağlantısı kopar.

## Hedefler

**Mac menü çubuğu: tek öğe**

```
[InputBridge]   ⌨      ▭      🎧L    🎧R    ◫
               82%    64%    90%    85%    60%
```

- Solda InputBridge ikonu var; güncelleme rozeti bugünkü gibi. Sağında bağlı her cihaz için bir sütun.
- Sütunun üstünde SF Symbol var: klavye, trackpad, mouse, AirPods sol/sağ (`airpod.left`/`airpod.right`)
  ve kutu. Altında yüzde.
- Yüzde 15 ve altı kırmızı. Şarj olurken üst satırda simgenin yanında küçük bir şimşek.
- Renkler menü çubuğunun açık/koyu görünümüne uyar; duvar kâğıdına göre değişen menü çubuğu da buna dahil.
- Tıklama bugünkü InputBridge panelini açar. Ayrı pil öğesi yok.
- **"Show battery levels"** seçeneği kalır, varsayılanı açık. Kapalıyken yalnızca ikon görünür.
- **Yeni seçenek: AirPods ayrı ya da tek.** Varsayılan ayrı: sol, sağ ve kutu üç sütun.
  - Tek gösterimde tek sütun olur. Simge `airpods`, değer iki kulaklıktan düşük olanı.
  - Kutu tek gösterimde gizlenir. İpucu metni yine hepsini listeler.
  - Seçenek Ayarlar → Devices'ta, pil anahtarının altında durur. Mac'e özgüdür; Windows AirPods okumuyor.

**Windows tepsisi: cihaz simgeli ikon (önceki tasarım turundaki A seçeneği)**

- Her cihaz ayrı tepsi ikonu olarak kalır. Üst yarıda cihaz simgesi (klavye, mouse, kulaklık, diğer),
  alt yarıda yüzde.
- 16, 20, 24 ve 32 px boyutlarında okunur kalmalı.
- Yüzde 15 ve altı kırmızı, şarjda şimşek. Soluk ton kalkar.
- **"Show battery levels in the taskbar"** kalır, varsayılanı açık.

**Paylaşım kaldırılır**

Her makine yalnızca kendine bağlı cihazları gösterir. Bu yüzden şunlar kalkar:

- `GET`/`POST /api/battery`
- Mac'in klavye okumasını göndermesi ve Windows'takini çekmesi
- 60 saniyelik uzak sorgu
- Uyku ve kapanışta gönderilen boş liste
- Windows'taki uzak okuma birleştirmesi ve 11 dakikalık süre aşımı
- `PROTOCOL.md`'deki pil bölümü

Eski bir Mac yeni Windows'a sorarsa 404 alır; Mac bunu zaten "okuma yok" sayıyor.

**Hatalar**

- **Windows, kablolu cihaz.** G915 kabloyla PC'ye bağlıyken `046D:C343` doğrudan cihazdır, alıcı değildir.
  Her slot sorgusuna yanıt verdiği için 6 kopya okunuyor. Kablolu bir HID++ cihazı tek cihaz olarak
  okunmalı, aynı okuma bir kez görünmeli.
- **Mac, Bluetooth klavye.** Pil okumasının her adımı `os.Logger` ile kaydedilir (`subsystem
  com.inputbridge.mac`, `category battery`). Kaydedilenler: eşleşen cihaz, izin durumu, bulunan özellik
  ve hata. Böylece bir sonraki denemede `log show` sebebi gösterir. Kök neden bulununca ayrıca düzeltilir.

## Hedef dışı

- PRO X 2 kulaklık okuma: kendine özgü protokol kullanıyor (önceki tasarımda "Riskler").
- Mac'te Windows'a bağlı cihazları gösterme.

## Yaklaşım seçenekleri (Mac menü çubuğu)

1. **SwiftUI `MenuBarExtra` etiketini tek resim olarak çizmek.** En küçük değişiklik. Ama SwiftUI resmi
   durum çubuğu düğmesine nasıl verdiğini garanti etmiyor. Renkli, iki satırlı bir resmin menü çubuğu
   görünümüne uyacağı doğrulanamıyor.
2. **Kendi `NSStatusItem`'ımız (seçilen).**
   - Düğmenin içine çizim yapan bir `NSView` konur. Bu görünüm `labelColor` ile çizer ve görünüm
     değişince yeniden çizilir; sistem izleme uygulamaları da böyle çalışır.
   - Panel aynı SwiftUI `MenuBarPanel` görünümüyle bir `NSPopover` (`.transient`) içinde açılır.
   - Ayarlar penceresi de AppKit'ten açılan bir `NSWindow` + `NSHostingController(SetupView)` olur. Böylece
     SwiftUI `openWindow` bağımlılığı kalkar.
   - `MenuBarExtra` ve `Window` sahneleri kaldırılır. Uygulama `@NSApplicationDelegateAdaptor` ile kurulur.
3. **`MenuBarExtra`'nın gizli `NSStatusItem`'ına erişmek.** Özel API'ye dayanır, kırılgan; elendi.

Kullanıcı sonucu tarif etti, nasıl yapılacağını bize bıraktı. 2 numara Claude'un tercihidir.

## Yapıcıya bırakılanlar

- Simgelerin piksel çizimi ve yazı tipi boyutları.
- Popover'ın açılıp kapanma ayrıntıları.
- Kayıt mesajlarının metni.
- Kablolu cihazı tanıma yöntemi:
  - receiver register'ına yanıt vermeyen koleksiyon,
  - ürün kimliği listesi,
  - ya da aynı cihazın tüm slotlarda yanıt vermesi.

## Doğrulama

- Saf mantık birim testleriyle doğrulanır: sütun ve tepsi düzeni, AirPods tek/ayrı, kablolu cihazın tekilleşmesi.
- Görsel sonuç beta'da kullanıcının Mac'inde ve Windows'unda kontrol edilir.
- Kontrol listesi:
  - açık ve koyu menü çubuğu,
  - dar menü çubuğu,
  - ayar anahtarları,
  - Bluetooth bağlantısı kopunca sütunun silinmesi.

## Mac'te doğrulama (2026-11-28)

Uygulama gerçek bir Mac'te derlenip çalıştırıldı; menü çubuğu ekran görüntüleriyle karşılaştırıldı.

**Bulunan kök nedenler**

- **G915 görünmüyordu.** Giriş İzleme kaydı eski, ad-hoc imzalı bir derlemeye aitti (`tccd`: "Failed to match
  existing code requirement"). Ayarlarda açık görünse de Developer ID imzalı uygulama reddediliyordu.
  `tccutil reset ListenEvent com.inputbridge.mac` ve yeniden izin ile düzeldi. Ayarlar → Devices artık izin durumunu
  gösterir ve izin istemeye yarar.
- **İzin verildikten sonra da HID++ açılamıyor.** Karabiner-Elements değiştirdiği klavyeyi tek başına tutar
  (`kIOReturnExclusiveAccess`). Bu durumda şarj şimşeği ve Mac → Windows klavye geçişi çalışmaz; kayıt ve hata
  mesajı bunu söyler. Karabiner'de G915 için "Modify events" kapatılınca çalışır.
- **Yüzde yine de görünür.** G915 Bluetooth LE ile bağlı; `system_profiler` "Battery Level" değerini izin
  gerektirmeden verir. HID++ okuması mümkünse onu geçer.
- **AirPods hiç okunmuyordu.** `system_profiler` Türkçe bölge ayarında `%80` yazar (`LC_ALL=C` ile de).
- **Kopma geç fark ediliyordu.** BLE cihazlar IOBluetooth bildirimi göndermez; IOKit HID bildirimleri eklendi.
  Ölçüm: kopmadan ~1 sn sonra sütun gider, dönüşten ~5,5 sn sonra gelir.

**Görünüm**

- Yüzde 13 pt; sütunlar Stats'ınkilerle aynı satırda (piksel ölçümü). Sol/sağ kulaklık simgeleri menü çubuğu
  boyutunda ayırt edilemediği için yanlarına "L"/"R" harfi eklendi.

**Kontrol listesi**

- Koyu menü çubuğu ve koyu duvar kâğıdı üstünde açık mod: ekranda doğrulandı. Açık renk menü çubuğu: ekran
  dışı çizimle doğrulandı (açık duvar kâğıdı yoktu).
- Tıkla aç, tekrar tıkla kapat (yeniden açılmaz), ⌘, ayarlar, "Show battery levels", Bluetooth kopması: ekranda
  doğrulandı. AirPods tek/ayrı ile düşük ve şarj tonları: sahte okumalarla ekranda doğrulandı (AirPods bağlı değildi).
- Çentikli ekran: bu Mac'te yok, denenmedi.

## İkinci Mac turu (2026-11-30)

- **Düzen değişti.** Kullanıcı beta.4'te üstteki simgeleri çok küçük buldu. Her cihaz artık tek satırda: 13 pt simge,
  yanında yüzde (`⌨ 80%`, `🎧 L 75%`, `▭ 96% ⚡`). Yukarıdaki "üstte simge, altta yüzde" tarifinin yerini alır.
- **Birincil kaynak: macOS'un aksesuar güç kaynakları** (`pmset -g accps`'in ve sistemin Bluetooth pil göstergesinin
  listesi). G915'i (`system_profiler` BLE seviyesini yalnızca ara sıra listeliyor), AirPods kulaklık ve kutusunu,
  trackpad'i şarj durumuyla birlikte izin gerektirmeden verir. `IOPSCopyPowerSourcesByType` açık başlıklarda yok;
  `dlsym` ile aranır, bulunamaz ya da liste boşsa IORegistry ve `system_profiler` okunur.
- **AirPods kutudayken.** Liste onları son seviyeleriyle tutmaya devam eder; Mac'le eşleşmiş ama bağlı olmayan bir
  Bluetooth cihazının adını taşıyan okuma gösterilmez. Ölçüm: bağlantıdan ~5 sn sonra görünür, kopmadan ~1 sn sonra gider.

## Windows simge boyutu (2026-12-01)

- Kullanıcı Windows tepsisindeki cihaz simgelerini de çok küçük buldu. Tepsi ikonu sabit bir kare (`SM_CXSMICON`,
  %100 ölçekte 16 px) olduğundan Mac'teki gibi yan yana dizilemiyor; kullanıcı tek kareyi korumayı ve simgeyi
  büyütmeyi seçti (cihaz başına iki ikon ve aynı karede yan yana seçenekleri reddedildi).
- Üst satır ikonun yarısı oldu: 16 px'te simge 8, boşluk 1, yüzde 7 px (önce 6/1/9). 20: 10/1/9, 24: 12/2/10,
  32: 16/2/14. Rakamlar küçüldü; kullanıcının Windows'unda okunurluğu kontrol edilecek.
- **Beta.6 sonrası:** 7 px rakamlar Windows'ta okunmadı. Kullanıcı yüzdeyi ikondan çıkarmayı seçti: simge ikonun
  tamamını kaplıyor, yüzde yalnızca üzerine gelince açılan ipucunda (`G915 TKL — 80%`). Düşük pil simgeyi kırmızı
  yapar; şarj olurken sağ alt çeyrekte simgeden oyulmuş bir şimşek durur.
- **Beta.7 sonrası:** Bazı simgeler bulanık göründü (ölçek %100, monitörler aynı ölçekte; yani DPI değil). Sebep,
  16 px'te 1 px'lik kavislerin (fare gövdesi, kulaklık bandı) yumuşatılıp gri piksellere dönmesiydi. 16 px'te simgeler
  ve şimşek artık elle çizilmiş piksel haritaları (`PixelGlyphs`): her piksel ya tam opak ya tam saydam. 20 px ve
  üstü vektör çizimde kaldı.
- **Beta.8 sonrası:** Kullanıcı tepside de ayarlar penceresinin simge yazı tipini istedi. Simgeler artık Segoe Fluent
  Icons'tan (Windows 10'da aynı kodlarla Segoe MDL2 Assets) çiziliyor: klavye `E765`, fare `E962`, kulaklık `E7F6`,
  trackpad `EFA5`, diğerleri pil `E83F`, şarj şimşeği `E945`. Yazı tipinin ipuçlarıyla (`AntiAliasGridFit`) çizilip
  tam piksele hizalanıyor; elle çizilmiş piksel haritaları ve vektör şekiller kaldırıldı.
- **Beta.9 sonrası:** Kullanıcının ekran görüntüsünde (%100) simgeler 1:1 çiziliyordu; ana çizgiler sistem
  simgelerindeki gibi tam beyaz 1 px idi. Fark, klavye tuşlarının çevresindeki ~%10'luk soluk hale ve farenin alt
  kavisindeki yarı saydam piksellerdeydi. Çizimden sonra alfa ≤63 olan pikseller temizleniyor, ≥192 olanlar tam opak
  yapılıyor; aradaki kavis pikselleri kalıyor.
- **Beta.10 sonrası:** Kullanıcı Fluent UI System Icons'un SVG'lerini istedi. Bu simgeler her boyut (16, 20, 24, 32)
  için ayrı çizilmiş, çizgileri o boyutta tam piksele oturuyor; yazı tipi ipuçlarına gerek kalmıyor. Yol verileri
  `FluentIcons.cs`'e gömüldü (`@fluentui/svg-icons` 1.1.347, MIT; bildirim `THIRD-PARTY-NOTICES.md`'de) ve `SvgPath`
  ile GDI+ yollarına çevriliyor (`PixelOffsetMode.Half`: SVG'deki gibi piksel 0..1'i kaplar). Klavye `keyboard`,
  kulaklık `headphones`, trackpad `hand_point` (Mac'teki el simgesinin karşılığı), diğerleri `battery_10`, şimşek
  `flash` (dolu). Fluent'te tek başına fare olmadığı için fare, `keyboard_mouse`'taki fareden aynı çizgi
  kalınlıklarıyla dört boyutta yeniden çizildi; ortadaki dikiş tam piksele denk gelsin diye genişliği tek sayı.
  Tam karşılığı olmayan boyutlarda tam katı büyütülür (32 px klavye = 16 px × 2), olmazsa iki katı yarıya indirilir
  (8 px şimşek = 16 px ÷ 2). Alfa temizliği (≤63 / ≥192) kaldı.
- **Beta.11 sonrası:** Kullanıcı 1 px'lik çizgi (regular) simgeleri tepside çok kötü buldu ve dolu (filled) simge
  istedi. Klavye, kulaklık, el ve şimşek artık Fluent'in `_filled` çizimleri. Fare dolu gövde, düğme dikişi oyuk
  (Fluent'in `keyboard_mouse_*_filled` faresi gibi). "Diğer" `battery_10_regular`'da kaldı: `battery_10_filled` 16
  px'te bulanıklaşan kalın, içi boş bir kabuk; regular olan zaten dolu pil gibi görünüyor.
- **Dolu simgelerden sonra (2026-12-02, Windows'ta ölçüldü):** Asıl sorun çizimde değil, ikon oluşturmadaydı.
  `Bitmap.GetHicon` alfayı doğru koruyor ama renk bitlerini alfa ile önceden çarpılmış (premultiplied) yazıyor;
  Windows ikonun rengini düz alfa sayıp bir kez daha çarpıyor. Sonuç: beyaz ve kırmızı simgelerde her yarı saydam
  kenar pikseli koyulaşıyordu (koyu görev çubuğunda kulaklık bandında alfa 191 olan piksel 198 yerine 150, alfa 80
  olan 102 yerine 47). Siyah simgeler (açık tema) etkilenmiyordu, çünkü 0'ı çarpmak bir şey değiştirmiyor.
  Kanıtlar:
  - `GetIconInfo` ile okunan renk bitleri (A=80'de RGB 80,80,80; olması gereken 255,255,255).
  - `DrawIconEx` çıktısı: en büyük hata 65 seviye; düz alfalı DIB'de 1.
  - Gerçek tepsinin (taşma menüsü) ekran görüntüsü. Aynı simge iki yoldan eklendi ve pikseller iki modele uyduruldu.
    `GetHicon`, "iki kez çarpılmış" modeline ortalama 0,8 seviye hatayla uyuyor; düz alfa modelinden 7,0 sapıyor.
    Yeni yol düz alfa modeline ortalama 1,0 hatayla uyuyor.
  - Boyut sorunu yok: tepsi %100'de 16 px ikonu yeniden ölçeklemeden 1:1 çiziyor (pikseller tam sayı bir ofsette
    oturuyor).
  - `Draw_WritesPreviewPngs` çıktıları (GDI+) temizdi: delikler ve winding doğru, yalnızca kavislerde beklenen
    yarı saydam pikseller var.
  Düzeltme: ikonlar artık `AlphaIcon.FromBitmap` ile, düz ARGB tutan 32 bpp bir DIB section'dan `CreateIconIndirect`
  ile oluşturuluyor. Tamamen saydam pikseller için bir AND maskesi de ekleniyor. Ana tepsi simgesinin güncelleme
  rozeti (`AppIcons.CreateBadgedIcon`) de aynı hatayı taşıdığı için aynı yolu kullanıyor. Testler simgeyi
  `DrawIconEx` ile koyu (0x20) ve açık (0xF3) zemine çizip her pikseli düz alfa karışımıyla (±1) karşılaştırıyor.
  Alfa temizliği (≤63 / ≥192) olduğu gibi kaldı; bu ölçümler onu değiştirmek için bir sebep göstermedi.

## Windows: Logitech kulaklık (PRO X 2 LIGHTSPEED, 2026-12-03)

- Kullanıcının PRO X 2 LIGHTSPEED kulaklığı (046d:0af7) Windows'ta görünmüyordu. Pil kaynağı yalnızca 0xFF00
  kullanım sayfasındaki HID++ koleksiyonlarını tarıyor; kulaklığın kendi alıcısı ise MI_03'te 0x000C (medya),
  0xFF13 ve 0xFFA0 koleksiyonları sunuyor ve HID++ konuşmuyor.
- Protokol, G HUB'ın 0xFFA0 üzerinden aldığı yanıtlar pasif dinlenerek (Windows'ta giriş raporları her açan uygulamaya
  kopyalanıyor) ve Linux'a önerilen `logitech-headset` pil sürücüsü yamasından (HeadsetControl'a dayanıyor)
  çıkarıldı. Rapor kimliği 0x51, 64 bayt. Alıcının 3 numaralı özelliği mesajı kulaklığa iletiyor. İstek
  `51 08 00 03 1C 00 03 00 04 0C`: kulaklık özelliği 4, fonksiyon 0, yazılım kimliği C (G HUB E kullanıyor).
  Yanıt `51 0B 00 03 10 00 06 00 04 0C <yüzde> <yüzde> <durum>`; durum 2 ise şarj oluyor. Alıcı her iletimi
  `51 03 00 03 1C` ile onaylıyor. Gerçek cihazda ölçüldü: yanıt ~20-60 ms'de geliyor (%34, %33, durum 0).
- `LogitechHeadsetBatterySource` alıcının 0xFFA0 koleksiyonunu bir kez açıyor, dakikada bir soruyor. G HUB'ın
  sorgularına gelen yanıtları da okuyup okumayı hemen güncelliyor. Kulaklık 3 sn içinde yanıt vermezse, pil
  isteğine hata dönerse ya da "kapandı" çerçevesi gelirse (`51 05 …`, 6. bayt 0) okuma kalkıyor, simge gizleniyor.
  Alıcı çıkarılınca da okuma siliniyor. Desteklenen model tablosunda şimdilik yalnızca 0x0AF7 var.
- Doğrulandı: `InputBridge.exe --battery-dump` gerçek cihazdan %33 okudu.
- Doğrulanmadı: şarj durumu ve kulaklık kapalıyken ne geldiği. 3 dakikalık kayıtta kablo takılmadı, kulaklık
  kapanmadı; bu değerler Linux yamasından alındı. Zaman aşımı bu durumu her hâlükârda kapsıyor.
