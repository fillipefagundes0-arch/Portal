using System.Security.Cryptography;
using System.Text;
using InstrumentPortal.Domain;
using InstrumentPortal.Shared;
namespace InstrumentPortal.Application;

public sealed class DemoService(IGraphRepository repository,EngineeringService engineering) {
 static Guid Id(string code)=>new(SHA256.HashData(Encoding.UTF8.GetBytes("InstrumentPortal.Demo:"+code)).Take(16).ToArray());
 public Task<Guid> Seed(CurrentUser actor,CancellationToken ct=default)=>repository.Write(async tx=>{
  EngineeringRules.Require(actor);
  var existing=await tx.Get(Id("TECAB"));if(existing is not null) return Id("MCE-U211");
  EngineeringNode Make(NodeKind kind,string code,string name)=>new(){Id=Id(code),Kind=kind,Code=code,Name=name,IsDemo=true,Notes="DADOS FICTÍCIOS — sem validade operacional. Apenas demonstração do portal."};
  var plant=Make(NodeKind.Plant,"TECAB","TECAB — demonstração fictícia");await engineering.SaveInTransaction(tx,new(plant,"Carga explícita de demonstração fictícia"),actor);
  var unit=Make(NodeKind.Unit,"U-211","Unidade fictícia U-211");unit.PlantId=plant.Id;await engineering.SaveInTransaction(tx,new(unit,"Demonstração fictícia"),actor);
  var system=Make(NodeKind.System,"SIS-DEMO","Sistema de segurança fictício");system.UnitId=unit.Id;await engineering.SaveInTransaction(tx,new(system,"Demonstração fictícia"),actor);
  var equipment=Make(NodeKind.Equipment,"C-21101","Compressor fictício");equipment.UnitId=unit.Id;equipment.SystemId=system.Id;await engineering.SaveInTransaction(tx,new(equipment,"Demonstração fictícia"),actor);
  var conditions=new List<EngineeringNode>();
  foreach(var (tag,alarm,name) in new[]{("PIT-211101","PAHH-211101","Pressão muito alta"),("TIT-211102","TAHH-211102","Temperatura muito alta"),("LIT-211103","LALL-211103","Nível muito baixo")}) {
   var instrument=Make(NodeKind.Instrument,tag,"Instrumento fictício "+tag);instrument.UnitId=unit.Id;instrument.EquipmentId=equipment.Id;instrument.SystemId=system.Id;await engineering.SaveInTransaction(tx,new(instrument,"Demonstração fictícia; sem especificação operacional"),actor);
   var condition=Make(NodeKind.AlarmCondition,alarm,name+" — fictício");condition.InstrumentId=instrument.Id;condition.Condition.Type=ConditionType.SafetyCondition;condition.Condition.Activation="Condição ilustrativa; setpoint não especificado.";await engineering.SaveInTransaction(tx,new(condition,"Demonstração fictícia"),actor);conditions.Add(condition);
  }
  var gate=Make(NodeKind.LogicGate,"VOTE-2OO3","Votação 2oo3 ilustrativa");gate.Logic.Operator=LogicOperator.TwoOfThree;gate.Logic.Inputs=conditions.Select(c=>c.Id).ToList();await engineering.SaveInTransaction(tx,new(gate,"Documentação ilustrativa; não valida a lógica de um controlador"),actor);
  foreach(var (code,name,type) in new[]{("EF-STOP","Parar compressor — fictício","Parada"),("EF-CLOSE","Fechar válvula de bloqueio — fictício","Fechamento"),("EF-HMI","Gerar alarme na IHM — fictício","Alarme")}) {
   var effect=Make(NodeKind.Effect,code,name);effect.UnitId=unit.Id;effect.EquipmentId=equipment.Id;effect.Effect.Type=type;await engineering.SaveInTransaction(tx,new(effect,"Demonstração fictícia"),actor);
   await engineering.SaveLinkInTransaction(tx,new(new(){SourceId=code=="EF-STOP"?gate.Id:conditions[0].Id,TargetId=effect.Id,Type=code=="EF-STOP"?"OUTPUT_TO":"CAUSES",Description="Relação fictícia, sem validade operacional"},"Demonstração fictícia"),actor);
  }
  var matrix=Make(NodeKind.Matrix,"MCE-U211","Matriz U-211 — DEMONSTRAÇÃO FICTÍCIA");matrix.UnitId=unit.Id;matrix.EquipmentId=equipment.Id;await engineering.SaveInTransaction(tx,new(matrix,"Demonstração fictícia"),actor);return matrix.Id;
 },ct);
}
