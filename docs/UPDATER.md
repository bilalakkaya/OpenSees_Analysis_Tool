# İsteğe bağlı Windows güncellemesi

**Yardım → Güncellemeleri kontrol et…** yalnız tıklandığında kanonik
`bilalakkaya/OpenSees_Analysis_Tool` GitHub sürüm listesini okur. Kararlı
ve önizleme etiketlerini SemVer ile sıralar, taslakları ve eski sürümleri
atlayıp en yeni uygun sürümü ve notunu gösterir. İlk üç sayfa (en fazla 300
sürüm) incelenir. Sadece (v)major.minor.patch ve standart kısa "-önizleme"
etiketleri desteklenir. Hiçbir arka plan sorgusu, indirmesi veya telemetri yoktur.

**Modeli kaydet ve indir…** ayrı onaydır. Açık modele yeni bir yerel JSON
yedek adı seçin; dosya yazılamazsa hiçbir arşiv alınmaz. Uygulama model
dosyasını GitHub'a göndermez. İndirme tamamlanırsa uygulama daha yeni sürümü
`%LOCALAPPDATA%/OpenSeesAnalysisTool/versions/v…` altına ayrı açar.
Mevcut klasörü ve yerel OpenSees önbelleğini değiştirmez. **Klasörü aç?**
ayrı ve isteğe bağlıdır; yeni `CerceveLab.exe` kendiliğinden çalışmaz.
Windows'un imzasız indirme uyarıları korunur. Eski sürüm her zaman önceki
klasörden açılabilir. Başarısız ara indirmeler `.stage-…` klasörlerinde
kalabilir; mevcut dosyalara işlem yapılmaz.

GitHub API'nın yüklenmiş, beklenen ad/depo/yol ve byte sayısındaki Windows
ZIP'i için HTTPS üzerinden verdiği SHA-256 özeti zorunludur. Başlangıç
indirmesi tam bu varlığa gider; yönlendirme yalnız beklenen HTTPS GitHub
release-assets CDN'ine izin verir. ZIP özetinin yanı sıra dosya düzeni,
miktarı, toplam açılımı, tekrarlar, bağlantılar ve yeniden ayrıştırma noktaları
denetlenir; yalnız önceden izinli uygulama dosyaları kabul edilir.
Bu, kanonik GitHub hesabı ve HTTPS'e güvenen bütünlük doğrulamasıdır,
bağımsız yayıncı imzası veya sürüm attestasyonu değildir. Özet, bağlantı,
içerik düzeni veya disk güvenliği doğrulanamazsa kurulum yapılmaz. Arayüz
resmî GitHub Releases bağlantısını isteğe bağlı açar; manuel bakarken de
özeti karşılaştırın. Arşiv biçimi değişirse izin listesi güncellenene dek
bu sürüm yeni arşivi otomatik açmaz.

Ağsız geliştirici doğrulaması: derleyiciye Updater.cs ve
tests/UpdaterSelfTests.cs verin, giriş noktası UpdaterSelfTests;
System.Web.Extensions.dll ve System.IO.Compression.dll referansları gerekir.
Çalıştırırken ilk argüman boş bir test klasörü, ikinci (isteğe bağlı) argüman
önceki resmî Windows ZIP'in yerel kopyasıdır. Native --ui-self-test menü
tıklamasını sayar ama GitHub'a bağlanmaz. Sentetik test dosyaları sürüm
arşivine konmaz.

GitHub birincil belgeler:
[releases](https://docs.github.com/en/rest/releases/releases),
[release assets](https://docs.github.com/en/rest/releases/assets).

İzole Windows taşıma deneyi: yalnız geçici koşucuda v0.5.2 taklit edildi; resmî v0.5.3 önizlemesi GitHub API ve CDN üzerinden alındı. API ve yerel önceki arşiv özeti/boyutu eşleşti; geçici yeni sürüm ayrı açıldı, önceki test klasörü korundu ve indirilen EXE çalıştırılmadı.
