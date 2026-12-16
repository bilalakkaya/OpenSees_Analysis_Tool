using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

internal static class UpdaterSelfTests
{
 static readonly string[] Minimum={
 "BASLAT.txt","CerceveLab.exe","LICENSE","Microsoft.Web.WebView2.Core.dll","Microsoft.Web.WebView2.WinForms.dll",
 "WebView2-SDK-LICENSE.txt","WebView2Loader.dll","app/batch.py","app/bootstrap.py","app/engine.py","app/modelio.py",
 "app/server.py","app/ui.html","runtime/LICENSE.txt","runtime/python.exe","runtime/python312.dll","runtime/python312.zip","runtime/python312._pth"};
 static void Must(bool b,string name){if(!b)throw new Exception("TEST FAILED: "+name);}
 static MemoryStream Zip(string odd,int flags)
 {
  var mem=new MemoryStream();
  using(var z=new ZipArchive(mem,ZipArchiveMode.Create,true)){
   foreach(var n in Minimum)Add(z,n,0);
   if(odd!=null)Add(z,odd,flags);
  }
  mem.Position=0;return mem;
 }
 static void Add(ZipArchive z,string n,int flags){
  var entry=z.CreateEntry(n);entry.ExternalAttributes=flags;
  using(var w=new StreamWriter(entry.Open()))w.Write("Benign verification fixture");
 }
 static string Sha(Stream m){m.Position=0;using(var s=SHA256.Create())return BitConverter.ToString(s.ComputeHash(m)).Replace("-","").ToLowerInvariant();}
 static void Reject(Stream m,string hash,string root,string reason)
 {
  string path=Path.Combine(root,"reject-"+Guid.NewGuid().ToString("N"));
  bool denied=false;
  try{SafeUpdater.VerifyAndExtract(m,hash,path);}
  catch(InvalidDataException){denied=true;}
  Must(denied&&!Directory.Exists(path),reason+" before writing any version files");
 }
 static Dictionary<string,object> Row(string tag,bool draft,bool preview,string sha,string url=null)
 {
  string sem=tag.StartsWith("v",StringComparison.Ordinal)?tag.Substring(1):tag;
  string name="OpenSees-Analysis-Tool-v"+sem+"-Windows-x64.zip";
  string u=url??SafeUpdater.ReleasesPage+"/download/"+tag+"/"+name;
  var asset=new Dictionary<string,object>{{"name",name},{"digest",sha},{"size",12345},{"browser_download_url",u},{"state","uploaded"}};
  return new Dictionary<string,object>{{"tag_name",tag},{"draft",draft},{"prerelease",preview},{"body","synthetic notes"},{"assets",new object[]{asset}}};
 }
 public static int Main(string[] args)
 {
  string work=args[0];Directory.CreateDirectory(work);
  string validSha="sha256:"+new string('f',64);
  var versions=new object[]{Row("v0.5.5-rc.2",false,true,validSha),Row("v0.5.7",true,false,validSha),
   Row("v0.5.5-rc.10",false,true,validSha),Row("v0.5.3",false,false,validSha),Row("rolling",false,false,validSha)};
  var newest=SafeUpdater.SelectRelease(versions,"0.5.4");
  Must(newest!=null&&newest.Tag=="v0.5.5-rc.10"&&newest.Preview&&newest.SafeAsset,"unordered SemVer previews");
  Must(SafeUpdater.SelectRelease(new object[]{Row("v0.5.5",false,false,null)},"0.5.4").SafeAsset==false,"missing digest refuses");
  Must(!SafeUpdater.SelectRelease(new object[]{Row("v0.5.5",false,false,validSha,"https://github.com/other/repo/releases/download/v0.5.5/OpenSees-Analysis-Tool-v0.5.5-Windows-x64.zip")},"0.5.4").SafeAsset,"wrong owner/repo refused");
  Must(SafeUpdater.SelectRelease(new object[]{Row("v0.5.4",false,false,validSha)},"0.5.4")==null,"no same or earlier version");
  Must(SafeUpdater.AllowedRedirect(new Uri("https://release-assets.githubusercontent.com/github-production-release-asset/12/abcd-ef?sig=x")),"bounded official redirect");
  foreach(string u in new[]{"http://release-assets.githubusercontent.com/github-production-release-asset/12/a",
    "https://release-assets.githubusercontent.com.evil.invalid/github-production-release-asset/12/a",
    "https://evil@release-assets.githubusercontent.com/github-production-release-asset/12/a",
    "https://release-assets.githubusercontent.com/unrelated/12/a","https://github.com/other/repo"})
   Must(!SafeUpdater.AllowedRedirect(new Uri(u)),"wrong redirect rejected");
  foreach(string n in new[]{"../outside.txt","app/../outside.txt","/absolute.txt",@"..\escape.txt","C:/abs.exe",
    @"runtime\python.exe:ads","runtime/CON.txt","runtime/python.exe.","app/UI.HTML","app/ui.html","other.dll","runtime/opensees.pyd"})
   using(var zip=Zip(n,0))Reject(zip,Sha(zip),work,n);
  using(var zip=Zip("NOTICE.txt",unchecked((int)0xA0000000)))Reject(zip,Sha(zip),work,"symlink external attributes");
  using(var zip=Zip("NOTICE.txt",0x400))Reject(zip,Sha(zip),work,"reparse external attributes");
  using(var zip=Zip(null,0))Reject(zip,new string('0',64),work,"wrong digest");
  using(var zip=Zip(null,0)){
   byte[] b=zip.ToArray();
   for(int i=0;i+28<b.Length;i++)if(b[i]==0x50&&b[i+1]==0x4b&&b[i+2]==1&&b[i+3]==2){
    byte[] excessive=BitConverter.GetBytes(80*1024*1024);
    Buffer.BlockCopy(excessive,0,b,i+24,4);break;
   }
   using(var big=new MemoryStream(b))Reject(big,Sha(big),work,"declared excessive ZIP expansion");
  }
  var old=Path.Combine(work,"keep-existing");
  Directory.CreateDirectory(old);string oldPath=Path.Combine(old,"sentinel.txt");File.WriteAllText(oldPath,"unchanged");
  using(var zip=Zip(null,0)){
   bool blocked=false;
   try{SafeUpdater.VerifyAndExtract(zip,Sha(zip),old);}
   catch(IOException){blocked=true;}
   Must(blocked&&File.ReadAllText(oldPath)=="unchanged","never overwrites prior release");
  }
  using(var zip=Zip(null,0)){
   string output=Path.Combine(work,"safe-extracted");
   SafeUpdater.VerifyAndExtract(zip,Sha(zip),output);
   Must(File.Exists(Path.Combine(output,"runtime","python.exe")),"accepted benign allowlisted layout");
  }
  if(args.Length>1){

   var versionsPath=Path.Combine(work,"versions");Directory.CreateDirectory(versionsPath);
   var prior=Directory.CreateDirectory(Path.Combine(versionsPath,"v0.5.4")).FullName;
   var oldSentinel=Path.Combine(prior,"sentinel.txt");File.WriteAllText(oldSentinel,"prior");
   var stagePath=Directory.CreateDirectory(Path.Combine(versionsPath,".stage-fixture")).FullName;
   var staged=Path.Combine(stagePath,"release.zip");File.Copy(args[1],staged);
   using(var s=File.OpenRead(staged)){newest.Bytes=s.Length;newest.Digest=Sha(s);}
   var installed=SafeUpdater.PublishVerified(newest,staged,versionsPath,stagePath);
   Must(Path.GetFileName(installed)=="v0.5.5-rc.10"&&File.Exists(Path.Combine(installed,"CerceveLab.exe")),"side-by-side staging publish");
   Must(File.ReadAllText(oldSentinel)=="prior","older version unchanged");
   using(var marker=SafeUpdater.OpenZoneMarker(Path.Combine(installed,"CerceveLab.exe"),false))
   using(var reader=new StreamReader(marker))
    Must(reader.ReadToEnd().Contains("ZoneId=3"),"download reputation mark preserved");
   bool duplicate=false;
   try{SafeUpdater.PublishVerified(newest,staged,versionsPath,stagePath);}
   catch(IOException){duplicate=true;}
   Must(duplicate&&File.Exists(Path.Combine(installed,"CerceveLab.exe")),"published version not overwritten");
   Console.WriteLine("PASS: prior public ZIP staged side by side offline; no EXE launch; Zone.Identifier preserved and repeat refused.");
   using(var z=File.OpenRead(args[1])){
    string output=Path.Combine(work,"official-v054-layout");
    SafeUpdater.VerifyAndExtract(z,Sha(z),output);
    Must(File.Exists(Path.Combine(output,"CerceveLab.exe")),"real previous public package structural compatibility");
   }
  }
  Console.WriteLine("PASS: prerelease order, canonical host/assets, no downgrade, digest, traversal/ADS/reparse/symlink/high size, allowlist, old versions intact. No network.");
  return 0;
 }
}
