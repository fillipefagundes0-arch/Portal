using InstrumentPortal.Shared;
namespace InstrumentPortal.Client;

// An in-memory draft only for the round trip to the action catalog.
public sealed class RegistrationDraft {
 Guid? owner,routeId;PortalRecord? record;
 public void Keep(Guid user,Guid? id,PortalRecord value){owner=user;routeId=id;record=PortalJson.Clone(value);}
 public string? ReturnUrl(Guid? user)=>record is not null&&owner==user?(routeId is {} id?$"/cadastro/{id}":"/cadastro/instrumento"):null;
 public PortalRecord? Take(Guid? user,Guid? id){var value=owner==user&&routeId==id?record:null;Clear();return value;}
 public void Clear(){owner=routeId=null;record=null;}
}
