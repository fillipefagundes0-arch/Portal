using System.Diagnostics;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

try {
 var executableDirectory=Path.GetDirectoryName(Environment.ProcessPath)!;
 var settingsPath=Path.Combine(executableDirectory,"portal.config.json");
 var settings=File.Exists(settingsPath)?JsonSerializer.Deserialize<Settings>(File.ReadAllText(settingsPath),new JsonSerializerOptions{PropertyNameCaseInsensitive=true})??new():new Settings();
 for(var index=0;index<args.Length;index++) {
  switch(args[index]) {
   case "--port" when index+1<args.Length:
    if(!int.TryParse(args[++index],out var port)||port is <1 or >65535)throw new ArgumentException("Porta inválida.");
    settings.Address="http://127.0.0.1:"+port;break;
   case "--data" when index+1<args.Length:settings.DataPath=args[++index];break;
   case "--no-browser":settings.OpenBrowser=false;break;
   default:throw new ArgumentException("Opções: --port 5080 --data caminho --no-browser");
  }
 }
 var address=new Uri(settings.Address,UriKind.Absolute);
 if(address.Scheme is not ("http" or "https")||(!address.IsLoopback&&address.Scheme!="https"))throw new ArgumentException("Use HTTP apenas no próprio computador ou configure HTTPS para acesso pela rede.");
 if(System.Net.NetworkInformation.IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(endpoint=>endpoint.Port==address.Port))
  throw new IOException($"A porta {address.Port} já está em uso. Encerre a outra instância do portal ou execute Portal.exe --port {(address.Port==65535?5082:address.Port+1)}. Nenhum navegador foi aberto.");
 var dataPath=Path.GetFullPath(settings.DataPath,executableDirectory);
 Directory.CreateDirectory(dataPath);
 // Hold the data directory for this launcher and its server for the whole run.
 using var dataLock=new FileStream(Path.Combine(dataPath,"portal.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
 Console.Title="Portal de Instrumentação";
 Console.WriteLine("Portal de Instrumentação — Windows");
 Console.WriteLine("Dados: "+dataPath);
 Console.WriteLine("Preparando aplicação…");
 var applicationDirectory=ExtractApplication();
 var start=new ProcessStartInfo(Path.Combine(applicationDirectory,"InstrumentPortal.Api.exe")){WorkingDirectory=applicationDirectory,UseShellExecute=false};
 start.Environment["ASPNETCORE_ENVIRONMENT"]="Production";
 start.Environment["Storage__Provider"]="SQLite";
 start.Environment["Portal__LocalHttp"]=(address.Scheme=="http").ToString();
 var instanceId=Guid.NewGuid().ToString("N");
 var setupToken=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
 start.Environment["Portal__InstanceId"]=instanceId;
 start.Environment["Portal__SetupToken"]=setupToken;
 foreach(var argument in new[]{"--contentRoot",applicationDirectory,"--DataPath",dataPath,"--urls",address.ToString().TrimEnd('/')})start.ArgumentList.Add(argument);
 using var server=Process.Start(start)??throw new InvalidOperationException("Não foi possível iniciar o servidor local.");
 // Both processes share the console; ASP.NET receives Ctrl+C and shuts down cleanly.
 Console.CancelKeyPress+=(_,eventArgs)=>eventArgs.Cancel=true;
 Console.WriteLine("Endereço: "+address);
 Console.WriteLine("Mantenha esta janela aberta. Para encerrar, pressione Ctrl+C.");
 var openTask=OpenWhenReady(server,address,instanceId,setupToken,settings.OpenBrowser);
 await server.WaitForExitAsync();
 await openTask;
 if(server.ExitCode!=0)throw new InvalidOperationException("O portal foi encerrado com erro. Verifique a mensagem acima e se a porta está livre.");
 return 0;
} catch(Exception error) {
 Console.Error.WriteLine("Não foi possível abrir o portal: "+error.Message);
 if(!Console.IsInputRedirected){Console.WriteLine("Pressione Enter para fechar.");Console.ReadLine();}
 return 1;
}

static string ExtractApplication() {
 using var payload=Assembly.GetExecutingAssembly().GetManifestResourceStream("Portal.Payload.zip")??throw new InvalidOperationException("Executável sem pacote interno. Gere-o com scripts/publicar-windows.ps1.");
 var version=Convert.ToHexString(SHA256.HashData(payload)).ToLowerInvariant();payload.Position=0;
 var cache=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"InstrumentPortal","runtime");
 Directory.CreateDirectory(cache);
 using var extractionLock=new FileStream(Path.Combine(cache,version+".lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
 var destination=Path.Combine(cache,version);
 if(File.Exists(Path.Combine(destination,"pronto")))return destination;
 if(Directory.Exists(destination))throw new IOException("Cache incompleto. Renomeie a pasta "+destination+" e tente novamente.");
 var staging=Path.Combine(cache,version+"-"+Guid.NewGuid().ToString("N"));
 ZipFile.ExtractToDirectory(payload,staging);
 if(!File.Exists(Path.Combine(staging,"InstrumentPortal.Api.exe"))||!File.Exists(Path.Combine(staging,"wwwroot","index.html")))throw new InvalidDataException("Pacote interno incompleto.");
 File.WriteAllText(Path.Combine(staging,"pronto"),version);
 Directory.Move(staging,destination);
 return destination;
}

static async Task OpenWhenReady(Process server,Uri address,string instanceId,string setupToken,bool openBrowser) {
 using var client=new HttpClient{Timeout=TimeSpan.FromSeconds(2)};
 while(!server.HasExited) {
  try {
   using var response=await client.GetAsync(new Uri(address,"/health/ready"));
   if(response.IsSuccessStatusCode) {
    using var health=JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    if(!health.RootElement.TryGetProperty("instanceId",out var id)||id.GetString()!=instanceId) {await Task.Delay(500);continue;}
    var initial=health.RootElement.GetProperty("setupRequired").GetBoolean();
    var destination=initial?new Uri(address,"/setup#"+setupToken).ToString():address.ToString();
    if(initial)Console.WriteLine("Crie o administrador no navegador: "+destination);
    if(openBrowser&&!server.HasExited) {
     try{Process.Start(new ProcessStartInfo(destination){UseShellExecute=true});}
     catch(Exception error){Console.WriteLine("Abra o endereço acima no navegador. "+error.Message);}
    }
    return;
   }
  } catch(HttpRequestException) {} catch(TaskCanceledException) {} catch(JsonException) {}
  await Task.Delay(500);
 }
}

sealed class Settings {
 public string Address {get;set;}="http://127.0.0.1:5080";
 public string DataPath {get;set;}="Dados";
 public bool OpenBrowser {get;set;}=true;
}
