using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.IO.Compression;
using System.Reflection;
using ClosedXML.Excel;
using InstrumentPortal.Application;
using InstrumentPortal.Shared;
using Microsoft.VisualBasic.FileIO;
using PdfSharp;
using PdfSharp.Drawing;
using PdfSharp.Fonts;
using PdfSharp.Pdf;
namespace InstrumentPortal.Infrastructure;

public sealed class ReportService : IReportService {
 public ReportService() {lock(typeof(ReportService)) {GlobalFontSettings.FontResolver??=new ReportFontResolver();}}
 public byte[] Excel(MatrixView matrix,string title,int? revision=null) {
  using var workbook=new XLWorkbook();var sheet=workbook.Worksheets.Add("Matriz");
  sheet.Cell(1,1).Value=title;sheet.Cell(2,1).Value=revision.HasValue?$"Revisão {revision}":"Grafo atual — não aprovado";sheet.Cell(3,1).Value=$"Gerado em {matrix.GeneratedAt:yyyy-MM-dd HH:mm} UTC";sheet.Cell(4,1).Value=string.Join(" / ",matrix.ScopeNodes.Select(n=>n.Code));sheet.Cell(5,1).Value=matrix.Settings.Legend;
  sheet.Cell(7,1).Value="Causa / efeito";for(var c=0;c<matrix.Effects.Count;c++) {sheet.Cell(7,c+2).Value=matrix.Effects[c].Code+" — "+matrix.Effects[c].Name;sheet.Column(c+2).Width=24;}
  for(var r=0;r<matrix.Causes.Count;r++) {var cause=matrix.Causes[r];sheet.Cell(r+8,1).Value=cause.Code+" — "+cause.Name;for(var c=0;c<matrix.Effects.Count;c++) {var cell=matrix.Cells.FirstOrDefault(x=>x.CauseId==cause.Id && x.EffectId==matrix.Effects[c].Id);sheet.Cell(r+8,c+2).Value=cell?.Symbol??"";if(cell is not null) sheet.Cell(r+8,c+2).CreateComment().AddText(cell.Expression);}}
  sheet.Column(1).Width=44;sheet.SheetView.FreezeRows(7);sheet.SheetView.FreezeColumns(1);sheet.Range(7,1,7,Math.Max(2,matrix.Effects.Count+1)).Style.Fill.BackgroundColor=XLColor.FromHtml("#DCEAF7");sheet.RangeUsed()!.Style.Alignment.WrapText=true;
  sheet.PageSetup.PageOrientation=XLPageOrientation.Landscape;sheet.PageSetup.FitToPages(1,0);sheet.PageSetup.SetRowsToRepeatAtTop(7,7);
  AddNodes(workbook,"Causas",matrix.Causes);AddNodes(workbook,"Efeitos",matrix.Effects);AddNodes(workbook,"Lógicas",matrix.LogicNodes);AddNodes(workbook,"Escopo",matrix.ScopeNodes);
  var links=workbook.Worksheets.Add("Relações");var columns=new[]{"UUID","Origem","Destino","Tipo","Descrição","Atuação","Prioridade","Referência","Estado"};for(var i=0;i<columns.Length;i++) links.Cell(1,i+1).Value=columns[i];
  for(var i=0;i<matrix.Relations.Count;i++) {var l=matrix.Relations[i];var values=new[]{l.Id.ToString(),l.SourceId.ToString(),l.TargetId.ToString(),l.Type,l.Description,l.Actuation,l.Priority,l.DocumentReference,l.RevisionState};for(var c=0;c<values.Length;c++) links.Cell(i+2,c+1).Value=values[c];}links.Columns().AdjustToContents(1,80);
  using var output=new MemoryStream();workbook.SaveAs(output);return output.ToArray();
 }
 static void AddNodes(XLWorkbook workbook,string title,List<EngineeringNode> nodes) {
  var sheet=workbook.Worksheets.Add(title);sheet.Cell(1,1).Value="UUID";sheet.Cell(1,2).Value="TAG/código";sheet.Cell(1,3).Value="Nome";sheet.Cell(1,4).Value="Dados técnicos versionados (JSON)";
  for(var i=0;i<nodes.Count;i++) {sheet.Cell(i+2,1).Value=nodes[i].Id.ToString();sheet.Cell(i+2,2).Value=nodes[i].Code;sheet.Cell(i+2,3).Value=nodes[i].Name;sheet.Cell(i+2,4).Value=PortalJson.Serialize(nodes[i]);}sheet.Columns(1,3).AdjustToContents();sheet.Column(4).Width=80;
 }
 public byte[] Pdf(MatrixView matrix,string title,int? revision=null) {
  using var document=new PdfDocument();document.Info.Title=title;var font=new XFont("PortalReport",9);var bold=new XFont("PortalReport",10,XFontStyleEx.Bold);var small=new XFont("PortalReport",7);
  var effectGroups=Math.Max(1,(int)Math.Ceiling(matrix.Effects.Count/4d));var rowGroups=Math.Max(1,(int)Math.Ceiling(matrix.Causes.Count/22d));
  for(var group=0;group<effectGroups;group++) for(var rows=0;rows<rowGroups;rows++) {
   var page=document.AddPage();page.Size=PageSize.A4;page.Orientation=PageOrientation.Landscape;using var graphics=XGraphics.FromPdfPage(page);
   graphics.DrawString(title,bold,XBrushes.Black,new XRect(30,25,780,25),XStringFormats.TopLeft);
   graphics.DrawString($"{(revision.HasValue?$"Revisão {revision}":"Grafo atual — não aprovado")} | {matrix.GeneratedAt:yyyy-MM-dd HH:mm} UTC | {string.Join(" / ",matrix.ScopeNodes.Select(n=>n.Code))}",small,XBrushes.Black,30,58);
   graphics.DrawString(matrix.Settings.Legend,small,XBrushes.Black,new XRect(30,67,780,20),XStringFormats.TopLeft);
   var effects=matrix.Effects.Skip(group*4).Take(4).ToList();var causes=matrix.Causes.Skip(rows*22).Take(22).ToList();const double left=30,top=100,rowHeight=19,labelWidth=280,colWidth=125;
   graphics.DrawString("Causa / efeito",bold,XBrushes.Black,new XRect(left,top,labelWidth,rowHeight),XStringFormats.CenterLeft);
   for(var c=0;c<effects.Count;c++) graphics.DrawString(effects[c].Code,font,XBrushes.Black,new XRect(left+labelWidth+c*colWidth,top,colWidth,rowHeight),XStringFormats.Center);
   for(var r=0;r<causes.Count;r++) {
    var y=top+(r+1)*rowHeight;graphics.DrawRectangle(XPens.LightGray,left,y,labelWidth+effects.Count*colWidth,rowHeight);
    var label=causes[r].Code+" — "+causes[r].Name;if(label.Length>62) label=label[..59]+"…";graphics.DrawString(label,font,XBrushes.Black,new XRect(left+4,y,labelWidth-8,rowHeight),XStringFormats.CenterLeft);
    for(var c=0;c<effects.Count;c++) {var cell=matrix.Cells.FirstOrDefault(x=>x.CauseId==causes[r].Id && x.EffectId==effects[c].Id);graphics.DrawString(cell?.Symbol??"",bold,XBrushes.Black,new XRect(left+labelWidth+c*colWidth,y,colWidth,rowHeight),XStringFormats.Center);}
   }
   graphics.DrawString($"Página {document.PageCount} | Documentação de engenharia; não representa o estado real do processo.",small,XBrushes.Black,30,570);
  }
  using var output=new MemoryStream();document.Save(output,false);return output.ToArray();
 }

 static readonly string[] BaseColumns=["Code","Name","Description","PlantCode","UnitCode","SystemCode","EquipmentCode","ParentCode","InstrumentCode","Area","Location","Manufacturer","Model","Notes"];
 public byte[] ImportTemplate(NodeKind kind) {
  using var workbook=new XLWorkbook();var sheet=workbook.Worksheets.Add("Importar");var columns=BaseColumns.ToList();
  var data=kind switch {NodeKind.Instrument=>typeof(InstrumentData),NodeKind.AlarmCondition=>typeof(ConditionData),NodeKind.Effect=>typeof(EffectData),_=>null};
  if(data is not null) columns.AddRange(data.GetProperties().Select(p=>$"{(kind==NodeKind.Instrument?"Instrument":kind==NodeKind.Effect?"Effect":"Condition")}.{p.Name}"));
  for(var i=0;i<columns.Count;i++) sheet.Cell(1,i+1).Value=columns[i];sheet.Columns().AdjustToContents();
  var relations=workbook.Worksheets.Add("Modelo-relacoes");var relationColumns=new[]{"SourceKind","SourceCode","TargetKind","TargetCode","Type","Description","Actuation","Priority","DocumentReference"};for(var i=0;i<relationColumns.Length;i++) relations.Cell(1,i+1).Value=relationColumns[i];relations.Columns().AdjustToContents();
  using var output=new MemoryStream();workbook.SaveAs(output);return output.ToArray();
 }
 public ImportPreview ParseImport(Stream stream,string fileName,NodeKind kind) {
  var rows=new List<string[]>();
  if(Path.GetExtension(fileName).Equals(".xlsx",StringComparison.OrdinalIgnoreCase)) {
   using var copy=new MemoryStream();stream.CopyTo(copy);copy.Position=0;
   using(var archive=new ZipArchive(copy,ZipArchiveMode.Read,true)) if(archive.Entries.Count>2000 || archive.Entries.Sum(e=>e.Length)>100*1024*1024) throw new ValidationException("Planilha compactada excede os limites de segurança.");
   copy.Position=0;using var workbook=new XLWorkbook(copy);var sheet=workbook.Worksheet(1);var last=sheet.LastRowUsed()?.RowNumber()??0;var columns=sheet.LastColumnUsed()?.ColumnNumber()??0;if(last>2001 || columns>100) throw new ValidationException("Limite: 2000 linhas e 100 colunas.");
   for(var r=1;r<=last;r++) rows.Add(Enumerable.Range(1,columns).Select(c=>sheet.Cell(r,c).GetFormattedString()).ToArray());
  } else if(Path.GetExtension(fileName).Equals(".csv",StringComparison.OrdinalIgnoreCase)) {
   using var reader=new StreamReader(stream,System.Text.Encoding.UTF8,true,81920,true);var text=reader.ReadToEnd();var first=text.Split('\n',2)[0];using var parser=new TextFieldParser(new StringReader(text)) {HasFieldsEnclosedInQuotes=true,TrimWhiteSpace=false};parser.SetDelimiters(first.Count(c=>c==';')>first.Count(c=>c==',')?";":",");
   while(!parser.EndOfData) {if(rows.Count>=2001) throw new ValidationException("Limite: 2000 linhas.");rows.Add(parser.ReadFields()??[]);}
  } else throw new ValidationException("Envie arquivo CSV ou XLSX.");
  if(rows.Count<2) throw new ValidationException("Arquivo não contém registros.");var headers=rows[0].Select(h=>h.Trim()).ToArray();if(headers.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=headers.Length) throw new ValidationException("Cabeçalhos duplicados.");
  var results=new List<ImportRow>();var linkMode=headers.Contains("SourceCode");
  for(var index=1;index<rows.Count;index++) {
   if(rows[index].All(string.IsNullOrWhiteSpace)) continue;
   var node=linkMode?null:new EngineeringNode{Kind=kind};var link=linkMode?new GraphLink():null;var row=new ImportRow(index+1,node,link,[]);
   for(var c=0;c<headers.Length;c++) {
    var value=c<rows[index].Length?rows[index][c]:"";if(string.IsNullOrWhiteSpace(value)) continue;
    try {
     if(headers[c].EndsWith("Code",StringComparison.Ordinal) && headers[c]!="Code" || headers[c] is "SourceKind" or "TargetKind") row.References[headers[c]]=value;
     else Assign((object?)node??link!,headers[c],value);
    } catch(Exception ex) when(ex is ArgumentException or FormatException or OverflowException or ValidationException) {row.Errors.Add($"{headers[c]}: {ex.Message}");}
   }
   results.Add(row);
  }
  return new(results,results.All(r=>r.Errors.Count==0));
 }
 static void Assign(object entity,string path,string value) {
  var parts=path.Split('.');object target=entity;
  foreach(var part in parts[..^1]) target=target.GetType().GetProperty(part)?.GetValue(target)??throw new ValidationException("Coluna desconhecida.");
  var property=target.GetType().GetProperty(parts[^1],BindingFlags.Public|BindingFlags.Instance)??throw new ValidationException("Coluna desconhecida.");
  if(property.Name is "Id" or "Kind" or "Version" or "UpdatedBy" or "UpdatedAt" or "IsDemo" or "Deleted" or "ManagedBy" || !property.CanWrite) throw new ValidationException("Coluna protegida.");
  var type=Nullable.GetUnderlyingType(property.PropertyType)??property.PropertyType;
  object parsed=type==typeof(string)?value:type==typeof(decimal)?TechnicalNumber.Parse(value):type==typeof(Guid)?Guid.Parse(value):type.IsEnum?Enum.Parse(type,value,true):Convert.ChangeType(value,type,CultureInfo.InvariantCulture);
  property.SetValue(target,parsed);
 }
 sealed class ReportFontResolver:IFontResolver {
  public byte[] GetFont(string faceName)=>System.IO.File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"Fonts","NotoSans-Regular.ttf"));
  public FontResolverInfo ResolveTypeface(string familyName,bool bold,bool italic)=>new("PortalReport",bold,italic);
 }
}
