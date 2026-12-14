extern alias ApiHost;
using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Net.Http.Json;
using InstrumentPortal.Application;
using InstrumentPortal.Shared;
using InstrumentPortal.Client;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;
using InstrumentPortal.Infrastructure;
using Microsoft.Data.Sqlite;
using Neo4j.Driver;
var checks=0;
void Check(bool condition,string name){if(!condition)throw new Exception("FAIL "+name);checks++;Console.WriteLine("PASS "+name);}
PortalRecord Example(string suffix)=>new(){Tag="PIT_"+suffix,Name="Pressure",Unit="U-211",Equipment="C-TEST-"+suffix,Connections=[new(){CauseCode="PAHH_"+suffix,CauseDescription="Pressure high",SetPoint="10 bar",EffectCode="STOP-"+suffix,EffectDescription="Stop compressor"},new(){CauseCode="PAHH_"+suffix,CauseDescription="Pressure high",SetPoint="10 bar",EffectCode="ALARM-"+suffix,EffectDescription="Sound alarm"}]};
void Invalid(PortalRecord entry,string name){try{SimplePortalService.Validate(entry);throw new Exception("Validation absent");}catch(ValidationException){Check(true,name);}}
var sample=Example("211001");sample.Tag="pit-211001";SimplePortalService.Validate(sample);Check(sample.Tag=="PIT_211001","tag normalized to uppercase and underscore");
Check(AlarmPresets.NormalizeTag("PI211001")=="PI_211001","joined tag converted to underscore");
Check(AlarmPresets.SuggestedUnit("TI_211002")=="U-211","first three digits infer registered unit code");
var missing=Example("211001");missing.Tag="PI__211001";Invalid(missing,"invalid tag rejected");missing=Example("211001");missing.Connections=[];SimplePortalService.Validate(missing);Check(missing.Alarms.Count==0,"instrument can be saved without enabled alarms");missing=Example("211001");missing.Connections.Add(PortalJson.Clone(missing.Connections[0]));Invalid(missing,"duplicate relationship rejected");missing=Example("211001");missing.Connections[1].CauseDescription="Different";Invalid(missing,"same cause has one description");
foreach(var pair in new[]{("PI_211001","P"),("LI_211002","L"),("TI_211003","T"),("FIT_211004","F"),("PZI_211005","PZ"),("LZIT_211006","LZ"),("TZIT_211007","TZ"),("PDI_211008","PD"),("VI_211009","V"),("AI_211010","A")}){
 var alarms=AlarmPresets.Generate(pair.Item1);var number=pair.Item1.Split('_')[1];Check(alarms.Select(a=>a.Code).SequenceEqual(new[]{"HH","H","L","LL"}.Select(level=>pair.Item2+"A"+level+"_"+number)),"four alarms for "+pair.Item1);
}
Check(Enumerable.Range('A',26).All(c=>AlarmPresets.Generate(((char)c)+"I_211001").Count==4),"all variable letters supported with editable descriptions");
var requiredSetPoint=Example("211001");AlarmPresets.Migrate(requiredSetPoint);requiredSetPoint.Alarms[0].SetPoint=" ";Invalid(requiredSetPoint,"enabled alarm requires set point");
requiredSetPoint.Alarms[0].Enabled=false;SimplePortalService.Validate(requiredSetPoint);Check(requiredSetPoint.Alarms[0].SetPoint=="","disabled alarm allows missing set point");
var longImpediment=Example("211001");longImpediment.Impediment=new string('x',1001);Invalid(longImpediment,"impediment length bounded");
var disabled=Example("211001");disabled.Connections=[];disabled.Alarms=AlarmPresets.Generate("PIT_211001");SimplePortalService.Validate(disabled);Check(disabled.Connections.Count==0,"disabled alarm presets do not create relationships");
// Read-only detail presentation edge cases.
Check(PortalJson.Deserialize<InstrumentDocument>("{\"number\":\"SEM-DATA\"}").UpdatedAt is null,"missing serialized document date remains unknown instead of using today");
Check(InstrumentDetailsPresentation.Date(null)=="Não informado"&&InstrumentDetailsPresentation.Date(DateTimeOffset.MinValue)=="Não informado","details omit missing and year-one dates");
Check(InstrumentDetailsPresentation.Date(new DateTimeOffset(2026,11,8,12,0,0,TimeSpan.Zero)).Contains("2026"),"details show actual document update date");
Check(InstrumentDetailsPresentation.Assessment("")=="Não avaliado"&&InstrumentDetailsPresentation.Assessment(null)=="Não avaliado","details do not interpret blank assessments as no");
Check(InstrumentDetailsPresentation.Assessment("Sim")=="Sim"&&InstrumentDetailsPresentation.Assessment("Não")=="Não","details preserve explicit assessment states");
var detailsFixture=new PortalRecord{DocumentNumber="OLD-DOC",Alarms=[new(){Enabled=true,Actions=[new(){Code="XV_211001",Operation="Abrir",Description="Fechar válvula"}]},new(){Enabled=false,Actions=[new(){Code="C-21101"}]},new(){Enabled=true}]};
var detailsBefore=PortalJson.Serialize(detailsFixture);
Check(InstrumentDetailsPresentation.ActionWarning(new(){ActionType="Alarme",Operation="Abrir",Description="Fechar válvula"}) is not null,"details warn about opposite visible commands in legacy alarm-type actions");
Check(InstrumentDetailsPresentation.Filter(detailsFixture.Alarms,"enabled").Count()==2&&InstrumentDetailsPresentation.Filter(detailsFixture.Alarms,"disabled").Count()==1,"details filter enabled and disabled alarms independently");
Check(InstrumentDetailsPresentation.Filter(detailsFixture.Alarms,"linked").Count()==2,"details linked filter includes disabled configured actions");
Check(InstrumentDetailsPresentation.Filter([],"all").Count()==0,"details support instruments without alarms");
Check(InstrumentDetailsPresentation.Documents(detailsFixture).Single().Number=="OLD-DOC"&&InstrumentDetailsPresentation.Date(InstrumentDetailsPresentation.Documents(detailsFixture)[0].UpdatedAt)=="Não informado","details show legacy document without inventing date");
Check(InstrumentDetailsPresentation.Documents(new()).Count==0,"details support instruments without documents");
Check(InstrumentDetailsPresentation.SetPoint(new(){SetPoint="70%",SetPointValue="70",EngineeringUnit="%"})=="70%","details preserve original set point formatting");
Check(PortalJson.Serialize(detailsFixture)==detailsBefore,"detail filters and formatting do not mutate instrument data");
if(args.Contains("--unit")){Console.WriteLine($"{checks} checks passed");return;}
var local=args.Contains("--sqlite");
var uri="bolt://127.0.0.1:17687";var password=local?"unused":Environment.GetEnvironmentVariable("TEST_NEO4J_PASSWORD")??throw new Exception("Set TEST_NEO4J_PASSWORD");
var root=Path.Combine(Path.GetTempPath(),"portal-simple-tests-"+Guid.NewGuid().ToString("N"));
await using var factory=new PortalFactory(uri,password,root,local);using var anonymous=factory.CreateClient();
Check((await anonymous.GetAsync("api/records")).StatusCode==HttpStatusCode.Unauthorized,"anonymous access denied");
using var client=factory.CreateClient();var session=await Get<SessionDto>(client,"api/auth/session");client.DefaultRequestHeaders.Add("X-CSRF-TOKEN",session.CsrfToken);
await Post<CurrentUser>(client,"api/auth/login",new LoginRequest("admin",PortalFactory.AdminPassword));session=await Get<SessionDto>(client,"api/auth/session");client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");client.DefaultRequestHeaders.Add("X-CSRF-TOKEN",session.CsrfToken);
var units=await Get<List<PortalUnit>>(client,"api/units");
var unit=units.FirstOrDefault(u=>u.Code=="U-211")??await Post<PortalUnit>(client,"api/units",new PortalUnit{Code="211",Name="Unidade de testes"});
Check(unit.Code=="U-211","unit registered with normalized code");
Check((await client.PostAsJsonAsync("api/units",new PortalUnit{Code="U-211",Name="Duplicate"},PortalJson.Options)).StatusCode==HttpStatusCode.Conflict,"duplicate unit rejected");
var second=units.FirstOrDefault(u=>u.Code=="U-212")??await Post<PortalUnit>(client,"api/units",new PortalUnit{Code="U-212",Name="Outra unidade de testes"});
var prefix="211"+Random.Shared.Next(100000000,999999999).ToString();var withoutEquipment=Example(prefix);withoutEquipment.Equipment="";var entry=await Post<PortalRecord>(client,"api/records",withoutEquipment);Check(entry.Equipment=="","instrument saves without equipment");Check(entry.Version==1,"atomic registration persisted");
Check((await Get<PortalRecord>(client,$"api/records/{entry.Id}")).Connections.Count==2,"entry reload preserves relationships");
Check((await Get<PortalSearchResult>(client,"api/records?query="+prefix)).Items.Any(r=>r.Id==entry.Id),"search finds saved instrument");
Check((await client.GetAsync("api/matrix")).StatusCode==HttpStatusCode.BadRequest,"matrix requires at least one filter");
Check((await client.GetAsync("api/matrix?unit=%20&equipment=%20&tag=%20")).StatusCode==HttpStatusCode.BadRequest,"blank matrix filters rejected");
Check((await Get<SimpleMatrix>(client,"api/matrix?unit=U-211")).Causes.Any(c=>c.Instrument==entry.Tag),"unit filter queries unit field");
Check((await Get<SimpleMatrix>(client,"api/matrix?equipment=not-existing-equipment")).Causes.Count==0,"equipment filter does not match unrelated fields");
Check((await Get<SimpleMatrix>(client,"api/matrix?tag="+prefix+"&unit=U-212")).Causes.Count==0,"combined matrix filters narrow the result");
var matrix=await Get<SimpleMatrix>(client,"api/matrix?tag="+prefix);Check(matrix.Causes.Count==1&&matrix.Effects.Count==2&&matrix.Cells.Count==2,"matrix uses actual graph relationships");
var duplicate=Example(prefix);Check((await client.PostAsJsonAsync("api/records",duplicate,PortalJson.Options)).StatusCode==HttpStatusCode.BadRequest,"duplicate tag rejected");
var unknownUnit=Example("211"+Random.Shared.Next(100000000,999999999));unknownUnit.Unit="NOT-REGISTERED";Check((await client.PostAsJsonAsync("api/records",unknownUnit,PortalJson.Options)).StatusCode==HttpStatusCode.BadRequest,"instrument requires a registered unit");
entry.Unit=second.Code;entry=await Post<PortalRecord>(client,"api/records",entry);Check((await Get<PortalRecord>(client,$"api/records/{entry.Id}")).Unit=="U-212","user can override inferred unit and retain selection");
var stale=PortalJson.Clone(entry);entry.Alarms[0].Actions.RemoveAt(1);entry=await Post<PortalRecord>(client,"api/records",entry);matrix=await Get<SimpleMatrix>(client,"api/matrix?tag="+prefix);Check(matrix.Effects.Count==1&&matrix.Cells.Count==1,"editing removes obsolete relation and orphan effect");
Check((await client.PostAsJsonAsync("api/records",stale,PortalJson.Options)).StatusCode==HttpStatusCode.Conflict,"stale save rejected");
var bad=Example("211"+Random.Shared.Next(100000000,999999999).ToString());bad.Connections[1].EffectCode=entry.Connections[0].EffectCode;bad.Connections[1].EffectDescription="Wrong description";Check((await client.PostAsJsonAsync("api/records",bad,PortalJson.Options)).StatusCode==HttpStatusCode.BadRequest,"conflicting shared effect rejected");
Check((await Get<PortalSearchResult>(client,"api/records?query="+bad.Tag)).Total==0,"failed registration rolls back instrument");
entry.Alarms.Add(new(){Code="PAL_"+prefix,Description="Low pressure",SetPoint="1 bar",Enabled=true});
entry=await Post<PortalRecord>(client,"api/records",entry);matrix=await Get<SimpleMatrix>(client,"api/matrix?tag="+prefix);Check(matrix.Causes.Count==2,"enabled alarm without actions persists in matrix");
entry.Alarms[0].Enabled=false;entry=await Post<PortalRecord>(client,"api/records",entry);matrix=await Get<SimpleMatrix>(client,"api/matrix?tag="+prefix);Check(matrix.Causes.Count==1&&matrix.Cells.Count==0,"disabled alarm excluded from matrix");
var reread=await Get<PortalRecord>(client,$"api/records/{entry.Id}");Check(!reread.Alarms[0].Enabled&&reread.Alarms[0].Actions.Count==1,"disabled alarm retains editable action settings");
entry.Alarms[0].Enabled=true;entry=await Post<PortalRecord>(client,"api/records",entry);matrix=await Get<SimpleMatrix>(client,"api/matrix?tag="+prefix);Check(matrix.Cells.Count==1,"reenabling alarm restores its relation");
var projectionFixture=new SimpleMatrix([new("a","PAHH_301001","Pressão alta","PI_301001","U-301",""),new("b","PAL_301002","Pressão baixa","PI_301002")],[new("STOP","Parar compressor"),new("ALARM","Sinalizar")],[new("a","STOP")]);
var projected=MatrixProjection.Filter(projectionFixture,new(CauseQuery:"ALTA",EffectQuery:"compressor"));Check(projected.Causes.Count==1&&projected.Effects.Count==1&&projected.Cells.Count==1,"combined cause/effect projection retains exact relation");
Check(MatrixProjection.Filter(projectionFixture,new(RelatedCauses:true)).Causes.Count==1,"related causes removes unlinked rows");
Check(MatrixProjection.Filter(projectionFixture,new(RelatedEffects:true)).Effects.Count==1,"related effects removes unlinked columns");
projected=MatrixProjection.Filter(projectionFixture,new(RelatedCells:true));Check(projected.Causes.Count==1&&projected.Effects.Count==1&&projected.Cells.Count==1,"related intersections prune both axes");
Check(projectionFixture.Causes.Count==2&&projectionFixture.Effects.Count==2,"matrix projection does not mutate input");
Check((await Get<SimpleMatrix>(client,"api/matrix?tag="+prefix+"&cause=not-existing-cause")).Causes.Count==0,"API cause filter applied");
Check((await Get<SimpleMatrix>(client,"api/matrix?tag="+prefix+"&effect=not-existing-effect&relatedCauses=true")).Causes.Count==0,"API combined effect and related cause filters applied");
Check(matrix.Causes.All(c=>c.Unit=="U-212"),"matrix details include real unit metadata");
entry.Impediment="Acesso restrito ao painel";entry.Alarms[0].SetPoint="12,5 bar";entry.LocationCode="Prédio A, sala 2 — próximo ao painel";entry=await Post<PortalRecord>(client,"api/records",entry);
var setPointSaved=await Get<PortalRecord>(client,$"api/records/{entry.Id}");Check(setPointSaved.Impediment=="Acesso restrito ao painel"&&setPointSaved.Alarms[0].SetPoint=="12,5 bar","impediment and set point persist and reload");
var missingSetPoint=PortalJson.Clone(entry);missingSetPoint.Alarms[0].SetPoint="";Check((await client.PostAsJsonAsync("api/records",missingSetPoint,PortalJson.Options)).StatusCode==HttpStatusCode.BadRequest,"API rejects enabled alarm without set point");
Check((await Get<PortalRecord>(client,$"api/records/{entry.Id}")).Version==entry.Version,"missing set point does not modify saved record");
Check((await Get<PortalRecord>(client,$"api/records/{entry.Id}")).LocationCode=="Prédio A, sala 2 — próximo ao painel","optional physical location round trips as free text");
var longLocation=PortalJson.Clone(entry);longLocation.LocationCode=new string('x',501);Check((await client.PostAsJsonAsync("api/records",longLocation,PortalJson.Options)).StatusCode==HttpStatusCode.BadRequest,"location text limited to 500 characters");
entry.LocationCode="";entry=await Post<PortalRecord>(client,"api/records",entry);Check(entry.LocationCode=="","physical location can be empty");
var catalog=await Get<ActionCatalog>(client,"api/action-catalog");Check(catalog.Types.Contains("Intertravamento")&&catalog.Types.Contains("Impedimento")&&new[]{"Abrir","Fechar","Partir","Parar"}.All(catalog.Actions.Contains),"action catalog includes requested defaults");
var customType="Tipo "+prefix;var customAction="Acao "+prefix;
await Post<ActionOption>(client,"api/action-catalog",new ActionOption("type",customType));await Post<ActionOption>(client,"api/action-catalog",new ActionOption("action",customAction));
catalog=await Get<ActionCatalog>(client,"api/action-catalog");Check(catalog.Types.Contains(customType)&&catalog.Actions.Contains(customAction),"custom action types and operations persist");
Check((await client.PostAsJsonAsync("api/action-catalog",new ActionOption("action","abrir"),PortalJson.Options)).StatusCode==HttpStatusCode.Conflict,"default catalog duplicate rejected regardless of case");
Check((await client.PostAsJsonAsync("api/action-catalog",new ActionOption("type",customType.ToLowerInvariant()),PortalJson.Options)).StatusCode==HttpStatusCode.Conflict,"custom catalog duplicate rejected regardless of case");
Check((await client.PostAsJsonAsync("api/action-catalog",new ActionOption("invalid","Teste"),PortalJson.Options)).StatusCode==HttpStatusCode.BadRequest,"unknown catalog category rejected");
entry.Alarms[0].Actions=[new(){Code="XV_"+prefix,ActionType="Intertravamento",Operation="Abrir",Description="Abrir valvula"},new(){Code="XV_"+prefix,ActionType="Intertravamento",Operation="Fechar",Description="Fechar valvula"},new(){Code="XV_"+prefix,ActionType=customType,Operation=customAction,Description="Acao adicional"}];
entry=await Post<PortalRecord>(client,"api/records",entry);var typedReread=await Get<PortalRecord>(client,$"api/records/{entry.Id}");Check(typedReread.Alarms[0].Actions.Count==3&&typedReread.Alarms[0].Actions[2].Operation==customAction,"structured actions reload with catalog values");
matrix=await Get<SimpleMatrix>(client,"api/matrix?tag="+prefix);Check(matrix.Effects.Count==3&&matrix.Cells.Count==3&&matrix.Effects.Select(e=>e.Code).Distinct().Count()==3,"same equipment with distinct operations remains separate in matrix");
Check(matrix.Effects.All(e=>e.Equipment=="XV_"+prefix)&&matrix.Effects.Any(e=>e.ActionType==customType&&e.Operation==customAction),"matrix exposes affected equipment type and operation");
Check((await Get<SimpleMatrix>(client,"api/matrix?tag="+prefix+"&effect=Fechar")).Effects.Count==1,"matrix filter searches readable operation metadata");
var invalidOption=PortalJson.Clone(entry);invalidOption.Alarms[0].Actions[0].Operation="Unregistered "+prefix;Check((await client.PostAsJsonAsync("api/records",invalidOption,PortalJson.Options)).StatusCode==HttpStatusCode.BadRequest,"unregistered operation rejected");
invalidOption=PortalJson.Clone(entry);invalidOption.Alarms[0].Actions[0].ActionType="";Check((await client.PostAsJsonAsync("api/records",invalidOption,PortalJson.Options)).StatusCode==HttpStatusCode.BadRequest,"operation requires matching type");
invalidOption=PortalJson.Clone(entry);invalidOption.Alarms[0].Actions.Add(PortalJson.Clone(invalidOption.Alarms[0].Actions[0]));Check((await client.PostAsJsonAsync("api/records",invalidOption,PortalJson.Options)).StatusCode==HttpStatusCode.BadRequest,"duplicate equipment type operation rejected");
Check((await Get<PortalRecord>(client,$"api/records/{entry.Id}")).Version==entry.Version,"invalid action edits leave saved record unchanged");
var registeredEquipment=await Post<PortalEquipment>(client,"api/equipment",new PortalEquipment{Code="c-"+prefix,Name="Compressor de teste",Unit="U-212"});Check(registeredEquipment.Code=="C-"+prefix&&registeredEquipment.Version==1,"equipment registered with normalized code");
Check((await Get<List<PortalEquipment>>(client,"api/equipment")).Any(e=>e.Code==registeredEquipment.Code),"equipment catalog persists in Neo4j");
Check((await client.PostAsJsonAsync("api/equipment",new PortalEquipment{Code=registeredEquipment.Code,Name="Duplicado",Unit="U-212"},PortalJson.Options)).StatusCode==HttpStatusCode.Conflict,"duplicate equipment rejected");
Check((await client.PostAsJsonAsync("api/equipment",new PortalEquipment{Code="BAD_"+prefix,Name="Sem unidade",Unit="U-999"},PortalJson.Options)).StatusCode==HttpStatusCode.BadRequest,"equipment requires registered unit");
var staleEquipment=PortalJson.Clone(registeredEquipment);registeredEquipment.Name="Compressor revisado";registeredEquipment=await Post<PortalEquipment>(client,"api/equipment",registeredEquipment);Check(registeredEquipment.Version==2,"equipment description editable");
Check((await client.PostAsJsonAsync("api/equipment",staleEquipment,PortalJson.Options)).StatusCode==HttpStatusCode.Conflict,"stale equipment edit rejected");
entry.Equipment=registeredEquipment.Code;entry=await Post<PortalRecord>(client,"api/records",entry);Check((await Get<PortalRecord>(client,$"api/records/{entry.Id}")).Equipment==registeredEquipment.Code,"instrument can select registered equipment");
var movedEquipment=PortalJson.Clone(registeredEquipment);movedEquipment.Unit="U-211";Check((await client.PostAsJsonAsync("api/equipment",movedEquipment,PortalJson.Options)).StatusCode==HttpStatusCode.BadRequest,"equipment with linked instrument cannot move to incompatible unit");
var incompatibleInstrument=PortalJson.Clone(entry);incompatibleInstrument.Unit="U-211";Check((await client.PostAsJsonAsync("api/records",incompatibleInstrument,PortalJson.Options)).StatusCode==HttpStatusCode.BadRequest,"registered equipment must match instrument unit");
entry.Alarms[0].Actions.Add(new(){Code=registeredEquipment.Code,ActionType="Intertravamento",Operation="Parar",Description="Parar equipamento cadastrado"});entry=await Post<PortalRecord>(client,"api/records",entry);Check((await Get<SimpleMatrix>(client,"api/matrix?tag="+prefix)).Effects.Any(e=>e.Equipment==registeredEquipment.Code&&e.Operation=="Parar"),"registered equipment can be affected by an alarm action");
entry.Equipment="";entry=await Post<PortalRecord>(client,"api/records",entry);Check(entry.Equipment=="","instrument equipment remains optional");
var documentType="Desenho "+prefix;await Post<ActionOption>(client,"api/action-catalog",new ActionOption("document-type",documentType));
var planningCatalog=await Get<ActionCatalog>(client,"api/action-catalog");Check(planningCatalog.DocumentTypes.Contains(documentType),"document type persists in catalog");
Check(!planningCatalog.Types.Contains(documentType)&&!planningCatalog.Actions.Contains(documentType),"document types remain separate from action catalogs");
Check((await client.PostAsJsonAsync("api/action-catalog",new ActionOption("document-type",documentType.ToLowerInvariant()),PortalJson.Options)).StatusCode==HttpStatusCode.Conflict,"duplicate document type rejected ignoring case");
entry.DocumentNumber=" DE-211-001 ";entry.DocumentType=documentType;entry.LocationCode="Prédio A — sala 2";entry=await Post<PortalRecord>(client,"api/records",entry);
var planningRecord=await Get<PortalRecord>(client,$"api/records/{entry.Id}");Check(planningRecord.DocumentNumber=="DE-211-001"&&planningRecord.DocumentType==documentType&&planningRecord.LocationCode=="Prédio A — sala 2","planning support round trips document number type and location");
var invalidDocument=PortalJson.Clone(entry);invalidDocument.DocumentType="Unknown "+prefix;Check((await client.PostAsJsonAsync("api/records",invalidDocument,PortalJson.Options)).StatusCode==HttpStatusCode.BadRequest,"unregistered document type rejected");
invalidDocument=PortalJson.Clone(entry);invalidDocument.DocumentNumber=new string('x',201);Check((await client.PostAsJsonAsync("api/records",invalidDocument,PortalJson.Options)).StatusCode==HttpStatusCode.BadRequest,"document number length bounded");
Check((await Get<PortalRecord>(client,$"api/records/{entry.Id}")).Version==entry.Version,"invalid planning support edit leaves saved record unchanged");
entry.DocumentNumber=entry.DocumentType="";entry=await Post<PortalRecord>(client,"api/records",entry);Check(entry.DocumentNumber==""&&entry.DocumentType==""&&entry.LocationCode=="Prédio A — sala 2","planning document optional and independent of physical location");
var alarmTypeEntry=PortalJson.Clone(entry);alarmTypeEntry.Alarms[0].Actions=[new(){Code="XZV_"+prefix,ActionType=" alarme ",Operation="Abrir",Description="Valor anterior"}];
alarmTypeEntry=await Post<PortalRecord>(client,"api/records",alarmTypeEntry);var savedAlarmType=await Get<PortalRecord>(client,$"api/records/{entry.Id}");Check(savedAlarmType.Alarms[0].Actions[0].ActionType=="Alarme"&&savedAlarmType.Alarms[0].Actions[0].Operation==""&&savedAlarmType.Alarms[0].Actions[0].Description=="","Alarme type saves without hidden operation or description and clears stale values");
var alarmTypeMatrix=await Get<SimpleMatrix>(client,"api/matrix?tag="+prefix);Check(alarmTypeMatrix.Effects.Count==1&&alarmTypeMatrix.Effects[0].ActionType=="Alarme"&&alarmTypeMatrix.Effects[0].Operation=="","Alarme relationship remains present in matrix without operation");
var restoredInterlock=PortalJson.Clone(savedAlarmType);restoredInterlock.Alarms[0].Actions[0].ActionType="Intertravamento";Check((await client.PostAsJsonAsync("api/records",restoredInterlock,PortalJson.Options)).StatusCode==HttpStatusCode.BadRequest,"other action types still require description and operation");
Check((await client.GetAsync("api/locations")).StatusCode==HttpStatusCode.NotFound,"separate location catalog removed");
Check((await client.GetAsync("api/nodes")).StatusCode==HttpStatusCode.NotFound,"old technical endpoints removed");
Check((await client.GetStringAsync("cadastro/"+entry.Id)).Contains("blazor.webassembly.js"),"registration deep link serves WASM");
// Modern registration: isolated data, documents, retained files, planning and graph stability.
var legacy=Example("211987654321");legacy.DocumentNumber="LEGACY-1";legacy.DocumentType=documentType;legacy.LocationCode="Painel antigo";RegistrationCompatibility.Load(legacy);
Check(legacy.Documents.Count==1&&legacy.Documents[0].Number=="LEGACY-1"&&legacy.LocationCode=="Painel antigo","legacy document and location preserved in modern form");
Check(legacy.Alarms[0].SetPointValue=="10"&&legacy.Alarms[0].EngineeringUnit=="bar"&&legacy.Alarms[0].SetPoint=="10 bar","legacy set point split without conversion");
var textPoint=new PortalRecord{Alarms=[new(){SetPoint="Contato fechado"}]};RegistrationCompatibility.Load(textPoint);Check(textPoint.Alarms[0].SetPoint=="Contato fechado"&&textPoint.Alarms[0].SetPointValue=="","non numeric legacy set point retained");
Check(RegistrationCompatibility.CommandWarning(new(){Operation="Abrir",Description="Fechar válvula"}) is not null,"contradictory command description warns without changing command");
Check(new PlanningSupport().Scaffold=="Não avaliado","planning defaults to unevaluated");
async Task<PortalAttachment> UploadFixture(string name,byte[] bytes,bool photo=false){using var form=new MultipartFormDataContent();form.Add(new ByteArrayContent(bytes),"file",name);form.Add(new StringContent(photo?"true":"false"),"photo");using var response=await client.PostAsync("api/registration-files",form);if(!response.IsSuccessStatusCode)throw new Exception(await response.Content.ReadAsStringAsync());return (await response.Content.ReadFromJsonAsync<PortalAttachment>(PortalJson.Options))!;}
var incompleteDocument=Example("211"+Random.Shared.Next(100000000,999999999));incompleteDocument.DocumentNumber="ANTERIOR-SEM-TIPO";incompleteDocument=await Post<PortalRecord>(client,"api/records",incompleteDocument);RegistrationCompatibility.Load(incompleteDocument);incompleteDocument=await Post<PortalRecord>(client,"api/records",incompleteDocument);Check(incompleteDocument.Documents.Single().Number=="ANTERIOR-SEM-TIPO"&&incompleteDocument.Documents.Single().Type=="","modern form preserves previously optional incomplete document");
var attachment=await UploadFixture("manual.txt",System.Text.Encoding.UTF8.GetBytes("Documento de teste"));
var png=Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAIAAAACCAIAAAD91JpzAAAAEElEQVR4nGNwaDgARAwQCgAoDgYBQzpj2gAAAABJRU5ErkJggg==");
var photograph=await UploadFixture("painel.png",png,true);
Check((await client.GetByteArrayAsync("api/registration-files/"+attachment.Key)).SequenceEqual(System.Text.Encoding.UTF8.GetBytes("Documento de teste")),"uploaded document bytes download unchanged");
Check((await client.GetByteArrayAsync("api/registration-files/"+photograph.Key)).SequenceEqual(png),"photograph persists and downloads");
var fixtures=new List<PortalRecord>();
foreach(var scale in new[]{(1,1),(5,20),(15,60)}){
 var digits="211"+Random.Shared.Next(100000000,999999999);var fixture=new PortalRecord{Tag="PI_"+digits,Name=$"UI TEST {scale.Item1} alarmes / {scale.Item2} ações",Unit="U-211",Equipment="PARENT_"+digits,LocationCode="Painel de teste",Documents=[new(){Number="DOC-"+digits,Type=documentType,Revision="A",File=attachment},new(){Number="SECOND-"+digits,Type=documentType,Description="Documento adicional"}],Planning=new(){AccessNotes="Acesso por escada",Scaffold="Sim",Shutdown="Não",OperationalRelease="Não avaliado",Specialty="Instrumentação",EstimatedTime="2 horas",MaintenanceNotes="Verificar bornes",Photos=[photograph]}};
 for(var a=0;a<scale.Item1;a++){var alarm=new PortalAlarm{Code="PAHH_"+(long.Parse(digits)+a),Description="Pressão alta "+a,Enabled=true,SetPointValue="12,5",EngineeringUnit="bar"};for(var e=0;e<scale.Item2/scale.Item1;e++)alarm.Actions.Add(new(){Code="AFFECTED_"+digits+"_"+e,ActionType="Intertravamento",Operation="Parar",Description="Parar equipamento "+e});fixture.Alarms.Add(alarm);}
 fixture=await Post<PortalRecord>(client,"api/records",fixture);var again=await Get<PortalRecord>(client,$"api/records/{fixture.Id}");var grid=await Get<SimpleMatrix>(client,"api/matrix?tag="+fixture.Tag);
 Check(again.Alarms.Count==scale.Item1&&again.Connections.Count==scale.Item2&&grid.Cells.Count==scale.Item2,$"fixture {scale.Item1}/{scale.Item2} persists and matrix has exact graph links");
 Check(again.Documents.Count==2&&again.Documents[0].File?.Key==attachment.Key&&again.Planning.Photos.Count==1&&again.Planning.Scaffold=="Sim"&&again.Planning.Shutdown=="Não"&&again.Planning.OperationalRelease=="Não avaliado","documents photos and all three assessment states reload");
 Check(grid.Effects.All(e=>e.Equipment!=fixture.Equipment),"parent equipment stays distinct from affected equipment");
 await using var graphDriver=GraphDatabase.Driver(uri,AuthTokens.Basic("neo4j",password));
 await using var graphSession=graphDriver.AsyncSession();
 async Task<string[]> GraphIds()=>local?(await Get<PortalRecord>(client,$"api/records/{again.Id}")).Alarms.Where(a=>a.Enabled).SelectMany(a=>a.Actions.Select(e=>a.GraphId+"|"+e.Identity)).Order().ToArray():await graphSession.ExecuteReadAsync(async tx=>(await(await tx.RunAsync("MATCH (i:PortalInstrument {id:$id})-[h:HAS_CAUSE]->(c:PortalCause)-[r:CAUSES]->(e:PortalEffect) RETURN elementId(c) AS c,elementId(h) AS h,elementId(r) AS r,elementId(e) AS e ORDER BY c,e",new{id=again.Id.ToString()})).ToListAsync()).Select(r=>string.Join("|",new[]{"c","h","r","e"}.Select(k=>r[k].As<string>()))).ToArray());
 var graphBefore=await GraphIds();
 var stableIds=again.Alarms.Select(a=>a.Id).ToArray();again=await Post<PortalRecord>(client,"api/records",again);Check(again.Alarms.Select(a=>a.Id).SequenceEqual(stableIds)&&again.Connections.Count==scale.Item2,"repeat save preserves stable alarm IDs and no duplicate links");Check((await GraphIds()).SequenceEqual(graphBefore),"unchanged saves preserve Neo4j node and relationship element IDs");if(scale.Item1==1){again.Alarms[0].Code="TAHH_"+digits;again=await Post<PortalRecord>(client,"api/records",again);Check((await GraphIds()).SequenceEqual(graphBefore),"renaming alarm preserves existing graph node and links");}fixtures.Add(again);
}
var modern=fixtures[0];modern.Alarms[0].SetPointValue="13.7";modern=await Post<PortalRecord>(client,"api/records",modern);Check(modern.Alarms[0].SetPoint=="13.7 bar","numeric set point edits recombine with engineering unit without conversion");
var invalidModern=PortalJson.Clone(modern);invalidModern.Planning.Shutdown="";Check((await client.PostAsJsonAsync("api/records",invalidModern,PortalJson.Options)).StatusCode==HttpStatusCode.BadRequest,"blank planning assessment is not interpreted as no");
invalidModern=PortalJson.Clone(modern);invalidModern.Documents[0].File!.Key=Guid.NewGuid().ToString("N");Check(!(await client.PostAsJsonAsync("api/records",invalidModern,PortalJson.Options)).IsSuccessStatusCode,"unknown attachment references rejected");
modern.Documents.RemoveAt(0);modern.Planning.Photos.Clear();modern=await Post<PortalRecord>(client,"api/records",modern);Check(modern.Documents.Count==1&&modern.Planning.Photos.Count==0&&(await client.GetAsync("api/registration-files/"+attachment.Key)).IsSuccessStatusCode&&(await client.GetAsync("api/registration-files/"+photograph.Key)).IsSuccessStatusCode,"removing references retains original document and photo bytes");
var detailDigits="211"+Random.Shared.Next(100000000,999999999);
var emptyDetails=await Post<PortalRecord>(client,"api/records",new PortalRecord{Tag="TI_"+detailDigits,Name="Ficha sem alarmes ou documentos",Unit="U-211"});
Check(PortalJson.Deserialize<InstrumentDocument>("{\"updatedAt\":null}").UpdatedAt is null,"explicit null document date deserializes without inventing a date");
var mixedDetails=new PortalRecord{Tag="LI_"+detailDigits,Name="Ficha de consulta — habilitados e desabilitados",Unit="U-211",Documents=[new(){Number="HIST-"+detailDigits,Type=documentType,UpdatedAt=DateTimeOffset.MinValue},new(){Number="ATTACH-"+detailDigits,Type=documentType,File=attachment,UpdatedAt=DateTimeOffset.UtcNow}],LocationCode="Área de teste",Planning=new(){Scaffold="Sim",Shutdown="Não",OperationalRelease="Não avaliado",Photos=[photograph],Specialty="Instrumentação",EstimatedTime="2 horas"},Alarms=[new(){Code="LAHH_"+detailDigits,Description="Nível muito alto",SetPoint="80 %",Enabled=true,Actions=[new(){Code="XV_"+detailDigits,ActionType="Intertravamento",Operation="Abrir",Description="Fechar válvula — revisão necessária"}]},new(){Code="LALL_"+detailDigits,Description="Nível muito baixo",SetPoint="10 %",Enabled=false,Actions=[new(){Code="C_"+detailDigits,ActionType="Intertravamento",Operation="Parar",Description="Parar equipamento"}]},new(){Code="LAH_"+detailDigits,Description="Nível alto",SetPoint="70 %",Enabled=true}]};
mixedDetails.Documents.Add(new(){Number="NULL-DATE-"+detailDigits,Type=documentType,UpdatedAt=null});
mixedDetails=await Post<PortalRecord>(client,"api/records",mixedDetails);
Check((await Get<PortalRecord>(client,$"api/records/{mixedDetails.Id}")).Documents.Last().UpdatedAt is null,"null document date round trips through API and Neo4j");
Check((await Get<PortalRecord>(client,$"api/records/{emptyDetails.Id}")).Alarms.Count==0,"empty detail fixture persists without alarms or documents");
Check(mixedDetails.Connections.Count==1&&mixedDetails.Alarms[1].Actions.Count==1,"detail fixture preserves disabled configured actions but only enabled graph edges");
var artifacts=Path.GetFullPath("artifacts/registration-tests");Directory.CreateDirectory(artifacts);await File.WriteAllTextAsync(Path.Combine(artifacts,"fixtures.json"),PortalJson.Serialize(fixtures));await File.WriteAllTextAsync(Path.Combine(artifacts,"storage-root.txt"),root);await File.WriteAllTextAsync(Path.Combine(artifacts,"detail-fixtures.json"),PortalJson.Serialize(new[]{emptyDetails,mixedDetails}));
// User creation and authorization, real isolated Neo4j only.
Check((await anonymous.GetAsync("api/users")).StatusCode==HttpStatusCode.Unauthorized,"anonymous user listing denied");
var initialUsers=await Get<List<CurrentUser>>(client,"api/users");Check(initialUsers.Any(u=>u.Role==PortalRole.Administrator),"administrator can list public user records");
var userSuffix=Guid.NewGuid().ToString("N")[..12];const string userInitialPassword="Initial-Test-Password-96217";const string userChangedPassword="Changed-Test-Password-96218";
var createdUsers=new List<CurrentUser>();
foreach(var portalRole in Enum.GetValues<PortalRole>()){var created=await Post<CurrentUser>(client,"api/users",new UserCreate(" TEST."+userSuffix+"."+portalRole.ToString().ToLowerInvariant()+" "," Usuário de teste "+portalRole+" ",portalRole,userInitialPassword));Check(created.Login==created.Login.Trim().ToLowerInvariant()&&created.Active&&created.MustChangePassword&&created.Role==portalRole,"new "+portalRole+" account persists normalized with required password change");createdUsers.Add(created);}
Check((await client.PostAsJsonAsync("api/users",new UserCreate(createdUsers[0].Login.ToUpperInvariant(),"Duplicado",PortalRole.Viewer,userInitialPassword),PortalJson.Options)).StatusCode==HttpStatusCode.BadRequest,"duplicate user login rejected regardless of case");
foreach(var invalidUser in new[]{new UserCreate("bad login","Nome",PortalRole.Viewer,userInitialPassword),new UserCreate("valid."+userSuffix,"Nome",(PortalRole)999,userInitialPassword),new UserCreate("valid."+userSuffix,new string('x',301),PortalRole.Viewer,userInitialPassword),new UserCreate("valid."+userSuffix,"Nome",PortalRole.Viewer,"short123"),new UserCreate(null!,null!,PortalRole.Viewer,userInitialPassword)})Check((await client.PostAsJsonAsync("api/users",invalidUser,PortalJson.Options)).StatusCode==HttpStatusCode.BadRequest,"invalid user fields or weak password rejected");
Check((await client.PostAsJsonAsync("api/users",new{Login="missing-role."+userSuffix,Name="Sem perfil",Password=userInitialPassword},PortalJson.Options)).StatusCode==HttpStatusCode.BadRequest,"omitted role cannot default to administrator");
var rawUsers=await client.GetStringAsync("api/users");Check(!rawUsers.Contains("passwordHash",StringComparison.OrdinalIgnoreCase)&&!rawUsers.Contains("\"password\":",StringComparison.OrdinalIgnoreCase)&&!rawUsers.Contains(userInitialPassword),"user list never returns password material");
client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");Check((await client.PostAsJsonAsync("api/users",new UserCreate("csrf."+userSuffix,"Sem CSRF",PortalRole.Viewer,userInitialPassword),PortalJson.Options)).StatusCode==HttpStatusCode.BadRequest,"user creation requires antiforgery token");client.DefaultRequestHeaders.Add("X-CSRF-TOKEN",session.CsrfToken);
async Task<HttpClient> LoginTestUser(string loginName,string passwordValue){var accountClient=factory.CreateClient();var accountSession=await Get<SessionDto>(accountClient,"api/auth/session");accountClient.DefaultRequestHeaders.Add("X-CSRF-TOKEN",accountSession.CsrfToken);await Post<CurrentUser>(accountClient,"api/auth/login",new LoginRequest(loginName,passwordValue));accountSession=await Get<SessionDto>(accountClient,"api/auth/session");accountClient.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");accountClient.DefaultRequestHeaders.Add("X-CSRF-TOKEN",accountSession.CsrfToken);return accountClient;}
foreach(var portalRole in new[]{PortalRole.Viewer,PortalRole.Engineer}){
 var account=createdUsers.Single(u=>u.Role==portalRole);using var initialAccount=await LoginTestUser(account.Login,userInitialPassword);
 Check((await initialAccount.GetAsync("api/records")).StatusCode==HttpStatusCode.Forbidden,"initial password change blocks portal data access for "+portalRole);
 await Post<bool>(initialAccount,"api/auth/password",new PasswordChangeRequest(userInitialPassword,userChangedPassword));Check((await initialAccount.GetAsync("api/records")).StatusCode==HttpStatusCode.Unauthorized,"password change revokes account session");
 using var accountClient=await LoginTestUser(account.Login,userChangedPassword);Check((await accountClient.GetAsync("api/records")).IsSuccessStatusCode,"new "+portalRole+" account can sign in after changing password");
 Check((await accountClient.GetAsync("api/users")).StatusCode==HttpStatusCode.Forbidden,"non-administrator cannot list accounts: "+portalRole);
 Check((await accountClient.PostAsJsonAsync("api/users",new UserCreate("escalate."+userSuffix,"Não permitido",PortalRole.Administrator,userInitialPassword),PortalJson.Options)).StatusCode==HttpStatusCode.Forbidden,"non-administrator cannot grant administrative access: "+portalRole);
}
await using(var userDriver=GraphDatabase.Driver(uri,AuthTokens.Basic("neo4j",password))){await using var userSession=userDriver.AsyncSession();var rawUser=local?await factory.Services.GetRequiredService<ISecurityRepository>().Read(async tx=>PortalJson.Serialize(await tx.User(createdUsers.Single(u=>u.Role==PortalRole.Administrator).Id))):await userSession.ExecuteReadAsync(async tx=>(await(await tx.RunAsync("MATCH (u:User {id:$id}) RETURN u.payload AS payload",new{id=createdUsers.Single(u=>u.Role==PortalRole.Administrator).Id.ToString()})).SingleAsync())["payload"].As<string>());using var userJson=System.Text.Json.JsonDocument.Parse(rawUser);Check(!rawUser.Contains(userInitialPassword)&&SecurityService.VerifyPassword(userInitialPassword,userJson.RootElement.GetProperty("passwordHash").GetString()!),"new user password is stored as verifiable salted hash only");}

var managed=createdUsers.Single(u=>u.Role==PortalRole.Viewer);
using(var viewerSession=await LoginTestUser(managed.Login,userChangedPassword)){
 Check((await viewerSession.PostAsJsonAsync("api/users/update",new UserUpdate(managed.Id,managed.Login,"Escalada",PortalRole.Administrator,true),PortalJson.Options)).StatusCode==HttpStatusCode.Forbidden,"viewer cannot edit permissions");
 Check((await viewerSession.PostAsJsonAsync($"api/users/{managed.Id}/delete",new{},PortalJson.Options)).StatusCode==HttpStatusCode.Forbidden,"viewer cannot delete users");
 await Post<CurrentUser>(client,"api/users/update",new UserUpdate(managed.Id,managed.Login,"Nome atualizado",PortalRole.Engineer,true));
 Check((await viewerSession.GetAsync("api/records")).StatusCode==HttpStatusCode.Unauthorized,"editing permissions revokes existing sessions");
}
Check((await Get<List<CurrentUser>>(client,"api/users")).Any(u=>u.Id==managed.Id&&u.Name=="Nome atualizado"&&u.Role==PortalRole.Engineer),"administrator updates user name and role");
var self=(await Get<List<CurrentUser>>(client,"api/users")).Single(u=>u.Login=="admin");
Check((await client.PostAsJsonAsync($"api/users/{self.Id}/delete",new{},PortalJson.Options)).StatusCode==HttpStatusCode.BadRequest,"administrator cannot delete own account");
Check((await client.PostAsJsonAsync("api/users/update",new UserUpdate(self.Id,self.Login,self.Name,PortalRole.Viewer,true),PortalJson.Options)).StatusCode==HttpStatusCode.BadRequest,"administrator cannot demote own account");
using(var managedSession=await LoginTestUser(managed.Login,userChangedPassword)){
 await Post<bool>(client,$"api/users/{managed.Id}/delete",new{});
 Check((await managedSession.GetAsync("api/records")).StatusCode==HttpStatusCode.Unauthorized,"deleting user revokes active session");
}
Check(!(await Get<List<CurrentUser>>(client,"api/users")).Any(u=>u.Id==managed.Id),"deleted user removed from list");
await File.WriteAllTextAsync(Path.Combine(artifacts,"user-fixtures.json"),PortalJson.Serialize(createdUsers));
await Post<bool>(client,"api/auth/logout",new{});Check((await client.GetAsync("api/matrix")).StatusCode==HttpStatusCode.Unauthorized,"logout revokes access");
if(local) {
 var setupRoot=Path.Combine(root,"first-run");
 using(var setupFactory=new PortalFactory(uri,password,setupRoot,true,true)) {
  using var first=setupFactory.CreateClient();
  var firstSession=await Get<SessionDto>(first,"api/auth/session");
  Check(firstSession.SetupRequired,"empty portable database offers browser setup without console input");
  var firstRequest=new FirstRunRequest(PortalFactory.SetupToken,PortalFactory.AdminPassword,PortalFactory.AdminPassword);
  Check((await first.PostAsJsonAsync("api/auth/setup",firstRequest)).StatusCode==HttpStatusCode.BadRequest,"first-run setup requires antiforgery token");
  first.DefaultRequestHeaders.Add("X-CSRF-TOKEN",firstSession.CsrfToken);
  Check((await first.PostAsJsonAsync("api/auth/setup",firstRequest with{Token="wrong"})).StatusCode==HttpStatusCode.Forbidden,"first-run setup rejects invalid launch token");
  first.DefaultRequestHeaders.Add("X-Test-Remote","192.0.2.10");
  Check((await first.PostAsJsonAsync("api/auth/setup",firstRequest)).StatusCode==HttpStatusCode.Forbidden,"first-run setup rejects non-loopback clients");
  first.DefaultRequestHeaders.Remove("X-Test-Remote");
  Check((await first.PostAsJsonAsync("api/auth/setup",firstRequest with{Confirmation="different"})).StatusCode==HttpStatusCode.BadRequest,"first-run setup requires matching passwords");
  Check((await first.PostAsJsonAsync("api/auth/setup",firstRequest with{Password="short",Confirmation="short"})).StatusCode==HttpStatusCode.BadRequest,"first-run setup enforces password policy");
  var attempts=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>first.PostAsJsonAsync("api/auth/setup",firstRequest)));
  Check(attempts.Count(r=>r.IsSuccessStatusCode)==1 && attempts.All(r=>r.IsSuccessStatusCode||r.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Conflict),"concurrent setup creates exactly one administrator");
  foreach(var attempt in attempts)attempt.Dispose();
  Check(!(await Get<SessionDto>(first,"api/auth/session")).SetupRequired,"first-run setup closes after creating administrator");
  Check((await first.PostAsJsonAsync("api/auth/setup",firstRequest)).StatusCode==HttpStatusCode.Forbidden,"completed setup cannot be reused");
  await Post<CurrentUser>(first,"api/auth/login",new LoginRequest("admin",PortalFactory.AdminPassword));
  firstSession=await Get<SessionDto>(first,"api/auth/session");first.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");first.DefaultRequestHeaders.Add("X-CSRF-TOKEN",firstSession.CsrfToken);
  Check((await Get<List<CurrentUser>>(first,"api/users")).Count==1,"initial browser account logs in as the only administrator");
 }
 using(var restartFactory=new PortalFactory(uri,password,setupRoot,true,true)) {
  using var restarted=restartFactory.CreateClient();
  Check(!(await Get<SessionDto>(restarted,"api/auth/session")).SetupRequired,"existing database does not reopen browser setup after restart");
 }
 var database=factory.Services.GetRequiredService<SqlitePortalDatabase>();
 try{await database.Write<int>(async tx=>{await tx.Put("unit","U-999",new PortalUnit{Code="U-999",Name="Rollback"},"U-999");throw new InvalidOperationException("rollback esperado");});}catch(InvalidOperationException error)when(error.Message=="rollback esperado"){}
 Check(await database.Read(tx=>tx.Get<PortalUnit>("unit","U-999")) is null,"SQLite transaction rolls back incomplete writes");
 var readOnlyRejected=false;
 try{await database.Read(async tx=>{await tx.Put("unit","U-998",new PortalUnit{Code="U-998"},"U-998");return true;});}catch(SqliteException){readOnlyRejected=true;}
 Check(readOnlyRejected,"SQLite read transactions cannot write");
 var localStore=new SqliteSimplePortalStore(database);
 var outcomes=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(async()=>{try{await localStore.SaveUnit(new(){Code="U-997",Name="Concorrência"},default);return true;}catch(InstrumentPortal.Domain.ConflictException){return false;}})));
 Check(outcomes.Count(success=>success)==1,"concurrent SQLite creates serialize and reject stale version");
 var reopened=new SqlitePortalDatabase(database.FilePath);await reopened.Initialize();
 Check((await new SqliteSimplePortalStore(reopened).Units(default)).Single(u=>u.Code=="U-997").Version==1,"SQLite persists across reopened database instances");
 using var hostile=factory.WithWebHostBuilder(b=>{b.UseSetting("Portal:LocalHttp","true");b.UseSetting("urls","http://127.0.0.1:5080");b.UseSetting("Kestrel:Endpoints:Untrusted:Url","http://0.0.0.0:5080");});
 var unsafeRejected=false;try{using var ignored=hostile.CreateClient();}catch(InvalidOperationException error)when(error.Message.Contains("Kestrel")){unsafeRejected=true;}
 Check(unsafeRejected,"Kestrel endpoint override cannot expose loopback HTTP on LAN");
}
Console.WriteLine($"{checks} checks passed; isolated {(local?"SQLite":"Neo4j")}, no production data.");
static async Task<T> Get<T>(HttpClient client,string path)=>await client.GetFromJsonAsync<T>(path,PortalJson.Options)??throw new Exception("Empty response");
static async Task<T> Post<T>(HttpClient client,string path,object body){using var response=await client.PostAsJsonAsync(path,body,PortalJson.Options);if(!response.IsSuccessStatusCode)throw new Exception(await response.Content.ReadAsStringAsync());return await response.Content.ReadFromJsonAsync<T>(PortalJson.Options)??throw new Exception("Empty response");}
sealed class PortalFactory(string uri,string password,string root,bool local=false,bool browserSetup=false):WebApplicationFactory<ApiHost::Program>{
 public const string AdminPassword="Integration-Admin-Password-96217";
 public const string SetupToken="0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
 protected override void ConfigureWebHost(IWebHostBuilder builder){builder.UseEnvironment("Development");builder.UseSetting("Storage:Provider",local?"SQLite":"Neo4j");builder.UseSetting("Neo4j:Uri",uri);builder.UseSetting("Neo4j:Password",password);builder.UseSetting("DataPath",root);builder.UseSetting("Bootstrap:Password",browserSetup?"":AdminPassword);builder.UseSetting("Bootstrap:Login","admin");if(browserSetup){builder.UseSetting("Portal:LocalHttp","true");builder.UseSetting("Portal:SetupToken",SetupToken);builder.UseSetting("urls","http://127.0.0.1:5080");builder.ConfigureServices(s=>s.AddSingleton<IStartupFilter,SetupRemoteAddress>());}builder.ConfigureLogging(o=>o.SetMinimumLevel(LogLevel.Error));}
}
sealed class SetupRemoteAddress:IStartupFilter {
 public Action<Microsoft.AspNetCore.Builder.IApplicationBuilder> Configure(Action<Microsoft.AspNetCore.Builder.IApplicationBuilder> next)=>app=>{
  app.Use(nextMiddleware=>context=>{context.Connection.RemoteIpAddress=IPAddress.Parse(context.Request.Headers["X-Test-Remote"].FirstOrDefault()??"127.0.0.1");return nextMiddleware(context);});next(app);
 };
}


