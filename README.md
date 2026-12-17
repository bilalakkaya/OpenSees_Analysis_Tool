# OpenSees Analysis Tool

**Linear structural analysis and automation with OpenSeesPy.**

Deneysel bir doğrusal elastik 3B çubuk analiz prototipi. Aynı model JSON'u masaüstünde ve komut satırında çalışır. SAP2000 gerekmez. Kaynak deposu; kullanıcı modeli, hazır EXE veya üçüncü taraf çalışma zamanı içermez.

Güncel kaynak ve geliştirme geçmişi: [GitHub](https://github.com/bilalakkaya/OpenSees_Analysis_Tool).

## Windows geliştirici başlangıcı

    py -3.12 -m venv .venv
    .\.venv\Scripts\python.exe -m pip install -r requirements-windows.txt
    .\.venv\Scripts\python.exe app\engine.py
    .\.venv\Scripts\python.exe tests\test_cantilever.py
    .\.venv\Scripts\python.exe app\batch.py samples\cantilever.json .\sonuc.json
    .\.venv\Scripts\python.exe app\server.py --port 8765

Yerel önizleme: http://127.0.0.1:8765. Masaüstü derlemesi ve üçüncü taraf koşulları: [Windows notu](docs/BUILD-WINDOWS.md).

3 m sentetik konsolda −10 kN uç kuvveti, −4,5 mm uç deplasmanı ve tabanda yerel My +30 kNm beklenir. Hesap birimleri kN–m; sonuç gösteriminde mm/MPa ayrı etiketlenir. Doğrusal izotropik dört düğümlü kabuk desteği deneysel olarak mevcuttur; CLT ortotropisi, spektrum, yönetmelik kontrolü ve doğrusal olmayan analiz yoktur.

Pilotlar: [Rhino aktarımı ve 3B önizleme](docs/RHINO-BRIDGE.md), [kabuk doğrulaması](docs/SHELL-VERIFICATION.md), [yerleşim taraması](docs/LAYOUT-SCREENING.md).

## Lisans

Bu deponun özgün kaynak kodu ve belgeleri [MIT](LICENSE) lisansındadır. OpenSees, OpenSeesPy, Python ve Microsoft WebView2 kendi lisanslarına tabidir; bu bağımlılıkların ikilileri ve hazır uygulama paketleri bu depoya dahil değildir.
