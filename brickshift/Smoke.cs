using System;
using System.IO;
using System.Net;
using System.Reflection;
using System.Threading.Tasks;
class Verify {
 static void Main(string[] argv){
 ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
 var type=Assembly.LoadFrom(argv[0]).GetType("BrickShift.Firmware");
 var flags=BindingFlags.NonPublic|BindingFlags.Instance;
 using(var f=(IDisposable)Activator.CreateInstance(type,flags,null,new object[]{Path.GetFullPath(argv[1]),(Action<string>)Console.WriteLine},null)){
 var task=(Task<string>)type.GetMethod("Prepare",flags).Invoke(f,new object[]{argv[2],Path.GetFullPath(argv[3])});
 Console.WriteLine(task.GetAwaiter().GetResult());
 }
 }
}
