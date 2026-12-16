using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

sealed class Desk : Form {
 readonly bool test;
 readonly string root = AppDomain.CurrentDomain.BaseDirectory;
 readonly string log;
 readonly WebView2 view = new WebView2();
 readonly Label splash = new Label();
 Process engine;
 string service;

 Desk(bool pilot) {
  test=pilot;log=Path.Combine(root,"DESKTOP-SMOKE.txt");
  Text="OpenSees Analysis Tool | v"+SafeUpdater.CurrentVersion;
  MinimumSize=new Size(870,590);
  Size=new Size(1260,840); StartPosition=FormStartPosition.CenterScreen;
  if(test) { ShowInTaskbar=false; Opacity=0; }
  splash.Text="OpenSees Analysis Tool hazırlanıyor…";splash.Dock=DockStyle.Fill;textAlign();
  view.Dock=DockStyle.Fill;
  Controls.Add(view);Controls.Add(splash);
  Shown+=async (s,e)=>await StartAsync();
  FormClosed+=(s,e)=>StopEngine();
 }

 bool updateBusy;
 int qaUpdateRequests;
 async Task CheckUpdatesAsync(CoreWebView2 core)
 {
  if(test){qaUpdateRequests++;return;} // Native test verifies the click, without contacting the network.
  if(updateBusy)return;
  updateBusy=true;
  try{
   Text="OpenSees Analysis Tool | GitHub sürümleri kontrol ediliyor…";
   ReleaseCandidate release=await Task.Run(()=>SafeUpdater.Check());
   if(IsDisposed)return;
   Text="OpenSees Analysis Tool | v"+SafeUpdater.CurrentVersion;
   if(release==null){
    MessageBox.Show(this,"Bu kanalda daha yeni bir Windows sürümü bulunmadı.","Güncellemeler",MessageBoxButtons.OK,MessageBoxIcon.Information);
    return;
   }
   using(var box=new Form()){
    box.Text="OpenSees Analysis Tool | Güncellemeler";
    box.StartPosition=FormStartPosition.CenterParent;box.Size=new Size(620,490);
    box.MinimizeBox=false;box.MaximizeBox=false;
    var top=new Label{Dock=DockStyle.Top,Height=83,Padding=new Padding(10),Text=
      "Mevcut sürüm: v"+SafeUpdater.CurrentVersion+"     Yeni sürüm: "+release.Tag+
      (release.Preview?" (önizleme)":"")+"\n"+
      (release.SafeAsset?"GitHub SHA-256 doğrulanacaktır. Yeni sürüm ayrı klasöre açılır; uygulama kendiliğinden başlamaz.":
      "Bu sürüm için doğrulanabilir Windows paketi bulunamadı. Otomatik indirme yapılmayacak.")};
    var notes=new TextBox{ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill,
     Text=String.IsNullOrWhiteSpace(release.Notes)?"Sürüm notu yok.":release.Notes};
    var footer=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=48,Padding=new Padding(7)};
    var download=new Button{AutoSize=true,Text="Modeli kaydet ve indir…",DialogResult=DialogResult.OK,Enabled=release.SafeAsset};
    var github=new Button{AutoSize=true,Text="GitHub Releases sayfasını aç"};
    github.Click+=(s,e)=>OpenReleasePage();
    var quit=new Button{AutoSize=true,Text="Kapat",DialogResult=DialogResult.Cancel};
    footer.Controls.Add(download);footer.Controls.Add(github);footer.Controls.Add(quit);box.CancelButton=quit;
    box.Controls.Add(notes);box.Controls.Add(top);box.Controls.Add(footer);
    if(box.ShowDialog(this)!=DialogResult.OK||!release.SafeAsset)return;
   }
   view.Enabled=false;
   using(var save=new SaveFileDialog{
    Title="Güncellemeden önce açık modelin bir kopyasını kaydet",
    FileName="OpenSees-Analysis-Tool-model-yedek.json",Filter="Model JSON (*.json)|*.json",
    DefaultExt="json",AddExtension=true,CheckPathExists=true,OverwritePrompt=false})
   {
    if(save.ShowDialog(this)!=DialogResult.OK)return;
    if(!String.Equals(Path.GetExtension(save.FileName),".json",StringComparison.OrdinalIgnoreCase))
     throw new InvalidDataException("Model yedeği için .json uzantısı gerekli.");
    string encoded=await core.ExecuteScriptAsync("JSON.stringify(draft,null,2)");
    string json=new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=3000000}.Deserialize<string>(encoded);
    if(String.IsNullOrWhiteSpace(json)||Encoding.UTF8.GetByteCount(json)>2000000)
     throw new InvalidDataException("Açık modelin yedeği oluşturulamadı.");
    // Refuse even a confirmed overwrite: the update backup is always a new file.
    using(var file=new FileStream(save.FileName,FileMode.CreateNew,FileAccess.Write,FileShare.None))
    using(var writer=new StreamWriter(file,new UTF8Encoding(false)))writer.Write(json);
   }
   Text="OpenSees Analysis Tool | Güncelleme indiriliyor ve doğrulanıyor…";
   string installed=await Task.Run(()=>SafeUpdater.Install(release));
   if(IsDisposed)return;
   Text="OpenSees Analysis Tool | v"+SafeUpdater.CurrentVersion;
   var open=MessageBox.Show(this,"Yeni sürüm ayrı klasörde hazır. Eski sürümünüz ve OpenSees önbelleğiniz korunuyor.\n\nKlasörü şimdi açmak ister misiniz? Yeni sürümü kullanmak için içindeki CerceveLab.exe'yi kendiniz açın.",
        "Güncelleme hazır",MessageBoxButtons.YesNo,MessageBoxIcon.Information,MessageBoxDefaultButton.Button2);
   if(open==DialogResult.Yes){
    try{Process.Start(new ProcessStartInfo(installed){UseShellExecute=true,Verb="open"});}
    catch{MessageBox.Show(this,"Yeni sürüm klasörü: "+installed,"Güncelleme hazır");}
   }
  }catch(Exception e){
   if(!IsDisposed){
    string why=e is WebException?"GitHub bağlantısı tamamlanamadı.":e is InvalidDataException||e is IOException?e.Message:"Güncelleme tamamlanamadı.";
    var open=MessageBox.Show(this,why+"\n\nMevcut uygulama değiştirilmedi. Resmî GitHub Releases sayfasını açmak ister misiniz?",
      "Güncelleme tamamlanamadı",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2);
    if(open==DialogResult.Yes)OpenReleasePage();
   }
  }finally{
   updateBusy=false;
   if(!IsDisposed){view.Enabled=true;Text="OpenSees Analysis Tool | v"+SafeUpdater.CurrentVersion;}
  }
 }
 void OpenReleasePage(){
  try{Process.Start(new ProcessStartInfo(SafeUpdater.ReleasesPage){UseShellExecute=true});}
  catch{MessageBox.Show(this,SafeUpdater.ReleasesPage,"GitHub Releases");}
 }

 void textAlign() { splash.TextAlign=ContentAlignment.MiddleCenter; }
 void StopEngine() {
  if(engine==null)return;
  try{if(!engine.HasExited){engine.Kill();engine.WaitForExit(3500);}}catch{}
  engine.Dispose();engine=null;
 }
 static int FreePort() {
  TcpListener t=new TcpListener(IPAddress.Loopback,0);t.Start();
  int port=((IPEndPoint)t.LocalEndpoint).Port;t.Stop();return port;
 }

 static string CachePath(bool qa){
  string q=qa?Environment.GetEnvironmentVariable("OPENSEES_TOOL_QA_CACHE"):null;
  if(!String.IsNullOrEmpty(q))return Path.GetFullPath(q);
  return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
      "OpenSeesAnalysisTool","engine","3.7.1.2-cp312-win-x64");
 }
 static string Root{get{return AppDomain.CurrentDomain.BaseDirectory;}}
 static string Quote(string p){
  if(p.IndexOf('"')>=0 || p.IndexOf('\r')>=0 || p.IndexOf('\n')>=0)
   throw new ArgumentException("Invalid file path.");
  return "\""+p.TrimEnd(Path.DirectorySeparatorChar)+"\"";
 }
 static ProcessStartInfo Command(string mode,string cache,string extra){
  string py=Path.Combine(Root,@"runtime\python.exe"), b=Path.Combine(Root,@"app\bootstrap.py");
  var p=new ProcessStartInfo(py,"-B "+Quote(b)+" "+mode+" "+Quote(cache)+" "+extra);
  p.UseShellExecute=false;p.CreateNoWindow=true;p.WorkingDirectory=Root;
  p.EnvironmentVariables.Remove("PYTHONHOME");p.EnvironmentVariables.Remove("PYTHONPATH");
  p.EnvironmentVariables["PYTHONUTF8"]="1";
  return p;
 }
 static string Utility(string mode,string cache,string extra){
  var p=Command(mode,cache,extra);p.RedirectStandardError=true;
  using(var q=Process.Start(p)){
   var err=q.StandardError.ReadToEndAsync();
   if(!q.WaitForExit(65000)){q.Kill();q.WaitForExit();return "The engine operation timed out.";}
   var line=err.GetAwaiter().GetResult().Trim();
   return q.ExitCode==0?null:(line.Length>0?line:"OpenSees engine unavailable (exit "+q.ExitCode+").");
  }
 }


 string ThemePath(){
  string qa=test?Environment.GetEnvironmentVariable("OPENSEES_TOOL_QA_THEME"):null;
  if(!String.IsNullOrEmpty(qa))return Path.GetFullPath(qa);
  string home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OpenSeesAnalysisTool");
  return Path.Combine(home,test?"theme-self-test.txt":"theme.txt");
 }
 static bool LegalTheme(string s){return s=="light"||s=="black"||s=="sepia";}
 static string ReadTheme(string path){
  try{var s=File.ReadAllText(path).Trim();if(LegalTheme(s))return s;}catch{}
  return "light";
 }
 static void StoreTheme(string path,string theme){
  if(!LegalTheme(theme))return;
  string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   Directory.CreateDirectory(Path.GetDirectoryName(path));
   File.WriteAllText(temp,theme,new UTF8Encoding(false));
   if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
  }catch(IOException){}catch(UnauthorizedAccessException){}
  finally{try{if(File.Exists(temp))File.Delete(temp);}catch{}}
 }

 async Task StartAsync() {
  try {
   string py=Path.Combine(root,@"runtime\python.exe");
   string server=Path.Combine(root,@"app\server.py");
   if(!File.Exists(py)||!File.Exists(server))throw new Exception("ZIP'i klasor yapisini koruyarak cikarin.");
   string wv=CoreWebView2Environment.GetAvailableBrowserVersionString();
   if(String.IsNullOrWhiteSpace(wv))throw new Exception("Bu Windows'ta Microsoft Edge WebView2 Runtime bulunamadi.");

   string cache=CachePath(test);
   string error=await Task.Run(()=>Utility("check",cache,""));
   if(error!=null){
    string info="Download OpenSeesPy 3.7.1.2 from official PyPI now?\n\n"
     +"Two pinned wheels (~6.7 MB) will be stored in your local Windows profile. Their SHA-256 hashes are checked. No admin access or Python installation is required.\n\n"
     +"OpenSees is not included in this ZIP and is covered by separate upstream terms: https://opensees.berkeley.edu/OpenSees/developer/copyright.php\n\n"
     +"Choose No to exit without downloading.";
    var answer=MessageBox.Show(this,info,"OpenSees engine download",MessageBoxButtons.YesNo,
      MessageBoxIcon.Question,MessageBoxDefaultButton.Button2);
    if(answer!=DialogResult.Yes){
     if(test)File.WriteAllText(log,"DECLINED: no engine download authorized.");
     Environment.ExitCode=3;Close();return;
    }
    splash.Text="Downloading and verifying OpenSees from official PyPI…";
    error=await Task.Run(()=>Utility("install",cache,""));
    if(error!=null)throw new Exception(error);
   }
   int port=FreePort();service="http://127.0.0.1:"+port+"/";
   ProcessStartInfo sp=Command("server",cache,"--port "+port);
   engine=Process.Start(sp);
   string html=await WaitReady();
   if(!html.Contains("OpenSeesPy"))throw new Exception("Yerel cozucu arayuzu gecersiz.");
   string appData=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CerceveLab",test?"WebView2-test":"WebView2");
   CoreWebView2Environment env=await CoreWebView2Environment.CreateAsync(null,appData,new CoreWebView2EnvironmentOptions("--disable-background-networking --no-first-run"));
   await view.EnsureCoreWebView2Async(env);
   CoreWebView2 core=view.CoreWebView2;

   string themePath=ThemePath();
   await core.AddScriptToExecuteOnDocumentCreatedAsync("window.nativeTheme='"+ReadTheme(themePath)+"';");
   core.WebMessageReceived+=async (s,e)=>{
    if(!String.Equals(e.Source,service,StringComparison.Ordinal))return;
    try{
     string msg=e.TryGetWebMessageAsString();
     if(msg!=null&&msg.StartsWith("theme:",StringComparison.Ordinal))StoreTheme(themePath,msg.Substring(6));
     if(msg=="updates:check")await CheckUpdatesAsync(core);
    }catch(ArgumentException){}catch(InvalidOperationException){}
   };

   core.Settings.AreDefaultContextMenusEnabled=false;
   core.Settings.AreDevToolsEnabled=false;
   core.NavigationStarting+=(s,e)=>{if(e.Uri!=null&&!e.Uri.StartsWith(service,StringComparison.Ordinal))e.Cancel=true;};
   core.NewWindowRequested+=(s,e)=>e.Handled=true;
   core.PermissionRequested+=(s,e)=>e.State=CoreWebView2PermissionState.Deny;
   core.AddWebResourceRequestedFilter("*",CoreWebView2WebResourceContext.All);
   core.WebResourceRequested+=(s,e)=>{
    if(!e.Request.Uri.StartsWith(service,StringComparison.Ordinal)&&!e.Request.Uri.StartsWith("blob:"+service,StringComparison.Ordinal))
     e.Response=env.CreateWebResourceResponse(new MemoryStream(),403,"Forbidden","Content-Type: text/plain");
   };
   var arrived=new TaskCompletionSource<bool>();
   core.NavigationCompleted+=(s,e)=>arrived.TrySetResult(e.IsSuccess);
   core.Navigate(service);
   var done=await Task.WhenAny(arrived.Task,Task.Delay(14000));
   if(done!=arrived.Task||!await arrived.Task)throw new Exception("Yerel arayuz yuklenemedi.");
   splash.Visible=false;view.BringToFront();
   if(test)await SelfTest(core,wv);
  }catch(Exception ex) {
   if(test){File.WriteAllText(log,"FAIL: "+ex.ToString(),new UTF8Encoding(false));Environment.ExitCode=2;Close();}
   else {StopEngine();MessageBox.Show(this,ex.Message,"OpenSees Analysis Tool açılamadı",MessageBoxButtons.OK,MessageBoxIcon.Error);Close();}
  }
 }
 async Task<string> WaitReady() {
  for(int i=0;i<70;i++){
   if(engine.HasExited)throw new Exception("Gomulu cozucu baslatilamadi: "+engine.ExitCode);
   try{using(WebClient c=new WebClient()){c.Proxy=null;return await c.DownloadStringTaskAsync(new Uri(service));}}
   catch(WebException){}
   await Task.Delay(90);
  }
  throw new Exception("Yerel cozucu yanit vermedi.");
 }

 async Task ClickGrid(CoreWebView2 core,double a,double b,int flags=0) {
  string js="(()=>{let r=view.getBoundingClientRect(), p=project(atPlane("+a.ToString(System.Globalization.CultureInfo.InvariantCulture)+","+b.ToString(System.Globalization.CultureInfo.InvariantCulture)+"));return [Math.round(p[0]+r.left),Math.round(p[1]+r.top)]})()";
  string[] xy=(await core.ExecuteScriptAsync(js)).Trim('[',']').Split(',');
  await core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent","{\"type\":\"mouseMoved\",\"x\":"+xy[0]+",\"y\":"+xy[1]+"}");
  await core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent","{\"type\":\"mousePressed\",\"x\":"+xy[0]+",\"y\":"+xy[1]+",\"modifiers\":"+flags+",\"button\":\"left\",\"clickCount\":1}");
  await core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent","{\"type\":\"mouseReleased\",\"x\":"+xy[0]+",\"y\":"+xy[1]+",\"modifiers\":"+flags+",\"button\":\"left\",\"clickCount\":1}");
 }
 async Task AssertJs(CoreWebView2 core,string js,string title){
  string r=await core.ExecuteScriptAsync(js);
  if(r!="true")throw new Exception(title+": "+r);
 }


 async Task ShiftBox(CoreWebView2 core,double a,double b,double aa,double bb) {
  string j="(()=>{const r=view.getBoundingClientRect(),p=project(atPlane("+a.ToString(System.Globalization.CultureInfo.InvariantCulture)+","+b.ToString(System.Globalization.CultureInfo.InvariantCulture)+")),q=project(atPlane("+aa.ToString(System.Globalization.CultureInfo.InvariantCulture)+","+bb.ToString(System.Globalization.CultureInfo.InvariantCulture)+"));return [Math.round(r.left+p[0]),Math.round(r.top+p[1]),Math.round(r.left+q[0]),Math.round(r.top+q[1])]})()";
  string[] xy=(await core.ExecuteScriptAsync(j)).Trim('[',']').Split(',');
  await core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent","{\"type\":\"mousePressed\",\"x\":"+xy[0]+",\"y\":"+xy[1]+",\"modifiers\":8,\"button\":\"left\",\"buttons\":1,\"clickCount\":1}");
  await core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent","{\"type\":\"mouseMoved\",\"x\":"+xy[2]+",\"y\":"+xy[3]+",\"modifiers\":8,\"buttons\":1}");
  await core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent","{\"type\":\"mouseReleased\",\"x\":"+xy[2]+",\"y\":"+xy[3]+",\"modifiers\":8,\"button\":\"left\",\"clickCount\":1}");
 }


 async Task ClickWorld(CoreWebView2 core,string world,int flags) {
  string js="(()=>{let r=view.getBoundingClientRect(), p=project("+world+");return [Math.round(p[0]+r.left),Math.round(p[1]+r.top)]})()";
  string[] xy=(await core.ExecuteScriptAsync(js)).Trim('[',']').Split(',');
  await core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent","{\"type\":\"mouseMoved\",\"x\":"+xy[0]+",\"y\":"+xy[1]+"}");
  await core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent","{\"type\":\"mousePressed\",\"x\":"+xy[0]+",\"y\":"+xy[1]+",\"modifiers\":"+flags+",\"button\":\"left\",\"clickCount\":1}");
  await core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent","{\"type\":\"mouseReleased\",\"x\":"+xy[0]+",\"y\":"+xy[1]+",\"modifiers\":"+flags+",\"button\":\"left\",\"clickCount\":1}");
 }

 async Task ClickElement(CoreWebView2 core,string selector){
  string js="(()=>{const e=document.querySelector("+selector+");if(!e)return [];const r=e.getBoundingClientRect();return [Math.round(r.left+r.width/2),Math.round(r.top+r.height/2)]})()";
  string[] xy=(await core.ExecuteScriptAsync(js)).Trim('[',']').Split(',');
  if(xy.Length!=2)throw new Exception("Theme menu target not found: "+selector);
  await core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent","{\"type\":\"mousePressed\",\"x\":"+xy[0]+",\"y\":"+xy[1]+",\"button\":\"left\",\"clickCount\":1}");
  await core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent","{\"type\":\"mouseReleased\",\"x\":"+xy[0]+",\"y\":"+xy[1]+",\"button\":\"left\",\"clickCount\":1}");
 }
 async Task ThemeSmoke(CoreWebView2 core){
  var qa=Environment.GetEnvironmentVariable("OPENSEES_TOOL_QA_THEME_EXPECT");
  if(LegalTheme(qa))await AssertJs(core,"document.documentElement.dataset.theme==='"+qa+"'","persisted initial native theme");
  await core.ExecuteScriptAsync(@"(()=>{
    (async()=>{await solveCandidate(structuredClone(initial.source),{});
     const sel=document.querySelector('#case');sel.value='G+0.5Q+HX';sel.dispatchEvent(new Event('change'));
     setDisplay('force');document.querySelector('#diagramMode').value='4';draw();window.themeFixtureReady=true;
    })();
  })()");
  for(int i=0;i<100;i++){if(await core.ExecuteScriptAsync("window.themeFixtureReady===true")=="true")break;await Task.Delay(55);}
  await AssertJs(core,"window.themeFixtureReady===true && diagramAudit.some(a=>a.values.some(x=>x>1)) && diagramAudit.some(a=>a.values.some(x=>x< -1))","nonzero positive and negative diagrams for theme evidence");
  string prior=await core.ExecuteScriptAsync("JSON.stringify(solved.results)");
  foreach(string theme in new[]{"light","black","sepia"}){
   await ClickElement(core,"'.menu details:nth-of-type(5) summary'");
   await ClickElement(core,"'[data-theme-choice="+theme+"]'");
   await AssertJs(core,"document.documentElement.dataset.theme==='"+theme+"' && paint.positive!==paint.negative","trusted native theme menu "+theme);
   if(theme=="black")await AssertJs(core,"getComputedStyle(view).backgroundColor==='rgb(0, 0, 0)' && parseInt(paint.member.slice(1,3),16)>190","true black viewport, bright members");
   if(theme=="sepia")await AssertJs(core,"getComputedStyle(view).backgroundColor==='rgb(243, 229, 199)'","sepia viewport");
   if(prior!=await core.ExecuteScriptAsync("JSON.stringify(solved.results)"))throw new Exception("A theme changed solved results.");
   if(theme=="black"){
    await AssertJs(core,"getComputedStyle(document.querySelector('#resultDock summary')).backgroundColor==='rgb(34, 38, 41)'","dark reaction header contrast");
    await ClickElement(core,"'#resultDock summary'");
    await Task.Delay(100);
    await AssertJs(core,"document.querySelector('#resultDock').open && document.querySelector('#rows tr')!==null","visible reaction table in dark mode");
    using(var f=File.Create(Path.Combine(root,"THEME-black-reactions.png")))
      await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,f);
    await ClickElement(core,"'#resultDock summary'");
   }
   if(theme!="light"){
    using(var f=File.Create(Path.Combine(root,"THEME-"+theme+".png")))
      await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,f);
   }
  }
  string hash;
  using(var sha=System.Security.Cryptography.SHA256.Create())hash=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(prior))).Replace("-","").ToLowerInvariant();
  File.WriteAllText(Path.Combine(root,"THEME-RESULT-SHA256.txt"),hash, new UTF8Encoding(false));
  for(int i=0;i<40&&ReadTheme(ThemePath())!="sepia";i++)await Task.Delay(50);
  if(ReadTheme(ThemePath())!="sepia")throw new Exception("Theme was not stored in the native preference file.");
 }

 async Task DefinitionsRedoSmoke(CoreWebView2 core) {
  await core.ExecuteScriptAsync(@"(async()=>{
   await solveCandidate(structuredClone(initial.source),{});
   clearHistory(); window.definitionBaseline=JSON.stringify(solved.results);window.definitionFixture=true;
  })()");
  for(int i=0;i<100;i++){if(await core.ExecuteScriptAsync("window.definitionFixture===true")=="true")break;await Task.Delay(55);}
  await AssertJs(core,"window.definitionFixture===true","definition test fixture ready");
  await ClickElement(core,"'.menu details:nth-of-type(2) summary'");
  await ClickElement(core,"'[data-grid=materials]'");
  await ClickElement(core,"'#definitionCopy'");
  await core.ExecuteScriptAsync("document.querySelector('#definition-name').value='QA Material Copy'");
  await ClickElement(core,"'#definitionApply'");
  await AssertJs(core,"Object.hasOwn(draft.materials,'QA Material Copy') && dirty","material copy preserves and extends map");
  await ClickElement(core,"'#definitionEdit'");
  await AssertJs(core,"document.querySelector('#definition-name').readOnly && document.querySelector('#definition-E').value.length>0","existing name protected");
  await core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent","{\"type\":\"keyDown\",\"key\":\"y\",\"modifiers\":2,\"windowsVirtualKeyCode\":89}");
  await AssertJs(core,"Object.hasOwn(draft.materials,'QA Material Copy') && document.querySelector('#definitionEditor').open","text input protected from model redo");
  await ClickElement(core,"'#definitionCancel'");await ClickElement(core,"'#definitionCancel'");
  await ClickElement(core,"'#undoTool'");
  await AssertJs(core,"!Object.hasOwn(draft.materials,'QA Material Copy') && !document.querySelector('#redoTool').disabled","atomic definition undo");
  await core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent","{\"type\":\"keyDown\",\"key\":\"y\",\"modifiers\":2,\"windowsVirtualKeyCode\":89}");
  await AssertJs(core,"Object.hasOwn(draft.materials,'QA Material Copy') && document.querySelector('#redoTool').disabled","native Ctrl+Y restores entire definition");
  await ClickElement(core,"'#undoTool'");
  await ClickElement(core,"'.menu details:nth-of-type(2) summary'");
  await ClickElement(core,"'[data-grid=sections]'");
  await ClickElement(core,"'#definitionCopy'");
  await core.ExecuteScriptAsync("document.querySelector('#definition-name').value='QA Section Copy';document.querySelector('#definition-A').value='-1'");
  await ClickElement(core,"'#definitionApply'");
  await AssertJs(core,"!Object.hasOwn(draft.sections,'QA Section Copy') && document.querySelector('#definitionError').textContent.includes('pozitif')","negative section area rejected");
  await core.ExecuteScriptAsync("document.querySelector('#definition-A').value=Object.values(draft.sections)[0].A");
  await ClickElement(core,"'#definitionApply'");await ClickElement(core,"'#definitionCancel'");
  await AssertJs(core,"Object.hasOwn(draft.sections,'QA Section Copy') && document.querySelector('#redoTool').disabled","new section edit invalidates redo");
  await core.ExecuteScriptAsync("(async()=>{await solveCandidate(structuredClone(draft),{});window.definitionSolved=true})()");
  for(int i=0;i<100;i++){if(await core.ExecuteScriptAsync("window.definitionSolved===true")=="true")break;await Task.Delay(55);}
  await AssertJs(core,"window.definitionSolved===true && window.definitionBaseline===JSON.stringify(solved.results)","unused definition leaves solved forces and displacements identical");
 }
 async Task LoadDialogsSmoke(CoreWebView2 core) {
  await core.ExecuteScriptAsync(@"(()=>{
   (async()=>{const xyz=[[0,0,0],[3,0,0],[0,3,0],[3,7,12]],m={
    version:1,nodes:xyz.map((xyz,n)=>({id:n+1,xyz,fixity:Array(6).fill(n%2===0)})),
    members:[{id:1,i:1,j:2,kind:'Çubuk',material:'Steel',section:'Bar'},{id:2,i:3,j:4,kind:'Çubuk',material:'Steel',section:'Bar'}],
    materials:{Steel:{E:200e6,G:76.923e6}},sections:{Bar:{A:.01,Iy:.0001,Iz:.0001,J:.00025}},
    cases:{G:{},H:{}},combos:{},memberloads:{}};
    await solveCandidate(m,{});setDisplay('model');document.querySelector('#reset').click();
    window.loadDialogFixtureReady=true;
   })();
  })()");
  for(int i=0;i<100;i++){if(await core.ExecuteScriptAsync("window.loadDialogFixtureReady===true")=="true")break;await Task.Delay(55);}
  await AssertJs(core,"window.loadDialogFixtureReady===true","load dialog synthetic fixture solver ready");
  await ClickWorld(core,"[1.5,0,0]",0);await ClickWorld(core,"[1.5,5,6]",2);
  await AssertJs(core,"frameSelection.size===2 && frameSelection.has(1) && frameSelection.has(2) && nodeSelection.size===0 && document.querySelector('#deleteTool').disabled","trusted native Ctrl selects both frames without node/delete coupling");
  await core.ExecuteScriptAsync(@"(()=>{
   const $=x=>document.getElementById(x);
   window.setF=(type,c,mode,dir,v,at,go=true)=>{
    document.querySelector('button[data-frame-load='+type+']').click();
    $('frameLoadCase').value=c;$('frameLoadAction').value=mode;$('frameLoadDirection').value=dir;
    $('frameLoadValue').value=v;$('frameLoadAt').value=at;updateFrameLoad();
    if(go)$('frameLoadApply').click();
   };
   setF('uniform','G','replace','gravity',-4,.5);
  })()");
  await AssertJs(core,"document.querySelector('#frameLoad').open && document.querySelector('#frameLoadUnit').textContent==='kN/m' && document.querySelector('#frameLoadWarning').textContent.includes('pozitif')","negative Gravity rejected and correct kN/m displayed");
  await core.ExecuteScriptAsync("document.querySelector('#frameLoadValue').value='4';document.querySelector('#frameLoadApply').click()");
  await AssertJs(core,"dirty && draft.version===2 && draft.memberloads.G.length===2 && draft.memberloads.G.every(a=>a.basis==='global'&&a.v[2]===-4)&& document.querySelector('#modelState').title.includes('v0.5.2')","uniform Gravity to selected horizontal and skew frames");
  await ClickWorld(core,"[1.5,5,6]",0);
  await core.ExecuteScriptAsync("setF('uniform','H','replace','gz',-2,.5)");
  await ClickWorld(core,"[1.5,0,0]",0);
  await core.ExecuteScriptAsync("setF('point','G','replace','ly',5,0)");
  await AssertJs(core,"document.querySelector('#frameLoad').open && document.querySelector('#frameLoadUnit').textContent==='kN' && document.querySelector('#frameLoadWarning').textContent.includes('x/L')","point x/L rejects endpoint; displays kN");
  await core.ExecuteScriptAsync("document.querySelector('#frameLoadAt').value='.25';document.querySelector('#frameLoadApply').click();setF('uniform','G','add','gravity',1,.5)");
  await AssertJs(core,"draft.memberloads.G.filter(x=>x.id===1&&x.type==='uniform').length===2 && draft.memberloads.H.length===1","Add preserves existing selected loads and other case");
  await core.ExecuteScriptAsync("setF('uniform','G','replace','gravity',6,.5)");
  await AssertJs(core,"draft.memberloads.G.filter(x=>x.type==='uniform'&&x.id===1).length===1 && draft.memberloads.G.some(x=>x.id===1&&x.type==='uniform'&&x.v[2]===-6) && draft.memberloads.G.some(x=>x.id===1&&x.type==='point') && draft.memberloads.G.some(x=>x.id===2&&x.v[2]===-4) && draft.memberloads.H.length===1","Replace confined to selected member, case, type");
  await core.ExecuteScriptAsync("setF('uniform','G','remove','gravity',0,.5)");
  await AssertJs(core,"draft.memberloads.G.length===2 && draft.memberloads.G.some(x=>x.id===1&&x.type==='point') && draft.memberloads.G.some(x=>x.id===2&&x.type==='uniform') && draft.memberloads.H.length===1","Remove confined to selected member, case, type");
  await core.ExecuteScriptAsync("view.focus()");
  await core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent","{\"type\":\"keyDown\",\"key\":\"z\",\"modifiers\":2,\"windowsVirtualKeyCode\":90}");
  await core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent","{\"type\":\"keyUp\",\"key\":\"z\",\"modifiers\":2,\"windowsVirtualKeyCode\":90}");
  await AssertJs(core,"draft.memberloads.G.length===3 && draft.memberloads.H.length===1","native Ctrl+Z restores scoped assignment");
  await core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent","{\"type\":\"keyDown\",\"key\":\"y\",\"modifiers\":2,\"windowsVirtualKeyCode\":89}");
  await core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent","{\"type\":\"keyUp\",\"key\":\"y\",\"modifiers\":2,\"windowsVirtualKeyCode\":89}");
  await AssertJs(core,"draft.memberloads.G.length===2 && draft.memberloads.H.length===1","native Ctrl+Y reapplies exact group operation");
  await ClickElement(core,"'#undoTool'");
  await core.ExecuteScriptAsync("document.querySelector('#run').click()");
  for(int i=0;i<100;i++){if(await core.ExecuteScriptAsync("!document.querySelector('#run').disabled")=="true")break;await Task.Delay(55);}
  await AssertJs(core,"!dirty && [solved.results.G.r[1][2]-18,solved.results.G.r[1][1]+5,solved.results.G.r[1][4]+27,solved.results.G.r[1][5]+3.75,solved.results.G.r[3][2]-52,solved.results.G.r[3][3]-104,solved.results.G.r[3][4]+78,solved.results.H.r[3][2]-26,solved.results.H.r[1][2]].every(x=>Math.abs(x)<1e-8)","native horizontal/skew vertical/local equilibrium and true span loads");
 }

 async Task ShellAndRectangleSmoke(CoreWebView2 core) {
  await core.ExecuteScriptAsync(@"(async()=>{
   const xyz=[[0,0,0],[2,0,0],[2,1,0],[0,1,0],[4,0,0],[6,0,0],[6,1,0],[4,1,0]];
   const m={version:2,nodes:xyz.map((xyz,i)=>({id:i+1,xyz,fixity:Array(6).fill(i===0||i===3||i===4||i===7)})),
    members:[],shells:[{id:1,nodes:[1,2,3,4],material:'Steel',thickness:.08},{id:2,nodes:[5,6,7,8],material:'Steel',thickness:.08}],
    materials:{Steel:{E:30e6,G:12e6}},sections:{},cases:{G:{}},combos:{}};
   await solveCandidate(m,{});setDisplay('model');document.querySelector('#reset').click();window.qaShellReady=true;
  })()");
  for(int i=0;i<100;i++){if(await core.ExecuteScriptAsync("window.qaShellReady===true")=="true")break;await Task.Delay(55);}
  await AssertJs(core,"window.qaShellReady===true && drawnShells.length===2","two-shell fixture ready");
  await ClickElement(core,"'#shellPick'");
  await ClickWorld(core,"[1,.5,0]",0);await ClickWorld(core,"[5,.5,0]",2);
  await AssertJs(core,"highlightedShells.has(1)&&highlightedShells.has(2)&&highlightedShells.size===2","native viewport shell Ctrl multiselect");
  await core.ExecuteScriptAsync("document.querySelector('#shellLoadMenu').click()");
  await AssertJs(core,"document.querySelector('#shellLoad').open && shellSelection().length===2","native shell selection carried into dialog");
  await core.ExecuteScriptAsync("document.querySelector('#shellLoadValue').value='3';document.querySelector('#shellLoadApply').click();document.querySelector('#run').click()");
  for(int i=0;i<100;i++){if(await core.ExecuteScriptAsync("!document.querySelector('#run').disabled")=="true")break;await Task.Delay(55);}
  await AssertJs(core,"!dirty && Math.abs(Object.values(solved.results.G.r).reduce((q,r)=>q+r[2],0)-12)<1e-7","native shell pressure equilibrium");
  await ClickElement(core,"'.menu details:nth-of-type(2) summary'");await ClickElement(core,"'[data-grid=sections]'");await ClickElement(core,"'#definitionAdd'");
  await core.ExecuteScriptAsync("document.querySelector('#definition-name').value='QA RECT'; for(const [id,value] of [['width','200'],['depth','300']]){const el=document.querySelector('#definition-'+id);el.value=value;el.dispatchEvent(new Event('input'));}");
  await AssertJs(core,"document.querySelector('#definitionFields svg') !== null","rectangular section axis preview");
  await ClickElement(core,"'#definitionApply'");await ClickElement(core,"'#definitionCancel'");
  await AssertJs(core,"Math.abs(draft.sections['QA RECT'].A-.06)<1e-12 && draft.sections['QA RECT'].shape==='rectangular'","native width/depth to geometry");
 }

 async Task MultiSupportSmoke(CoreWebView2 core) {
  await core.ExecuteScriptAsync("document.querySelector('[data-command=new]').click();document.querySelector('#plane').value='XY';document.querySelector('#plane').dispatchEvent(new Event('change'));document.querySelector('#gridStep').value='0.5';document.querySelector('#gridStep').dispatchEvent(new Event('change'));");
  await ClickGrid(core,0,0);await ClickGrid(core,1.5,0);await ClickGrid(core,1.5,0);await ClickGrid(core,3,0);
  await AssertJs(core,"drawMode && first===null && draft.members.length===2 && draft.nodes.length===3","two-span draw before Escape");
  await core.ExecuteScriptAsync("document.querySelector('#gridStep').focus()");
  await core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent","{\"type\":\"keyDown\",\"key\":\"Escape\",\"windowsVirtualKeyCode\":27}");
  await core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent","{\"type\":\"keyUp\",\"key\":\"Escape\",\"windowsVirtualKeyCode\":27}");
  await AssertJs(core,"drawMode","Escape must not leave drawing while editing a grid input");
  await core.ExecuteScriptAsync("view.focus()");
  await core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent","{\"type\":\"keyDown\",\"key\":\"Escape\",\"windowsVirtualKeyCode\":27}");
  await core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent","{\"type\":\"keyUp\",\"key\":\"Escape\",\"windowsVirtualKeyCode\":27}");
  await AssertJs(core,"!drawMode && document.querySelector('#selectTool').getAttribute('aria-pressed')==='true'","Escape exits drawing even with no pending segment");
  await ClickGrid(core,0,0);await ClickGrid(core,3,0,2);
  await AssertJs(core,"nodeSelection.size===2 && nodeSelection.has(1) && nodeSelection.has(3) && document.querySelector('#nodeCount').textContent.includes('2') && document.querySelector('#deleteTool').disabled","native Ctrl additive and count separate from delete");
  await ClickGrid(core,3,0,2);
  await AssertJs(core,"nodeSelection.size===1 && nodeSelection.has(1)","native Ctrl toggles selected joint");
  await ClickGrid(core,3,0,8);
  await AssertJs(core,"nodeSelection.size===2","native Shift click adds");
  await ClickGrid(core,3,0,2);
  await ShiftBox(core,2.7,-.3,3.3,.3);
  await AssertJs(core,"nodeSelection.size===2 && nodeSelection.has(1) && nodeSelection.has(3) && document.querySelector('#marquee').hidden","native Shift drag adds only the endpoint in the box");
  await core.ExecuteScriptAsync("document.querySelector('#supportTool').click();document.querySelector('#supportFixed').click();document.querySelector('#supportApply').click()");
  await AssertJs(core,"draft.nodes[0].fixity.every(Boolean) && draft.nodes[2].fixity.every(Boolean) && draft.nodes[1].fixity.every(x=>!x)","six restrained DOFs on exactly selected two end joints");
  await core.ExecuteScriptAsync("view.focus()");
  await core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent","{\"type\":\"keyDown\",\"key\":\"z\",\"modifiers\":2,\"windowsVirtualKeyCode\":90}");
  await core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent","{\"type\":\"keyUp\",\"key\":\"z\",\"modifiers\":2,\"windowsVirtualKeyCode\":90}");
  await AssertJs(core,"draft.nodes.every(n=>n.fixity.every(x=>!x)) && nodeSelection.size===2","native Ctrl+Z undoes whole support group atomically");
  await core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent","{\"type\":\"keyDown\",\"key\":\"y\",\"modifiers\":2,\"windowsVirtualKeyCode\":89}");
  await core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent","{\"type\":\"keyUp\",\"key\":\"y\",\"modifiers\":2,\"windowsVirtualKeyCode\":89}");
  await AssertJs(core,"draft.nodes[0].fixity.every(Boolean) && draft.nodes[2].fixity.every(Boolean) && draft.nodes[1].fixity.every(x=>!x)","native Ctrl+Y reapplies exact group operation");
  await ClickElement(core,"'#undoTool'");
  await core.ExecuteScriptAsync(@"(()=>{
    document.querySelector('#supportTool').click();document.querySelector('#supportFixed').click();document.querySelector('#supportApply').click();
    const e=k=>document.querySelector('button[data-grid='+k+']').click();
    const cells=()=>[...document.querySelectorAll('#edTable tbody tr')].map(r=>[...r.querySelectorAll('input')]);
    const apply=()=>document.querySelector('#apply').click();
    const define=(k,name,vals)=>{
     e(k);document.querySelector('#definitionList').value=name;document.querySelector('#definitionEdit').click();
     for(const [id,v] of Object.entries(vals))document.querySelector('#definition-'+id).value=v;
     document.querySelector('#definitionApply').click();document.querySelector('#definitionCancel').click();
    };
    define('materials',draft.members[0].material,{E:'200000000',G:'76923000'});
    define('sections',draft.members[0].section,{A:'.01',Iy:'.0001',Iz:'.0001',J:'.00025'});
    e('nodal');document.querySelector('#addRow').click();const l=cells()[0];['G','2','0','0','-10','0','0','0'].forEach((x,i)=>l[i].value=x);apply();
    document.querySelector('#run').click();
  })()");
  for(int i=0;i<100;i++){if(await core.ExecuteScriptAsync("!document.querySelector('#run').disabled")=="true")break;await Task.Delay(55);}
  await AssertJs(core,"!dirty && Math.abs(solved.results.G.u[2][2]+.0000703125)<1e-10 && Math.abs(solved.results.G.r[1][2]-5)<1e-8 && Math.abs(solved.results.G.r[3][2]-5)<1e-8","two assigned supports solve: fixed-fixed point load -0.0703125 mm and +5 kN each");
 }

 async Task DrawSmoke(CoreWebView2 core) {
  await core.ExecuteScriptAsync("document.querySelector('[data-command=new]').click()");
  await ClickGrid(core,0,0);await ClickGrid(core,0,0);
  await AssertJs(core,"draft.members.length===0 && !!first && document.querySelector('#feedback').textContent.includes('Sıfır')","zero length");
  await core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent","{\"type\":\"keyDown\",\"key\":\"Escape\",\"windowsVirtualKeyCode\":27}");
  await core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent","{\"type\":\"keyUp\",\"key\":\"Escape\",\"windowsVirtualKeyCode\":27}");
  await AssertJs(core,"first===null && !drawMode && draft.nodes.length===0","Escape exits drawing and clears endpoint");
  await core.ExecuteScriptAsync("document.querySelector('#drawTool').click()");
  await ClickGrid(core,0,0);await ClickGrid(core,3,0);
  await AssertJs(core,"draft.members.length===1 && draft.nodes.length===2 && draft.nodes[1].xyz.join(',')==='3,0,0'","XY creates exact 3m beam");
  await ClickGrid(core,3,0);await ClickGrid(core,0,0);
  await AssertJs(core,"draft.members.length===1 && draft.nodes.length===2 && document.querySelector('#feedback').textContent.includes('Tekrarlı')","reject reversed duplicate and preserve shared node identities");
  await core.ExecuteScriptAsync("document.querySelector('#plane').value='XZ';document.querySelector('#plane').dispatchEvent(new Event('change'))");
  await ClickGrid(core,3,0);await ClickGrid(core,3,2);
  await AssertJs(core,"draft.members.length===2 && draft.nodes.length===3 && draft.members[1].i===draft.nodes[1].id && draft.nodes[2].xyz.join(',')==='3,0,2'","XZ and existing joint snap");
  await core.ExecuteScriptAsync(@"(()=>{
    const e=k=>document.querySelector('button[data-grid='+k+']').click();
    const cells=()=>[...document.querySelectorAll('#edTable tbody tr')].map(r=>[...r.querySelectorAll('input')]);
    const apply=()=>document.querySelector('#apply').click();
    e('members');document.querySelectorAll('#edTable tbody tr')[1].querySelector('button').click();apply();
    e('nodes');document.querySelectorAll('#edTable tbody tr')[2].querySelector('button').click();cells()[0][4].value='111111';apply();
    const define=(k,name,vals)=>{
     e(k);document.querySelector('#definitionList').value=name;document.querySelector('#definitionEdit').click();
     for(const [id,v] of Object.entries(vals))document.querySelector('#definition-'+id).value=v;
     document.querySelector('#definitionApply').click();document.querySelector('#definitionCancel').click();
    };
    define('materials',draft.members[0].material,{E:'200000000',G:'76923000'});
    define('sections',draft.members[0].section,{A:'.01',Iy:'.0001',Iz:'.0001',J:'.00025'});
    e('nodal');document.querySelector('#addRow').click();const l=cells()[0];['G','2','0','0','-10','0','0','0'].forEach((x,i)=>l[i].value=x);apply();
    document.querySelector('#run').click();
  })()");
  for(int i=0;i<100;i++){if(await core.ExecuteScriptAsync("!document.querySelector('#run').disabled")=="true")break;await Task.Delay(55);}
  await AssertJs(core,"!dirty && Math.abs(solved.results.G.u[2][2]+.0045)<1e-10 && Math.abs(solved.results.G.sections[1][0].v[4]-30)<1e-8","drawn model exact -4.5 mm and +30 kNm");
  await core.ExecuteScriptAsync("setDisplay('force');document.querySelector('#diagramMode').value='4';draw()");
  await AssertJs(core,"diagramAudit[0].values[0]>29.99","drawn model force diagram");
  File.WriteAllText(Path.Combine(root,"DRAWN-FIXTURE.json"),await core.ExecuteScriptAsync("draft"),new UTF8Encoding(false));
  File.WriteAllText(Path.Combine(root,"DRAWN-DESKTOP-RESULTS.json"),await core.ExecuteScriptAsync("solved.results"),new UTF8Encoding(false));
  await core.ExecuteScriptAsync("setDisplay('model');document.querySelector('#view').focus()");
  await ClickGrid(core,1.5,0);
  await AssertJs(core,"selected==='m1' && !document.querySelector('#deleteTool').disabled","scene select enables deletion");
  await core.ExecuteScriptAsync("document.querySelector('button[data-grid=nodes]').click();document.querySelector('#edTable input').focus()");
  await core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent","{\"type\":\"keyDown\",\"key\":\"Delete\",\"windowsVirtualKeyCode\":46}");
  await core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent","{\"type\":\"keyUp\",\"key\":\"Delete\",\"windowsVirtualKeyCode\":46}");
  await AssertJs(core,"draft.members.length===1 && document.querySelector('#ed').open","Delete protected while typing in modal");
  await core.ExecuteScriptAsync("document.querySelector('#discard').click();document.querySelector('#view').focus()");
  await core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent","{\"type\":\"keyDown\",\"key\":\"Delete\",\"windowsVirtualKeyCode\":46}");
  await core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent","{\"type\":\"keyUp\",\"key\":\"Delete\",\"windowsVirtualKeyCode\":46}");
  await AssertJs(core,"draft.members.length===0 && draft.nodes.length===0 && dirty && !document.querySelector('#undoTool').disabled && Object.keys(draft.cases.G).length===0 && document.querySelector('#peak').textContent==='—'","Delete removed orphan assignments and stale results");
  await core.ExecuteScriptAsync("document.querySelector('#run').click()");
  for(int i=0;i<100;i++){if(await core.ExecuteScriptAsync("document.querySelector('#solveError').open")=="true")break;await Task.Delay(55);}
  await AssertJs(core,"document.querySelector('#solveError').open && document.querySelector('#solveErrorText').textContent.includes('Önce en az bir çubuk')","failed solve diagnostic visible");
  await core.ExecuteScriptAsync("document.querySelector('#closeSolveError').click();document.querySelector('#view').focus()");
  await core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent","{\"type\":\"keyDown\",\"key\":\"z\",\"modifiers\":2,\"windowsVirtualKeyCode\":90}");
  await core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent","{\"type\":\"keyUp\",\"key\":\"z\",\"modifiers\":2,\"windowsVirtualKeyCode\":90}");
  await AssertJs(core,"draft.members.length===1 && draft.nodes.length===2 && draft.cases.G[2][2]===-10 && draft.nodes[0].fixity.every(Boolean)","Ctrl+Z restores load and support");
  await core.ExecuteScriptAsync("document.querySelector('#run').click()");
  for(int i=0;i<100;i++){if(await core.ExecuteScriptAsync("!document.querySelector('#run').disabled")=="true")break;await Task.Delay(55);}
  await AssertJs(core,"!dirty && Math.abs(solved.results.G.u[2][2]+.0045)<1e-10 && Math.abs(solved.results.G.sections[1][0].v[4]-30)<1e-8","undo and re-solve exact");
 }
 async Task SelfTest(CoreWebView2 core,string wv) {
  string js=@"(() => {
   const expect=(condition,message)=>{if(!condition)throw Error(message)};
   (async()=>{try{
    expect(document.querySelectorAll('.menu summary').length===6,'six menus');
    expect(document.querySelector('#view').width>20,'canvas');
    expect(document.querySelector('#peak').textContent.endsWith(' mm'),'displacements');
    document.querySelector('button[data-grid=nodes]').click();
    expect(document.querySelector('#ed').open,'node editor');
    let x=document.querySelectorAll('#edTable tbody tr')[1].querySelectorAll('input')[1];
    x.value='6.1';document.querySelector('#apply').click();
    expect(document.querySelector('#modelState').textContent.includes('sonuç eski'),'stale marker');
    document.querySelector('#run').click();
    for(let k=0;k<80&&document.querySelector('#run').disabled;k++)await new Promise(r=>setTimeout(r,50));
    expect(document.querySelector('#feedback').textContent.includes('güncellendi'),'live solve');
    expect(!document.querySelector('#modelState').textContent.includes('sonuç eski'),'results fresh');
    let e=document.querySelector('#entity');e.value='m1';e.dispatchEvent(new Event('change'));
    const model={version:1,nodes:[{id:10,xyz:[0,0,0],fixity:[true,true,true,true,true,true]},{id:20,xyz:[3,0,0],fixity:[false,false,false,false,false,false]}],
     members:[{id:11,i:10,j:20,kind:'Kiriş',material:'M1',section:'S1',vecxz:[0,0,1]}],materials:{M1:{E:200e6,G:76.923e6}},
     sections:{S1:{A:.01,Iy:.0001,Iz:.0001,J:.00025,corners:[[-.1,-.1],[.1,.1]]}},
     cases:{End:{'20':[0,0,-10,0,0,0]},Up:{'20':[0,0,10,0,0,0]}},combos:{Reverse:{End:-1}}};
    const file=new File([JSON.stringify(model)],'Cantilever.json',{type:'application/json'});
    const tr=new DataTransfer();tr.items.add(file);const input=document.querySelector('#file');input.files=tr.files;input.dispatchEvent(new Event('change'));
    for(let i=0;i<100&&!document.querySelector('#feedback').textContent.includes('açıldı ve çözüldü');i++)await new Promise(r=>setTimeout(r,50));
    expect(document.querySelector('#feedback').textContent.includes('açıldı ve çözüldü'),'real fixture file-import solve: '+document.querySelector('#feedback').textContent);
    setDisplay('force');const component=document.querySelector('#diagramMode');component.value='4';component.dispatchEvent(new Event('change'));
    expect(diagramAudit.length===1&&diagramAudit[0].id===11,'3D canvas diagram');
    expect(JSON.stringify(diagramAudit[0].dir)===JSON.stringify([0,0,1]),'local +z for My');
    const close=(a,b)=>Math.abs(a-b)<1e-8;
    expect(close(diagramAudit[0].values[0],30)&&close(diagramAudit[0].values.at(-1),0),'My base +30 kNm and tip 0');
    expect(diagramAudit[0].firstOffset[2]>0,'positive moment drawn along +z');
    expect(document.querySelector('#diagramCaption').textContent.includes('30,000'),'positive extent shown');
    const ca=document.querySelector('#case');ca.value='Reverse';ca.dispatchEvent(new Event('change'));
    expect(close(diagramAudit[0].values[0],-30)&&diagramAudit[0].firstOffset[2]<0,'negative moment drawn along -z');
    component.value='2';component.dispatchEvent(new Event('change'));
    expect(diagramAudit[0].values.every(x=>close(x,10)),'reversed shear +10 kN');
    const view=document.querySelector('#view'), span=()=>Math.hypot(...diagramAudit[0].start.map((v,i)=>v-diagramAudit[0].end[i]));
    const size=span();view.dispatchEvent(new WheelEvent('wheel',{deltaY:-120,cancelable:true}));expect(span()>size,'wheel zoom');
    const end=diagramAudit[0].end.slice();view.dispatchEvent(new KeyboardEvent('keydown',{key:'ArrowRight',cancelable:true}));expect(Math.hypot(...end.map((v,i)=>v-diagramAudit[0].end[i]))>1,'orbit reprojection');
    expect(close(diagramAudit[0].values[0],10),'zoom/orbit preserve engineering values');
    expect(!document.querySelector('#resultDock').open,'details collapsed by default');
    await solveCandidate(structuredClone(initial.source),{});fileTitle='Örnek model';state();document.querySelector('#feedback').textContent='';ca.value='G+0.5Q+HX';ca.dispatchEvent(new Event('change'));setDisplay('force');component.value='4';component.dispatchEvent(new Event('change'));document.querySelector('#reset').click();
    document.documentElement.dataset.smoke='PASS';
   }catch(e){document.documentElement.dataset.smoke='FAIL '+e.message}})();
   return 'started';
  })()";
  await core.ExecuteScriptAsync(js);
  for(int i=0;i<100;i++){
   string status=await core.ExecuteScriptAsync("document.documentElement.dataset.smoke || ''");
   if(status.Contains("PASS")){
    await DrawSmoke(core);
    await MultiSupportSmoke(core);
    await LoadDialogsSmoke(core);
    await ThemeSmoke(core);

   await ClickElement(core,"'.menu details:last-child summary'");
   await ClickElement(core,"'#checkUpdates'");
   for(int j=0;j<50&&qaUpdateRequests==0;j++)await Task.Delay(40);
   if(qaUpdateRequests!=1)throw new Exception("Native Help menu did not deliver one explicit update request.");

    await DefinitionsRedoSmoke(core);
    await ShellAndRectangleSmoke(core);
    using(var evidence=File.Create(Path.Combine(root,"VIEWPORT.png")))await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,evidence);
    File.WriteAllText(log,"PASS: real embedded WebView2 "+wv+"; app window, six menu groups, opt-in Help event (no network in test), 3D canvas, node edit, stale indicator and actual re-solve, real custom cantilever JSON import, in-model My +/-30 kNm and Vz +10 kN / local axes, wheel zoom, orbit and collapsed optional details. Trusted viewport mouse clicks, Escape, degenerate/duplicate reject, XY and XZ existing-node snap, assigned material/support/load, drawn model -4.5 mm / +30 kNm. Scene-select/Delete, protects editing, clears orphan loads and stale results, diagnostic dialog on failure, Ctrl+Z restores and exact re-solve. Esc exits idle drawing, additive Ctrl/Shift joints and Shift-drag box, protected UI input, group supports and atomic undo, exact fixed-fixed verification. Multi-frame uniform/point load dialogs, Gravity signs, scoped add/replace/remove/undo and 3D equilibrium verified. Native light/black/sepia menu, true black, persisted sepia, identical result hashes. Native Ctrl+Y restores group load/support operations; material and section dialogs preserve IDs, validate definitions, and preserve expected solve results. Native rectangular section and multi-shell pressure equilibrium verified. No external browser tab.\r\n",new UTF8Encoding(false));
    Close();return;
   }
   if(status.Contains("FAIL"))throw new Exception(status);
   await Task.Delay(70);
  }
  throw new Exception("UI interaction test timed out.");
 }
 [STAThread]
 static void Main(string[] args) {
  if(args.Length>0 && args[0]=="--batch"){
   if(args.Length!=3){Environment.ExitCode=2;return;}
   try{
    string m=Path.GetFullPath(args[1]),o=Path.GetFullPath(args[2]);
    string problem=Utility("batch",CachePath(false),Quote(m)+" "+Quote(o));
    Environment.ExitCode=problem==null?0:2;
   }catch{Environment.ExitCode=2;}
   return;
  }
  Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
  Application.Run(new Desk(Array.IndexOf(args,"--ui-self-test")>=0));
 }
}