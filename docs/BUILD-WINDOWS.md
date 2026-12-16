# Windows masaüstü derleme

DesktopLauncher.cs WinForms, x64 ve Microsoft.Web.WebView2 NuGet SDK 1.0.3405.78 ile derlendi. SDK lib/net462 altındaki Core ve WinForms DLL'leri derleme referanslarıdır. Windows x64 WebView2Loader.dll EXE'nin yanında, Microsoft Edge WebView2 Runtime Windows'ta mevcut olmalıdır. Paket dizininde app/ ve runtime/python.exe gerekir. Doğrulanan çalışma zamanı CPython 3.12.10 gömülü x64 ve requirements-windows.txt paketleridir. Bu kaynak deposu bunların ikililerini içermez.

Uygulama adı OpenSees Analysis Tool. Önceki sürümlerle uyum için Windows paketindeki çalıştırılabilir dosya adı CerceveLab.exe olarak kalır.

Derlenmiş CerceveLab.exe --ui-self-test, ayrı bir test modelinin yerel masaüstü penceresini ve çözümünü sınar. CerceveLab.exe --batch model.json sonuc.json aynı motoru penceresiz çalıştırır; mevcut çıktı dosyasının üzerine yazmaz.

Bağımlılık koşulları: [OpenSees](https://opensees.github.io/OpenSeesDocumentation/developer/license.html), [WebView2](https://learn.microsoft.com/microsoft-edge/webview2/), [Python](https://docs.python.org/3/license.html). Bu not üçüncü taraf ikililerinin kamuya veya ticari olarak dağıtımına ilişkin izin değildir.
