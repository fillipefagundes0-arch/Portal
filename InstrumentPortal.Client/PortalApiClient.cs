using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Net.Http.Json;
using InstrumentPortal.Shared;
namespace InstrumentPortal.Client;

public sealed class PortalApiClient(HttpClient http,RegistrationDraft draft) {
 string? csrf;
 public CurrentUser? User {get;private set;}
 public bool CanEdit=>User is {Role:PortalRole.Administrator or PortalRole.Engineer};
 public async Task<SessionDto> Session() {var result=await Get<SessionDto>("api/auth/session");csrf=result.CsrfToken;User=result.User;return result;}
 public async Task Login(string login,string password) {await Post<CurrentUser>("api/auth/login",new LoginRequest(login,password));await Session();}
 public async Task Logout() {await Post<bool>("api/auth/logout",new{});User=null;csrf=null;draft.Clear();}
 public async Task<T> Get<T>(string path,CancellationToken ct=default)=>await Read<T>(await http.GetAsync(CleanQuery(path),ct),ct);
 public async Task<T> Post<T>(string path,object body,CancellationToken ct=default)=>await Send<T>(path,JsonContent.Create(body,options:PortalJson.Options),ct);
 public async Task<T> Send<T>(string path,HttpContent content,CancellationToken ct=default) {
  if(csrf is null) await Session();using var request=new HttpRequestMessage(HttpMethod.Post,path){Content=content};request.Headers.Add("X-CSRF-TOKEN",csrf);return await Read<T>(await http.SendAsync(request,ct),ct);
 }
 public Task<PageResult<EngineeringNode>> Nodes(NodeFilter f,CancellationToken ct=default)=>Get<PageResult<EngineeringNode>>($"api/nodes?kind={f.Kind}&query={Uri.EscapeDataString(f.Query)}&plantId={f.PlantId}&unitId={f.UnitId}&equipmentId={f.EquipmentId}&systemId={f.SystemId}&ownerId={f.OwnerId}&page={f.Page}&pageSize={f.PageSize}",ct);
 static string CleanQuery(string path) {
  var parts=path.Split('?',2);if(parts.Length==1)return path;
  var query=string.Join("&",parts[1].Split('&').Where(pair=>pair.Contains('=')&&pair.Split('=',2)[1].Length>0));
  return query.Length==0?parts[0]:parts[0]+"?"+query;
 }
 public Task<EngineeringNode> Node(Guid id)=>Get<EngineeringNode>($"api/nodes/{id}");
 public static string Detail(Guid id)=>$"/entity/{id}";
 static async Task<T> Read<T>(HttpResponseMessage response,CancellationToken ct) {
  using(response) {
   if(!response.IsSuccessStatusCode) {
    var detail=response.StatusCode switch {HttpStatusCode.Unauthorized=>"Sua sessão expirou. Entre novamente.",HttpStatusCode.Forbidden=>"Seu perfil não permite esta operação.",HttpStatusCode.TooManyRequests=>"Muitas tentativas. Aguarde um minuto antes de tentar novamente.",_=>"Não foi possível concluir a operação."};
    try {detail=(await response.Content.ReadFromJsonAsync<ProblemDto>(PortalJson.Options,ct))?.Detail??detail;} catch(System.Text.Json.JsonException) { }
    throw new ValidationException(detail);
   }
   return await response.Content.ReadFromJsonAsync<T>(PortalJson.Options,ct)??throw new ValidationException("Resposta vazia do servidor.");
  }
 }
}
