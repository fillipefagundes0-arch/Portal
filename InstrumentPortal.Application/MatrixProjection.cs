using InstrumentPortal.Shared;
namespace InstrumentPortal.Application;

public static class MatrixProjection {
 public static SimpleMatrix Filter(SimpleMatrix matrix,MatrixSearch search) {
  static bool Matches(string query,string code,string description)=>string.IsNullOrWhiteSpace(query)||$"{code} {description}".Contains(query.Trim(),StringComparison.OrdinalIgnoreCase);
  var causes=matrix.Causes.Where(c=>Matches(search.CauseQuery,c.Code,c.Description)).ToList();
  var effects=matrix.Effects.Where(e=>Matches(search.EffectQuery,e.DisplayCode,$"{e.ActionType} {e.Operation} {e.Description}")).ToList();
  var causeIds=causes.Select(c=>c.Id).ToHashSet();var effectCodes=effects.Select(e=>e.Code).ToHashSet();
  var cells=matrix.Cells.Where(c=>causeIds.Contains(c.CauseId)&&effectCodes.Contains(c.EffectCode)).ToList();
  if(search.RelatedCauses||search.RelatedCells){var linked=cells.Select(c=>c.CauseId).ToHashSet();causes=causes.Where(c=>linked.Contains(c.Id)).ToList();}
  if(search.RelatedEffects||search.RelatedCells){var linked=cells.Select(c=>c.EffectCode).ToHashSet();effects=effects.Where(e=>linked.Contains(e.Code)).ToList();}
  return new(causes,effects,cells);
 }
}
