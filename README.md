# Çerçeve Lab

OpenSeesPy ile doğrusal elastik 3B çubuk analizi. Aynı model JSON'u masaüstünde ve komut satırında çalışır. SAP2000 gerekmez. Kaynak deposu; kullanıcı modeli, hazır EXE veya üçüncü taraf çalışma zamanı içermez.

## Windows geliştirici başlangıcı

    py -3.12 -m venv .venv
    .\.venv\Scripts\python.exe -m pip install -r requirements-windows.txt
    .\.venv\Scripts\python.exe app\engine.py
    .\.venv\Scripts\python.exe tests\test_cantilever.py
    .\.venv\Scripts\python.exe app\batch.py samples\cantilever.json .\sonuc.json
    .\.venv\Scripts\python.exe app\server.py --port 8765

Yerel önizleme: http://127.0.0.1:8765. Masaüstü derlemesi ve üçüncü taraf koşulları: [Windows notu](docs/BUILD-WINDOWS.md).

3 m sentetik konsolda −10 kN uç kuvveti, −4,5 mm uç deplasmanı ve tabanda yerel My +30 kNm beklenir. Hesap birimleri kN–m; sonuç gösteriminde mm/MPa ayrı etiketlenir. Bu sürüm kabuk/CLT, spektrum, yönetmelik kontrolü ve doğrusal olmayan analiz içermez; mühendislik onayı değildir.
