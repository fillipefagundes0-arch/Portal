const graphs = new Map();
const colors = {Unit:'#4059ad',Equipment:'#166c78',Instrument:'#2b75b5',AlarmCondition:'#b35b19',LogicCondition:'#8f5b17',Interlock:'#925b20',LogicGate:'#7548a8',Effect:'#a53743',SafetyFunction:'#26724c',Plant:'#365776',Document:'#647080',Photo:'#647080'};
export function render(id, graph, callback, root) {
  dispose(id);
  const container = document.getElementById(id);
  if (!container || !window.cytoscape) return;
  const nodes = graph.nodes.map(n => ({data:{id:n.id,label:n.code,kind:n.kind,color:colors[n.kind] || '#697b8d'}}));
  const edges = graph.links.map(l => ({data:{id:l.id,source:l.sourceId,target:l.targetId,label:l.type}}));
  const cy = window.cytoscape({container,elements:[...nodes,...edges],minZoom:.15,maxZoom:3,style:[
    {selector:'node',style:{'label':'data(label)','background-color':'data(color)','color':'#23394d','font-size':11,'text-valign':'bottom','text-margin-y':7,'width':40,'height':40,'text-background-color':'#fff','text-background-opacity':.9,'text-background-padding':'3px'}},
    {selector:'node[kind="Equipment"]',style:{shape:'roundrectangle',width:58,height:38}},
    {selector:'node[kind="LogicGate"]',style:{shape:'diamond',width:42,height:42}},
    {selector:'node[kind="Effect"]',style:{shape:'hexagon',width:48,height:42}},
    {selector:'node[kind="Unit"]',style:{shape:'rectangle',width:54,height:36}},
    {selector:'node[kind="SafetyFunction"]',style:{shape:'pentagon'}},
    {selector:'edge',style:{'width':1.5,'line-color':'#a3b1c0','target-arrow-color':'#a3b1c0','target-arrow-shape':'triangle','curve-style':'bezier','label':'data(label)','font-size':8,'color':'#495b6a','text-rotation':'autorotate','text-background-color':'#fff','text-background-opacity':.9}},
    {selector:':selected',style:{'border-width':3,'border-color':'#111','line-color':'#164da3','target-arrow-color':'#164da3'}},
    {selector:'.path-highlight',style:{'line-color':'#c04f12','target-arrow-color':'#c04f12','width':4,'border-width':4,'border-color':'#c04f12'}},
    {selector:'.filtered',style:{display:'none'}}
  ],layout:{name:'breadthfirst',roots:root ? [root] : undefined,directed:true,padding:45,spacingFactor:1.5,avoidOverlap:true}});
  cy.on('tap','node',event=>callback.invokeMethodAsync('Select','node',event.target.id()));
  cy.on('tap','edge',event=>callback.invokeMethodAsync('Select','edge',event.target.id()));
  const observer=new ResizeObserver(()=>{cy.resize();});observer.observe(container);
  graphs.set(id,{cy,observer});
}
export function fit(id){graphs.get(id)?.cy.fit(undefined,45);}
export function highlight(id,root,target){const cy=graphs.get(id)?.cy;if(!cy)return;cy.elements().removeClass('path-highlight');const source=cy.getElementById(root),destination=cy.getElementById(target);if(source.length&&destination.length)cy.elements().dijkstra(source).pathTo(destination).addClass('path-highlight');}
export function filter(id,kind){const cy=graphs.get(id)?.cy;if(!cy)return;cy.elements().removeClass('filtered');if(kind!=='Todos'){cy.nodes().filter(n=>n.data('kind')!==kind).addClass('filtered');cy.edges().filter(e=>e.source().hasClass('filtered')||e.target().hasClass('filtered')).addClass('filtered');}cy.fit(undefined,45);}
export function exportPng(id){const cy=graphs.get(id)?.cy;if(!cy)return;const a=document.createElement('a');a.download='mapa-dependencias.png';a.href=cy.png({full:true,bg:'#fff',scale:2});a.click();}
export function dispose(id){const item=graphs.get(id);if(item){item.observer.disconnect();item.cy.destroy();graphs.delete(id);}}
