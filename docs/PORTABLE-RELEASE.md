# Reproduce the portable Windows ZIP

The portable GUI ships no OpenSees, OpenSeesPy or OpenSeesPyWin package.
Only a user's explicit first-run Yes allows the GUI to fetch the two pinned
official PyPI wheels defined in app/bootstrap.py. Their sizes are bounded,
HTTPS is authenticated, redirects are not followed, and SHA-256 is checked
before extraction. Reopen verifies the cache against the pinned wheel bytes.
The project's MIT terms do not replace OpenSees or other upstream terms.

Build inputs (Windows x64):
- [CPython 3.12.10 embeddable x64](https://www.python.org/downloads/release/python-31210/):
  SHA-256 4acbed6dd1c744b0376e3b1cf57ce906f9dc9e95e68824584c8099a63025a3c3
  (official MD5 fe8ef205f2e9c3ba44d0cf9954e1abd3; validate python.exe Authenticode).
- [Microsoft.Web.WebView2 SDK 1.0.3405.78](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.3405.78):
  NuGet archive SHA-256 d035807b2aaba871e8c014759626f566e96934e6ce6f0587056ee81d5228c373.
- [OpenSees upstream terms](https://opensees.berkeley.edu/OpenSees/developer/copyright.php).
- [Microsoft Windows deployment guidance](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/distribution).

Prepare an empty staging directory outside the repository. Extract the
unmodified CPython embeddable archive into runtime/. Copy app/ with the six
project files bootstrap.py, engine.py, modelio.py, server.py, batch.py and
ui.html (no generated files/caches). Copy LICENSE, DesktopLauncher.cs and Updater.cs.
Copy docs/PORTABLE-BASLAT.txt to the staging directory as BASLAT.txt.
From the SDK copy these exact files into the staging directory:

- lib/net462/Microsoft.Web.WebView2.Core.dll
- lib/net462/Microsoft.Web.WebView2.WinForms.dll
- runtimes/win-x64/native/WebView2Loader.dll
- LICENSE.txt (rename to WebView2-SDK-LICENSE.txt) and NOTICE.txt if present.

In the staging directory, compile using the Windows x64 .NET Framework compiler:

    & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:Microsoft.Web.WebView2.Core.dll /r:Microsoft.Web.WebView2.WinForms.dll /out:CerceveLab.exe DesktopLauncher.cs Updater.cs

Zip the contents, retaining directory structure. The shipped WebView2 SDK
assemblies are only loader/interop files; the installed WebView2 Runtime
is required and not included. Do not put tests' output, cached OpenSees
files or wheels, user models, or local paths in the release ZIP. Compiler
and ZIP metadata may vary; publish the hash of the exact tested asset.

Release smoke check: extract into a fresh directory and start the EXE.
First choose No (no cache should appear), then reopen and choose Yes to fetch
the wheel and solve the synthetic example. After that, launch again with
OPENSEES_TOOL_DENY_NETWORK=1 to verify offline engine reuse; this flag only
blocks downloads. The normal runtime cache is under the local Windows profile.
--ui-self-test may use OPENSEES_TOOL_QA_CACHE to isolate its test files, but
this does not bypass download consent or SHA-256 verification.

In-app update design, fallback, trust and its offline test: [UPDATER.md](UPDATER.md).
