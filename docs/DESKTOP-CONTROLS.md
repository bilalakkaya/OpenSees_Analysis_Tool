# Masaüstü: çoklu düğüm ve mesnet

- **Esc**: çizim modundan Seç moduna döner; bekleyen ilk uç varsa iptal
  eder. Açık bir düzenleme penceresi veya giriş alanındayken çizim moduna
  müdahale etmez.
- **Tıkla**: tek düğüm veya çubuk. **Ctrl+tıkla**: düğümü seçime ekler
  veya seçimden çıkarır. **Shift+tıkla**: düğümü seçime ekler.
  **Shift+sürükle**: kutu içindeki görünür düğümleri seçime ekler.
- **Mesnet ata…**: üstteki düğüm sayısını kontrol edin. **Ankastre**
  altı serbestliği kısıtlar, **Serbest** kısıt bırakmaz; kutularla
  UX, UY, UZ, RX, RY, RZ ayrı ayrı seçilebilir. Karışık mevcut koşullar
  açık tercih yapılana kadar değişmez. X, Y, Z koordinatları bu işlemde
  değiştirilmez. **Uygula** ve **Çöz**.
- **Ctrl+Z**, son toplu mesneti tek adımda geri alır. Birden çok düğüm
  seçiliyken Sil kısayolu bu düğümleri silmez.
- Eski tablodaki mesnet alanı hâlâ altı karakter bekler:
  ankastre 111111, serbest 000000.

Windows yerel kontrolü: 3 m, iki çubuklu kirişin uçlarına birlikte
ankastre atandı. Ortadaki −10 kN yükte merkez deplasmanı −0,0703125 mm,
her desteğin düşey reaksiyonu +5 kN; analitik sonuçla eşleşti. Bu bir
sentetik regresyon testidir, proje onayı değildir.

## Model geçmişi ve tanımlar

Ctrl+Z model düzenlemesini geri alır; Ctrl+Y yineler. Yeni düzenleme ileri alma
geçmişini sıfırlar. Program açık bir metin kutusunun yerel geri/yineleme
kısayollarını model işlemi olarak yakalamaz. Toplu mesnet ve yükler bir işlemdir.

Tanımla → Malzemeler / Kesitler: önce listeden tanımı seçin, ardından Yeni ekle,
Düzenle veya Kopyala. Birimler alan etiketlerindedir. Mevcut tanım adı doğrudan
değiştirilemez; yeni bir ad için kopyalayın ve çubuk atamasını ayrıca yapın.
Bu pencerelerde hazır profil kataloğu veya CLT tanımı yoktur.
