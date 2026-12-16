using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

internal sealed class ReleaseCandidate
{
 public string Tag, Notes, Digest, Name;
 public ReleaseVersion Version;
 public bool Preview;
 public long Bytes;
 public Uri Asset;
 public bool SafeAsset {get{return Asset!=null&&Digest!=null&&Bytes>0;}}
}

internal sealed class ReleaseVersion : IComparable<ReleaseVersion>
{
 static readonly Regex Pattern=new Regex(@"^v?(0|[1-9][0-9]{0,7})\.(0|[1-9][0-9]{0,7})\.(0|[1-9][0-9]{0,7})(?:-([0-9A-Za-z-]{1,20}(?:\.[0-9A-Za-z-]{1,20}){0,5}))?$",RegexOptions.CultureInvariant);
 static readonly Regex Numeric=new Regex(@"^[0-9]+$",RegexOptions.CultureInvariant);
 public readonly string Semver;
 readonly int[] parts;
 readonly string[] preview;
 ReleaseVersion(string s,int[] p,string[] tags){Semver=s;parts=p;preview=tags;}
 public static ReleaseVersion Parse(string s)
 {
  if(String.IsNullOrEmpty(s)||s.Length>130)return null;
  var m=Pattern.Match(s);
  if(!m.Success||m.Length!=s.Length)return null;
  string[] p=m.Groups[4].Success?m.Groups[4].Value.Split('.'):new string[0];
  if(p.Any(x=>Numeric.IsMatch(x)&&x.Length>1&&x[0]=='0'))return null;
  return new ReleaseVersion(s[0]=='v'?s.Substring(1):s,new[]{Int32.Parse(m.Groups[1].Value),Int32.Parse(m.Groups[2].Value),Int32.Parse(m.Groups[3].Value)},p);
 }
 public int CompareTo(ReleaseVersion other)
 {
  for(int i=0;i<3;i++){int n=parts[i].CompareTo(other.parts[i]);if(n!=0)return n;}
  if(preview.Length==0||other.preview.Length==0)return (other.preview.Length==0?0:1)-(preview.Length==0?0:1);
  for(int i=0;i<Math.Min(preview.Length,other.preview.Length);i++){
   string a=preview[i],b=other.preview[i];bool an=Numeric.IsMatch(a),bn=Numeric.IsMatch(b);
   int n=an!=bn?(an?-1:1):an&&a.Length!=b.Length?a.Length.CompareTo(b.Length):String.CompareOrdinal(a,b);
   if(n!=0)return n;
  }
  return preview.Length.CompareTo(other.preview.Length);
 }
}

internal static class SafeUpdater
{
 public const string CurrentVersion="0.5.4";
 public const string ReleasesPage="https://github.com/bilalakkaya/OpenSees_Analysis_Tool/releases";
 const string Api="https://api.github.com/repos/bilalakkaya/OpenSees_Analysis_Tool/releases";
 const long MaxZip=32L*1024*1024, MaxExpanded=72L*1024*1024;
 const int MaxMetadata=2*1024*1024;
 static readonly Regex DigestPattern=new Regex(@"^sha256:[a-fA-F0-9]{64}$",RegexOptions.CultureInvariant);
 static readonly Regex CdnPath=new Regex(@"^/github-production-release-asset(?:-[a-z0-9]+)?/[A-Za-z0-9/_-]+$",RegexOptions.CultureInvariant);
 static readonly HashSet<string> KnownFiles=new HashSet<string>(new[]{
  "BASLAT.txt","CerceveLab.exe","DesktopLauncher.cs","Updater.cs","LICENSE","Microsoft.Web.WebView2.Core.dll",
  "Microsoft.Web.WebView2.WinForms.dll","NOTICE.txt","WebView2-SDK-LICENSE.txt","WebView2Loader.dll",
  "app/batch.py","app/bootstrap.py","app/engine.py","app/modelio.py","app/server.py","app/ui.html",
  "runtime/libcrypto-3.dll","runtime/libffi-8.dll","runtime/libssl-3.dll","runtime/LICENSE.txt","runtime/pyexpat.pyd",
  "runtime/python.cat","runtime/python.exe","runtime/python3.dll","runtime/python312.dll","runtime/python312.zip",
  "runtime/python312._pth","runtime/pythonw.exe","runtime/select.pyd","runtime/sqlite3.dll","runtime/unicodedata.pyd",
  "runtime/vcruntime140.dll","runtime/vcruntime140_1.dll","runtime/winsound.pyd","runtime/_asyncio.pyd","runtime/_bz2.pyd",
  "runtime/_ctypes.pyd","runtime/_decimal.pyd","runtime/_elementtree.pyd","runtime/_hashlib.pyd","runtime/_lzma.pyd",
  "runtime/_msi.pyd","runtime/_multiprocessing.pyd","runtime/_overlapped.pyd","runtime/_queue.pyd","runtime/_socket.pyd",
  "runtime/_sqlite3.pyd","runtime/_ssl.pyd","runtime/_uuid.pyd","runtime/_wmi.pyd","runtime/_zoneinfo.pyd"
 },StringComparer.Ordinal);
 // NOTICE and source files are optional. Required files keep the supported packaging layout narrow.
 static readonly HashSet<string> Required=new HashSet<string>(new[]{
  "BASLAT.txt","CerceveLab.exe","LICENSE","Microsoft.Web.WebView2.Core.dll","Microsoft.Web.WebView2.WinForms.dll",
  "WebView2-SDK-LICENSE.txt","WebView2Loader.dll","app/batch.py","app/bootstrap.py","app/engine.py","app/modelio.py",
  "app/server.py","app/ui.html","runtime/LICENSE.txt","runtime/python.exe","runtime/python312.dll","runtime/python312.zip",
  "runtime/python312._pth"
 },StringComparer.Ordinal);
 static bool TlsHost(Uri u,string host){
  return u!=null&&u.IsAbsoluteUri&&u.Scheme==Uri.UriSchemeHttps&&u.Host==host&&u.IsDefaultPort&&u.UserInfo.Length==0&&u.Fragment.Length==0;
 }
 internal static bool AllowedRedirect(Uri u){
  return TlsHost(u,"release-assets.githubusercontent.com")&&CdnPath.IsMatch(u.AbsolutePath);
 }
 static Uri ExactAsset(string tag,string name){
  return new Uri(ReleasesPage+"/download/"+Uri.EscapeDataString(tag)+"/"+Uri.EscapeDataString(name));
 }
 static object Val(Dictionary<string,object> node,string k){object v;return node!=null&&node.TryGetValue(k,out v)?v:null;}
 static string Str(Dictionary<string,object> node,string k){return Val(node,k) as string;}
 static bool Flag(Dictionary<string,object> node,string k){return Object.Equals(Val(node,k),true);}
 static long Count(Dictionary<string,object> node,string k){
  object v=Val(node,k);if(v is int)return (int)v;if(v is long)return (long)v;return 0;
 }
 internal static ReleaseCandidate SelectRelease(IEnumerable<object> rows,string installed)
 {
  var prior=ReleaseVersion.Parse(installed);
  if(prior==null)throw new InvalidDataException("Çalışan sürüm okunamadı.");
  ReleaseCandidate best=null;
  foreach(var row in rows){
   var r=row as Dictionary<string,object>;string tag=Str(r,"tag_name");
   var version=ReleaseVersion.Parse(tag);
   if(r==null||!(Val(r,"draft") is bool)||Flag(r,"draft")||version==null||version.CompareTo(prior)<=0)continue;
   if(best!=null&&version.CompareTo(best.Version)<=0)continue;
   string name="OpenSees-Analysis-Tool-v"+version.Semver+"-Windows-x64.zip";
   var c=new ReleaseCandidate{ Tag=tag,Version=version,Name=name,Preview=Flag(r,"prerelease")||version.Semver.Contains("-") };
   string body=Str(r,"body")??"";c.Notes=body.Substring(0,Math.Min(body.Length,12000));
   var assets=Val(r,"assets") as object[];
   if(assets!=null){
    var found=assets.Select(x=>x as Dictionary<string,object>).Where(x=>Str(x,"name")==name).ToArray();
    if(found.Length==1){
     var a=found[0];string sha=Str(a,"digest");long size=Count(a,"size");
     var expected=ExactAsset(tag,name);
     if(Str(a,"state")=="uploaded"&&Str(a,"browser_download_url")==expected.AbsoluteUri&&
        sha!=null&&sha.Length==71&&DigestPattern.IsMatch(sha)&&size>1024&&size<=MaxZip){
      c.Asset=expected;c.Digest=sha.Substring(7).ToLowerInvariant();c.Bytes=size;
     }
    }
   }
   best=c;
  }
  return best;
 }
 static HttpWebRequest Req(Uri uri,string accept){
  ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
  var q=(HttpWebRequest)WebRequest.Create(uri);q.Method="GET";
  q.AllowAutoRedirect=false;q.UserAgent="OpenSeesAnalysisTool-Updater/"+CurrentVersion;
  q.Accept=accept;q.Timeout=20000;q.ReadWriteTimeout=12000;
  q.UseDefaultCredentials=false;q.Credentials=null;q.PreAuthenticate=false;
  q.Headers[HttpRequestHeader.CacheControl]="no-cache";
  return q;
 }
 static void CopyBounded(Stream src,Stream dst,long cap,long expected,Stopwatch budget){
  byte[] b=new byte[65536];long total=0;int n;
  while((n=src.Read(b,0,b.Length))>0){
   if(budget!=null&&budget.Elapsed.TotalSeconds>90)throw new InvalidDataException("Güncelleme zaman sınırı aşıldı.");
   total+=n;if(total>cap||expected>=0&&total>expected)throw new InvalidDataException("Boyut sınırı aşıldı.");
   dst.Write(b,0,n);
  }
  if(expected>=0&&total!=expected)throw new InvalidDataException("Dosya boyutu doğrulanmadı.");
 }
 public static ReleaseCandidate Check()
 {
  var all=new List<object>();var json=new JavaScriptSerializer{MaxJsonLength=MaxMetadata,RecursionLimit=40};
  for(int p=1;p<=3;p++){
   var request=Req(new Uri(Api+"?per_page=100&page="+p),"application/vnd.github+json");
   request.Headers["X-GitHub-Api-Version"]="2022-11-28";
   using(var response=(HttpWebResponse)request.GetResponse())
   using(var mem=new MemoryStream()){
    if(response.StatusCode!=HttpStatusCode.OK||response.ContentLength>MaxMetadata)
     throw new InvalidDataException("GitHub sürüm verisi doğrulanmadı.");
    using(var s=response.GetResponseStream())CopyBounded(s,mem,MaxMetadata,-1,Stopwatch.StartNew());
    var rows=json.DeserializeObject(Encoding.UTF8.GetString(mem.ToArray())) as object[];
    if(rows==null||rows.Length>100)throw new InvalidDataException("GitHub sürüm listesi beklenen biçimde değil.");
    all.AddRange(rows);if(rows.Length<100)break;
   }
  }
  return SelectRelease(all,CurrentVersion);
 }
 static void Download(ReleaseCandidate c,string path){
  Uri u=c.Asset; Stopwatch timer=Stopwatch.StartNew();
  for(int hop=0;hop<4;hop++){
   if(hop==0?u==null||!TlsHost(u,"github.com")||u.AbsoluteUri!=ExactAsset(c.Tag,c.Name).AbsoluteUri:!AllowedRedirect(u))
    throw new InvalidDataException("Güncelleme indirme adresi doğrulanmadı.");
   var q=Req(u,"application/octet-stream");
   using(var r=(HttpWebResponse)q.GetResponse()){
    int code=(int)r.StatusCode;
    if(code==301||code==302||code==303||code==307||code==308){
     var h=r.Headers["Location"];Uri next;
     if(String.IsNullOrEmpty(h)||!Uri.TryCreate(h,UriKind.Absolute,out next)||!AllowedRedirect(next))
      throw new InvalidDataException("GitHub dosya yönlendirmesi doğrulanmadı.");
     u=next;continue;
    }
    if(code!=200||(r.ContentLength>=0&&r.ContentLength!=c.Bytes))
     throw new InvalidDataException("GitHub dosya boyutu doğrulanmadı.");
    using(var dst=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
    using(var stream=r.GetResponseStream())CopyBounded(stream,dst,MaxZip,c.Bytes,timer);
    return;
   }
  }
  throw new InvalidDataException("Çok fazla indirme yönlendirmesi.");
 }
 static bool HasPath(string p){return File.Exists(p)||Directory.Exists(p);}
 static void NonReparse(string path){
  for(var d=new DirectoryInfo(path);d!=null;d=d.Parent){
   FileAttributes attr;
   try{attr=File.GetAttributes(d.FullName);}
   catch(FileNotFoundException){continue;}
   catch(DirectoryNotFoundException){continue;}
   if((attr&FileAttributes.ReparsePoint)!=0)
    throw new InvalidDataException("Bağlantılı klasör veya yeniden ayrıştırma noktası kullanılmaz.");
  }
 }
 static string Hex(byte[] h){return BitConverter.ToString(h).Replace("-","").ToLowerInvariant();}
 internal static void VerifyAndExtract(Stream archive,string expected,string target){
  if(expected==null||expected.Length!=64||!DigestPattern.IsMatch("sha256:"+expected)||
      !archive.CanSeek||archive.Length>MaxZip)throw new InvalidDataException("Arşiv doğrulama bilgileri geçersiz.");
  archive.Position=0;
  using(var sh=SHA256.Create())if(!String.Equals(Hex(sh.ComputeHash(archive)),expected,StringComparison.OrdinalIgnoreCase))
   throw new InvalidDataException("SHA-256 uyuşmuyor. Hiçbir dosya kurulmadı.");
  archive.Position=0;
  if(HasPath(target))throw new IOException("Hedef zaten var. Üzerine yazılmadı.");
  NonReparse(Path.GetDirectoryName(target));
  using(var z=new ZipArchive(archive,ZipArchiveMode.Read,true)){
   if(z.Entries.Count==0||z.Entries.Count>80)throw new InvalidDataException("Arşiv giriş sayısı geçersiz.");
   var files=new Dictionary<string,ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
   long total=0;
   foreach(var e in z.Entries){
    string n=e.FullName.Replace('\\','/');bool directory=n.EndsWith("/",StringComparison.Ordinal);
    int mode=(e.ExternalAttributes>>16)&0xF000;
    if((e.ExternalAttributes&0x400)!=0 || (mode!=0&&mode!=(directory?0x4000:0x8000)))
     throw new InvalidDataException("Arşiv bağlantı, yeniden ayrıştırma veya özel dosya içeriyor.");
    if(directory){
     if((n!="app/"&&n!="runtime/")||e.Length!=0||files.ContainsKey(n))throw new InvalidDataException("Beklenmeyen arşiv klasörü.");
     files.Add(n,e);continue;
    }
    if(!KnownFiles.Contains(n)||files.ContainsKey(n)||e.Length<=0)
     throw new InvalidDataException("Arşivde bilinmeyen, boş, tekrarlı veya güvensiz bir dosya yolu var.");
    if(e.Length>MaxExpanded-total)throw new InvalidDataException("Arşiv açılım sınırı aşıldı.");
    total+=e.Length;files.Add(n,e);
   }
   if(!Required.All(files.ContainsKey))throw new InvalidDataException("Beklenen Windows paket düzeni bulunmadı.");
   Directory.CreateDirectory(target);NonReparse(target);
   var root=Path.GetFullPath(target).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
   foreach(var e in files){
    if(e.Key.EndsWith("/",StringComparison.Ordinal))continue;
    string path=Path.GetFullPath(Path.Combine(root,e.Key.Replace('/',Path.DirectorySeparatorChar)));
    if(!path.StartsWith(root,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Arşiv hedefin dışına çıkıyor.");
    string parent=Path.GetDirectoryName(path);NonReparse(parent);Directory.CreateDirectory(parent);NonReparse(parent);
    using(var f=e.Value.Open())using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
     CopyBounded(f,file,MaxExpanded,e.Value.Length,null);
   }
  }
 }


 [System.Runtime.InteropServices.DllImport("kernel32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode,SetLastError=true,ExactSpelling=true)]
 static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFileW(string path,uint access,uint share,
     IntPtr attributes,uint disposition,uint flags,IntPtr template);
 internal static FileStream OpenZoneMarker(string file,bool create){
  // Legacy .NET Framework path checks reject ADS; use the documented Win32 file API for the single trusted stream.
  var h=CreateFileW(file+":Zone.Identifier",create?0x40000000u:0x80000000u,0,IntPtr.Zero,create?1u:3u,0x80,IntPtr.Zero);
  if(h.IsInvalid){int error=System.Runtime.InteropServices.Marshal.GetLastWin32Error();h.Dispose();throw new System.ComponentModel.Win32Exception(error);}
  return new FileStream(h,create?FileAccess.Write:FileAccess.Read);
 }
 public static string Install(ReleaseCandidate c)
 {
  if(c==null||!c.SafeAsset)throw new InvalidDataException("GitHub dosya doğrulaması eksik.");
  string app=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OpenSeesAnalysisTool");
  string versions=Path.Combine(app,"versions");
  NonReparse(versions);Directory.CreateDirectory(versions);NonReparse(versions);
  if(HasPath(Path.Combine(versions,"v"+c.Version.Semver)))throw new IOException("Bu sürüm klasörü zaten var. Eski dosyalara dokunulmadı.");
  string stage=Path.Combine(versions,".stage-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(stage);NonReparse(stage);
  string zipped=Path.Combine(stage,"release.zip");
  Download(c,zipped);
  return PublishVerified(c,zipped,versions,stage);
 }
 internal static string PublishVerified(ReleaseCandidate c,string zipped,string versions,string stage)
 {
  if(c==null||!c.SafeAsset)throw new InvalidDataException("GitHub dosya doğrulaması eksik.");
  if(!String.Equals(Path.GetDirectoryName(Path.GetFullPath(stage)),Path.GetFullPath(versions),StringComparison.OrdinalIgnoreCase)||
      !Path.GetFileName(stage).StartsWith(".stage-",StringComparison.Ordinal))
   throw new InvalidDataException("Geçici kurulum yolu doğrulanamadı.");
  string final=Path.Combine(versions,"v"+c.Version.Semver);
  NonReparse(versions);NonReparse(stage);
  if(HasPath(final))throw new IOException("Bu sürüm klasörü zaten var. Eski dosyalara dokunulmadı.");
  string unpack=Path.Combine(stage,"files");
  using(var file=new FileStream(zipped,FileMode.Open,FileAccess.Read,FileShare.Read)){
   if(file.Length!=c.Bytes)throw new InvalidDataException("GitHub dosya boyutu doğrulanmadı.");
   VerifyAndExtract(file,c.Digest,unpack);
  }
  // Mark only the user-launched EXE; leave dependent .NET assemblies loadable.
  using(var marker=OpenZoneMarker(Path.Combine(unpack,"CerceveLab.exe"),true))
  using(var writer=new StreamWriter(marker,Encoding.ASCII))
   writer.Write("[ZoneTransfer]\r\nZoneId=3\r\nHostUrl="+c.Asset.AbsoluteUri+"\r\n");
  NonReparse(unpack);NonReparse(versions);
  Directory.Move(unpack,final);
  return final;
 }
}
