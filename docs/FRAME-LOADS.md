# Çubuk yükleri: düzgün yayılı ve tekil

1. **Seç** moduna geçin ve modelde çubuğa tıklayın. Ctrl ile çubuk
   ekleyin/çıkarın; Shift+tıkla ile seçime ekleyin. Üstte çubuk sayısını doğrulayın.
2. **Ata → Çubuk yükleri → Düzgün yayılı…** veya **Tekil (çubuk içi)…**.
3. Açılır listeden yük paternini, yönü ve işlemi seçin; büyüklüğü girin.
   Formda elle çubuk numarası veya patern adı yazılmaz. **Uygula** ve **Çöz**.
4. **Değiştir** (varsayılan) ve **Kaldır**, sadece seçili çubukların seçili
   patern ve seçili yük türündeki atamalarını etkiler. **Mevcuda ekle**
   önceki yükleri korur. **Ctrl+Z** yeni işlemi tek adımda geri alır.

**Düzgün yayılı** yük kN/m cinsinden tam çubuk boyunca ve gerçek uzunluk
başınadır; yatay izdüşüm başına değildir. **Tekil** yük kN cinsindendir;
I ucundan göreli x/L, 0 ile 1 arasında olmalıdır. Çubuk ucuna kuvvet
atamak için düğüm yükünü kullanın.

**Yerçekimi** yönünde pozitif büyüklük global −Z'dir; yukarı kuvvet için
**Global Z** yönünde pozitif büyüklük kullanın. Global ve yerel eksenlerde
işaret seçilen eksenin yönüne göredir. Global yükler çözüm öncesi güncel
çubuk eksenlerine dönüştürülür, bu yüzden geometri değişince global yön
değişmez. Eski sürüm 1 modellerindeki yerel yükler korunur; global çubuk
yükü içeren yeni dosyalar şema sürümü 2'dir ve eski uygulama bunları açmaz.

Kapsam: doğrusal düzgün yayılı ve çubuk içi noktasal kuvvetler. Moment
yükleri, üçgen/trapez yükleri, alan yükleri ve yönetmelik kontrolleri
bu adımda yoktur.

**Sentetik doğrulama:** 3 m yatay ve 13 m eğik iki konsol;
gerçek uzunluk başına 4 kN/m yerçekimi kuvveti için düşey mesnet
tepkileri +12 ve +52 kN. 13 m eğik çubukta Mx +104 ve My −78 kNm;
bağımsız kuvvet-moment dengesi ile aynı. Tekil yükün yerel/global
dönüşümü, kapsam ve geri alma ayrıca sınandı.

Arayüz akışı için başvuru:
[CSI düzgün yayılı yük](https://docs.csiamerica.com/help-files/sap/Menus/Assign/Fame_Loads/Frame_Loads_Distributed.htm),
[CSI tekil yük](https://docs.csiamerica.com/help-files/sap/Menus/Assign/Fame_Loads/Frame_Loads_Point.htm).
