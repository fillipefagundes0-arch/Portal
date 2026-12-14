using InstrumentPortal.Application;
using InstrumentPortal.Domain;
using InstrumentPortal.Shared;
using Neo4j.Driver;

namespace InstrumentPortal.Infrastructure;

public sealed class Neo4jGraphRepository(IDriver driver, string database = "neo4j") : IGraphRepository, ISecurityRepository {
 Task<T> ISecurityRepository.Read<T>(Func<ISecurityTransaction,Task<T>> operation,CancellationToken ct)=>Read(tx=>operation(tx),ct);
 Task<T> ISecurityRepository.Write<T>(Func<ISecurityTransaction,Task<T>> operation,CancellationToken ct)=>Write(tx=>operation(tx),ct);
 public async Task<T> Read<T>(Func<IGraphTransaction, Task<T>> operation, CancellationToken cancellationToken = default) {
  await using var session = driver.AsyncSession(o => o.WithDatabase(database).WithDefaultAccessMode(AccessMode.Read).WithFetchSize(200));
  return await session.ExecuteReadAsync(tx => operation(new GraphTransaction(tx, cancellationToken)), o => o.WithTimeout(TimeSpan.FromSeconds(15)));
 }
 public async Task<T> Write<T>(Func<IGraphTransaction, Task<T>> operation, CancellationToken cancellationToken = default) {
  await using var session = driver.AsyncSession(o => o.WithDatabase(database).WithFetchSize(200));
  return await session.ExecuteWriteAsync(async tx => {
   // Serialize engineering edits before validating graph-wide invariants, including cycles.
   await (await tx.RunAsync("MERGE (l:GraphLock {key:'engineering'}) SET l.version=coalesce(l.version,0)+1")).ConsumeAsync();
   return await operation(new GraphTransaction(tx, cancellationToken));
  }, o => o.WithTimeout(TimeSpan.FromSeconds(30)));
 }
 public async Task Initialize(CancellationToken cancellationToken = default) {
  await driver.VerifyConnectivityAsync();
  var schemaPath = Path.Combine(AppContext.BaseDirectory, "Schema");
  foreach (var file in Directory.GetFiles(schemaPath, "*.cypher").Order()) {
   var statements = (await File.ReadAllTextAsync(file, cancellationToken)).Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
   await using var session = driver.AsyncSession(o => o.WithDatabase(database));
   foreach (var statement in statements) { cancellationToken.ThrowIfCancellationRequested(); await (await session.RunAsync(statement)).ConsumeAsync(); }
  }
 }
 public async Task<bool> Healthy(CancellationToken cancellationToken = default) {
  try { await Read(async tx => { await tx.List(new(PageSize:1)); return true; }, cancellationToken); return true; } catch { return false; }
 }

 sealed class GraphTransaction(IAsyncQueryRunner tx, CancellationToken cancellationToken) : IGraphTransaction {
  async Task<List<IRecord>> Query(string cypher, object? parameters = null) {
   cancellationToken.ThrowIfCancellationRequested();
   return await (await tx.RunAsync(cypher, parameters ?? new { })).ToListAsync(cancellationToken);
  }
  static EngineeringNode Node(INode node) {
   var entity = PortalJson.Deserialize<EngineeringNode>(node["payload"].As<string>());
   if (node.Properties.TryGetValue("storageKey", out var key)) entity.File.StorageKey = key.As<string>();
   return entity;
  }
  static GraphLink Link(IRelationship relationship) => PortalJson.Deserialize<GraphLink>(relationship["payload"].As<string>());
  public async Task<EngineeringNode?> Get(Guid id) => (await Query("MATCH (n:Entity {id:$id}) WHERE n.deleted=false RETURN n", new { id=id.ToString() })).Select(r => Node(r["n"].As<INode>())).SingleOrDefault();
  public async Task<List<EngineeringNode>> GetMany(IReadOnlyCollection<Guid> ids) => (await Query("MATCH (n:Entity) WHERE n.id IN $ids AND n.deleted=false RETURN n", new { ids=ids.Select(x=>x.ToString()).ToArray() })).Select(r=>Node(r["n"].As<INode>())).ToList();
  public async Task<PageResult<EngineeringNode>> List(NodeFilter f) {
   var equipmentIds=new List<string>();
   if(f.EquipmentId is {} equipment) {
    equipmentIds=(await Query("MATCH (:Equipment {id:$id})-[:HAS_CHILD*0..64]->(e:Equipment) WHERE e.deleted=false RETURN DISTINCT e.id AS id LIMIT 2001",new{id=equipment.ToString()})).Select(r=>r["id"].As<string>()).ToList();
    if(equipmentIds.Count>2000) throw new System.ComponentModel.DataAnnotations.ValidationException("Selecione um equipamento com menos de 2000 descendentes.");
   }
   var where = "n.deleted=false AND ($kind='' OR n.kind=$kind) AND ($query='' OR toLower(n.code) CONTAINS $query OR toLower(n.name) CONTAINS $query OR toLower(n.description) CONTAINS $query) AND ($plant='' OR n.plantId=$plant OR n.id=$plant) AND ($unit='' OR n.unitId=$unit OR n.id=$unit) AND ($equipment='' OR n.equipmentId IN $equipmentIds OR n.id IN $equipmentIds) AND ($system='' OR n.systemId=$system OR n.id=$system) AND ($owner='' OR n.ownerId=$owner OR n.instrumentId=$owner)";
   var args = new { kind=f.Kind?.ToString()??"", query=f.Query.Trim().ToLowerInvariant(), plant=f.PlantId?.ToString()??"",unit=f.UnitId?.ToString()??"",equipment=f.EquipmentId?.ToString()??"",equipmentIds,system=f.SystemId?.ToString()??"",owner=f.OwnerId?.ToString()??"",skip=(f.Page-1)*f.PageSize,take=f.PageSize };
   var total = (await Query($"MATCH (n:Entity) WHERE {where} RETURN count(n) AS total", args)).Single()["total"].As<long>();
   var records = await Query($"MATCH (n:Entity) WHERE {where} RETURN n ORDER BY n.code SKIP $skip LIMIT $take", args);
   return new(records.Select(r=>Node(r["n"].As<INode>())).ToList(),total,f.Page,f.PageSize);
  }
  public async Task<List<GraphLink>> Links(IReadOnlyCollection<Guid> ids, string direction = "both", int limit = 1000) {
   var pattern = direction switch { "out" => "(n)-[r]->(m)", "in" => "(n)<-[r]-(m)", _ => "(n)-[r]-(m)" };
   return (await Query($"MATCH {pattern} WHERE n:Entity AND m:Entity AND n.id IN $ids AND n.deleted=false AND m.deleted=false AND r.payload IS NOT NULL RETURN DISTINCT r LIMIT $limit",new {ids=ids.Select(x=>x.ToString()).ToArray(),limit})).Select(r=>Link(r["r"].As<IRelationship>())).ToList();
  }
  public async Task<GraphLink?> Link(Guid id)=>(await Query("MATCH ()-[r {id:$id}]->() RETURN r",new{id=id.ToString()})).Select(r=>Link(r["r"].As<IRelationship>())).SingleOrDefault();
  public async Task<bool> Path(Guid source, Guid target, string relation) {
   if (!EngineeringRules.Relations.ContainsKey(relation)) throw new ArgumentException("Tipo inválido.");
   return (await Query($"RETURN EXISTS {{ MATCH (a:Entity {{id:$source}})-[:{relation}*1..64]->(b:Entity {{id:$target}}) }} AS found", new {source=source.ToString(),target=target.ToString()})).Single()["found"].As<bool>();
  }
  public async Task Save(EngineeringNode n) {
   if (!Enum.IsDefined(n.Kind)) throw new ArgumentException("Tipo inválido.");
   await Query($"MERGE (n:Entity {{id:$id}}) SET n:{n.Kind}, n.kind=$kind,n.code=$code,n.name=$name,n.description=$description,n.unitId=$unitId,n.plantId=$plantId,n.systemId=$systemId,n.equipmentId=$equipmentId,n.ownerId=$ownerId,n.instrumentId=$instrumentId,n.deleted=$deleted,n.payload=$payload,n.storageKey=$storageKey", new {id=n.Id.ToString(),kind=n.Kind.ToString(),code=n.Code,name=n.Name,description=n.Description,unitId=n.UnitId?.ToString()??"",plantId=n.PlantId?.ToString()??"",systemId=n.SystemId?.ToString()??"",equipmentId=n.EquipmentId?.ToString()??"",ownerId=n.OwnerId?.ToString()??"",instrumentId=n.InstrumentId?.ToString()??"",deleted=n.Deleted,payload=PortalJson.Serialize(n),storageKey=n.File.StorageKey});
  }
  public async Task SaveLink(GraphLink link) {
   if (!EngineeringRules.Relations.ContainsKey(link.Type)) throw new ArgumentException("Tipo inválido.");
   await Query($"MATCH (a:Entity {{id:$source}}),(b:Entity {{id:$target}}) MERGE (a)-[r:{link.Type} {{id:$id}}]->(b) SET r.payload=$payload,r.managed=$managed,r.ownerId=$owner,r.position=$order",new {id=link.Id.ToString(),source=link.SourceId.ToString(),target=link.TargetId.ToString(),payload=PortalJson.Serialize(link),managed=link.ManagedBy.HasValue,owner=link.ManagedBy?.ToString()??"",order=link.Order});
  }
  public async Task DeleteLink(Guid id) => await Query("MATCH ()-[r {id:$id}]->() DELETE r", new {id=id.ToString()});
  public async Task ClearManagedLinks(Guid nodeId) => await Query("MATCH (a:Entity)-[r]->(b:Entity) WHERE (a.id=$id OR b.id=$id) AND r.managed=true AND r.ownerId=$id DELETE r",new {id=nodeId.ToString()});
  public async Task Audit(AuditRecord a) => await Query("CREATE (a:AuditEvent {id:$id,entityId:$entityId,at:$at,payload:$payload}) WITH a OPTIONAL MATCH (u:User {login:$login}) FOREACH(ignore IN CASE WHEN u IS NULL THEN [] ELSE [1] END | CREATE (u)-[:PERFORMED]->(a))", new {id=a.Id.ToString(),entityId=a.EntityId.ToString(),at=a.At.ToString("O"),payload=PortalJson.Serialize(a),login=a.User.ToLowerInvariant()});
  public async Task<List<AuditRecord>> History(Guid? entityId,int page,int size) => (await Query("MATCH (a:AuditEvent) WHERE $id='' OR a.entityId=$id RETURN a.payload AS payload ORDER BY a.at DESC SKIP $skip LIMIT $size",new {id=entityId?.ToString()??"",skip=(page-1)*size,size})).Select(r=>PortalJson.Deserialize<AuditRecord>(r["payload"].As<string>())).ToList();
  public async Task<Dictionary<NodeKind,long>> Counts(Guid? unitId,Guid? systemId) => (await Query("MATCH (n:Entity) WHERE n.deleted=false AND ($unit='' OR n.unitId=$unit OR n.id=$unit) AND ($system='' OR n.systemId=$system OR n.id=$system) RETURN n.kind AS kind,count(n) AS total",new {unit=unitId?.ToString()??"",system=systemId?.ToString()??""})).ToDictionary(r=>Enum.Parse<NodeKind>(r["kind"].As<string>()),r=>r["total"].As<long>());
  public async Task<long> Missing(NodeKind childKind,Guid? unitId,Guid? systemId) => (await Query("MATCH (n:Instrument) WHERE n.deleted=false AND ($unit='' OR n.unitId=$unit) AND ($system='' OR n.systemId=$system) AND NOT EXISTS {MATCH (n)-->(f:Entity) WHERE f.kind=$kind AND f.deleted=false} RETURN count(n) AS total",new {kind=childKind.ToString(),unit=unitId?.ToString()??"",system=systemId?.ToString()??""})).Single()["total"].As<long>();
  public async Task<UserAccount?> FindUser(string login) => (await Query("MATCH (u:User {login:$login}) RETURN u.payload AS payload",new {login=login.ToLowerInvariant()})).Select(r=>PortalJson.Deserialize<UserAccount>(r["payload"].As<string>())).SingleOrDefault();
  public async Task<UserAccount?> User(Guid id) => (await Query("MATCH (u:User {id:$id}) RETURN u.payload AS payload",new {id=id.ToString()})).Select(r=>PortalJson.Deserialize<UserAccount>(r["payload"].As<string>())).SingleOrDefault();
  public async Task<List<UserAccount>> Users() => (await Query("MATCH (u:User) RETURN u.payload AS payload ORDER BY u.login LIMIT 1000")).Select(r=>PortalJson.Deserialize<UserAccount>(r["payload"].As<string>())).ToList();
  public async Task SaveUser(UserAccount u) => await Query("MERGE (u:User {id:$id}) SET u.login=$login,u.payload=$payload WITH u OPTIONAL MATCH (u)-[old:HAS_ROLE]->() DELETE old WITH u MERGE (r:Role {name:$role}) ON CREATE SET r.id=randomUUID() MERGE (u)-[:HAS_ROLE]->(r)",new {id=u.Id.ToString(),login=u.Login.ToLowerInvariant(),payload=PortalJson.Serialize(u),role=u.Role.ToString()});
  public async Task SaveSession(UserSession s) => await Query("MATCH (u:User {id:$userId}) MERGE (s:Session {id:$id}) SET s.userId=$userId,s.expires=$expires,s.revoked=$revoked MERGE (u)-[:HAS_SESSION]->(s)",new {id=s.Id.ToString(),userId=s.UserId.ToString(),expires=s.ExpiresAt.ToString("O"),revoked=s.Revoked});
  public async Task<UserSession?> Session(Guid id) => (await Query("MATCH (s:Session {id:$id}) RETURN s",new {id=id.ToString()})).Select(r=>{var n=r["s"].As<INode>();return new UserSession(Guid.Parse(n["id"].As<string>()),Guid.Parse(n["userId"].As<string>()),DateTimeOffset.Parse(n["expires"].As<string>()),n["revoked"].As<bool>());}).SingleOrDefault();
  public async Task DeleteUser(Guid id) => await Query("MATCH (u:User {id:$id}) DETACH DELETE u",new {id=id.ToString()});
  public async Task RevokeSessions(Guid userId) => await Query("MATCH (s:Session {userId:$id}) SET s.revoked=true",new {id=userId.ToString()});
  public async Task<List<RevisionDto>> Revisions(Guid? matrixId,int limit=100) => (await Query("MATCH (r:Revision) WHERE $id='' OR r.matrixId=$id RETURN r.payload AS payload ORDER BY r.number DESC LIMIT $limit",new {id=matrixId?.ToString()??"",limit})).Select(r=>PortalJson.Deserialize<RevisionDto>(r["payload"].As<string>())).ToList();
  public async Task SaveRevision(RevisionDto r) {
   await Query("MATCH (m:Entity {id:$matrixId}) MERGE (r:Revision {id:$id}) SET r.matrixId=$matrixId,r.number=$number,r.state=$state,r.payload=$payload MERGE (r)-[:REVISES]->(m)",new {id=r.Id.ToString(),matrixId=r.MatrixId.ToString(),number=r.Number,state=r.State.ToString(),payload=PortalJson.Serialize(r)});
   await Query("MATCH (r:Revision {id:$id}) MERGE (c:ChangeRequest {revisionId:$id}) ON CREATE SET c.id=randomUUID(),c.createdBy=$by,c.createdAt=$at,c.reason=$reason SET c.state=$state MERGE (c)-[:REQUESTS_REVISION]->(r)",new{id=r.Id.ToString(),by=r.CreatedBy,at=r.CreatedAt.ToString("O"),reason=r.Reason,state=r.State.ToString()});
   if(r.State==RevisionState.Approved) await Query("MATCH (r:Revision {id:$id}) CREATE (a:Approval {id:randomUUID(),by:$by,at:$at}) CREATE (a)-[:APPROVES]->(r)",new {id=r.Id.ToString(),by=r.ApprovedBy,at=DateTimeOffset.UtcNow.ToString("O")});
  }
 }
}
