#if RUNITY_ZIP_TESTS
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Reflection;
using System.Collections.Generic;
using UnityEditor;

namespace UnityEngine {
 public enum RuntimePlatform { OSXEditor, LinuxEditor, WindowsEditor }
 public static class Application { public static RuntimePlatform platform; public static bool isBatchMode = true; }
 public static class Debug { public static void Log(object x) {} public static void LogError(object x) {} public static void LogWarning(object x) {} }
}
namespace UnityEditor {
 public class AssetPostprocessor { public AssetImporter assetImporter = new AssetImporter(); public string assetPath; }
 public class AssetImporter { public bool importSettingsMissing; }
 public class MenuItem : Attribute { public MenuItem(string s, bool b = false, int i = 0) {} }
 public static class EditorPrefs { public static bool GetBool(string s, bool d) => d; public static void SetBool(string s, bool b) {} }
 public static class Menu { public static void SetChecked(string s, bool b) {} }
 public static class EditorApplication { public static Action delayCall; }
 public static class EditorUtility { public static bool DisplayDialog(string a,string b,string c,string d) => true; }
 public static class AssetDatabase { public static string GenerateUniqueAssetPath(string s) => s; public static void Refresh() {} }
}
public static class ИмпортGLTF { public static string ЧистоеИмя(string s) => s; }
public static class ПакетUnity { public static int Распаковать(string a,string b) => -1; }
public static class Программы { public static void ПредложитьУстановку(string a,string b) {} public static string Найти(string s) => null; }
public static class АвтораспаковкаМоделей { public static HashSet<string> пропустить = new HashSet<string>(); }

static class Test {
 static string root;
 static int passed;
 static void Check(bool b, string name) { if (!b) throw new Exception(name); passed++; Console.WriteLine("PASS " + name); }
 static void Throws(Action a, string name) { try { a(); } catch (InvalidDataException) { Check(true,name); return; } throw new Exception("Did not reject " + name); }
 static string Zip(string name, params (string, string)[] entries) {
  string path=Path.Combine(root,name); using (var z=ZipFile.Open(path,ZipArchiveMode.Create)) foreach (var e in entries) { var x=z.CreateEntry(e.Item1); using(var w=new StreamWriter(x.Open())) w.Write(e.Item2); } return path;
 }
 static void Main() {
  root=Path.Combine(Path.GetTempPath(),"runity-tests-"+Guid.NewGuid().ToString("N")); Directory.CreateDirectory(root);
  try { Run(); Console.WriteLine("Passed " + passed); } finally { Directory.Delete(root,true); }
 }
 static void Run() {
  string dest=Path.Combine(root,"out"); Directory.CreateDirectory(dest);
  string normal=Zip("normal.zip",("dir/a.txt","hello"),("../escape.txt","bad"));
  var budget=new ZipExtractionBudget(10,100,100); SafeZipExtraction.Extract(normal,dest,budget);
  Check(File.ReadAllText(Path.Combine(dest,"dir/a.txt"))=="hello" && !File.Exists(Path.Combine(root,"escape.txt")),"normal ZIP and Zip Slip");
  Throws(()=>SafeZipExtraction.Extract(Zip("count.zip",("a","a"),("b","b")),Path.Combine(root,"count"),new ZipExtractionBudget(1,100,100)),"entry count");
  string many=Path.Combine(root,"many.zip"); using(var z=ZipFile.Open(many,ZipArchiveMode.Create)) for(int i=0;i<ZipExtractionBudget.MaxEntries+1;i++) z.CreateEntry(i.ToString());
  Throws(()=>SafeZipExtraction.Extract(many,Path.Combine(root,"many"),new ZipExtractionBudget()),"production entry count limit");
  Throws(()=>SafeZipExtraction.Extract(Zip("size.zip",("a","123456")),Path.Combine(root,"size"),new ZipExtractionBudget(10,5,100)),"entry size metadata");
  Throws(()=>SafeZipExtraction.Extract(Zip("total.zip",("a","1234"),("b","5678")),Path.Combine(root,"total"),new ZipExtractionBudget(10,10,7)),"total size");
  var shared=new ZipExtractionBudget(10,10,7); SafeZipExtraction.Extract(Zip("one.zip",("a","1234")),Path.Combine(root,"one"),shared);
  Throws(()=>SafeZipExtraction.Extract(Zip("two.zip",("b","5678")),Path.Combine(root,"two"),shared),"shared nested budget");
  var target=new MemoryStream(); Throws(()=>SafeZipExtraction.CopyLimited(new MemoryStream(new byte[8]),target,new ZipExtractionBudget(10,5,100)),"actual bytes despite untrusted metadata"); Check(target.Length==0,"reject before writing excess bytes");
  // Modify the central directory's advertised uncompressed size without changing compressed data.
  string forged=Zip("forged.zip",("a",new string('x',100))); byte[] bytes=File.ReadAllBytes(forged);
  int central=Enumerable.Range(0,bytes.Length-4).First(i=>BitConverter.ToUInt32(bytes,i)==0x02014b50); Array.Copy(BitConverter.GetBytes(1),0,bytes,central+24,4); File.WriteAllBytes(forged,bytes);
  string forgedOut=Path.Combine(root,"forged");
  try { SafeZipExtraction.Extract(forged,forgedOut,new ZipExtractionBudget(10,20,1000)); }
  catch (InvalidDataException) { }
  Check(!File.Exists(Path.Combine(forgedOut,"a")) || new FileInfo(Path.Combine(forgedOut,"a")).Length <= 20,"forged ZIP length cannot exceed actual limit");
  // Integration with importer stubs: a failing nested ZIP must not overwrite staged siblings.
  string inner=Zip("inner.zip",("keep.txt","overwrite"),("huge.txt",new string('q',200))); byte[] nested=File.ReadAllBytes(inner);
  string outer=Path.Combine(root,"outer.zip"); using(var z=ZipFile.Open(outer,ZipArchiveMode.Create)) { using(var w=new StreamWriter(z.CreateEntry("inner/keep.txt").Open())) w.Write("original"); using(var stream=z.CreateEntry("inner.zip").Open()) stream.Write(nested,0,nested.Length); }
  string stage=Path.Combine(root,"stage"); Directory.CreateDirectory(stage); SafeZipExtraction.Extract(outer,stage,new ZipExtractionBudget(100,10000,10000));
  var method=typeof(РаспаковкаАрхивов).GetMethod("РаспаковатьВложенные",BindingFlags.NonPublic|BindingFlags.Static);
  method.Invoke(null,new object[]{stage,new ZipExtractionBudget(100,50,10000)});
  Check(File.ReadAllText(Path.Combine(stage,"inner/keep.txt"))=="original" && File.Exists(Path.Combine(stage,"inner.zip")) && !File.Exists(Path.Combine(stage,"inner/huge.txt")),"nested failure preserves existing contents and archive");
  string good=Zip("good.zip",("asset.txt","ok")); Check(РаспаковкаАрхивов.Распаковать(good) && File.ReadAllText(Path.Combine(root,"good/asset.txt"))=="ok", "normal importer publication");
  string existing=Path.Combine(root,"normal"); Directory.CreateDirectory(existing); File.WriteAllText(Path.Combine(existing,"keep.txt"),"existing");
  Check(!РаспаковкаАрхивов.Распаковать(normal) && File.ReadAllText(Path.Combine(existing,"keep.txt"))=="existing", "publication collision preserves existing directory");
  string rejected=Zip("rejected.zip",("early.txt","new"),("large.txt","x")); byte[] bad=File.ReadAllBytes(rejected);
  int last=Enumerable.Range(0,bad.Length-4).Last(i=>BitConverter.ToUInt32(bad,i)==0x02014b50); Array.Copy(BitConverter.GetBytes(0x40000001),0,bad,last+24,4); File.WriteAllBytes(rejected,bad);
  string prior=Path.Combine(root,"rejected"); Directory.CreateDirectory(prior); File.WriteAllText(Path.Combine(prior,"early.txt"),"existing");
  Check(!РаспаковкаАрхивов.Распаковать(rejected) && File.ReadAllText(Path.Combine(prior,"early.txt"))=="existing" && Directory.GetFiles(prior).Length==1, "limit failure preserves existing files");
 }
}

#endif
